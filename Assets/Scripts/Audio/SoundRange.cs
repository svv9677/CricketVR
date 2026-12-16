using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The game's one distance model for sounds out on the ground. Full volume within a sound's own
/// `within` metres, then (within / distance) ^ Falloff: about 4 dB quieter each time the distance
/// doubles rather than Unity's 6, so the far side of a big open ground is still heard (2026-12-07:
/// "I should hear further than now"). A little `spread` widens a source so it is not pinned hard to
/// one ear. Pure Unity panning, no spatialiser plugin.
/// </summary>
public static class SoundRange
{
    public const float Falloff = 0.7f;
    /// Beyond any ground's width: where the curve ends.
    public const float Far = 160f;
    /// Full volume within (m): a shout, a hit or knock, the player's own bat.
    public const float VoiceWithin = 4f, ImpactWithin = 2f, BatWithin = 2f;
    /// Degrees.
    public const float VoiceSpread = 40f, ImpactSpread = 25f;
    /// The keeper stands just behind the batter: his voice at this volume (-4 dB).
    public const float KeeperTrim = 0.63f;

    private static readonly Dictionary<float, AnimationCurve> curves = new Dictionary<float, AnimationCurve>();

    /// Volume (0-1) at `distance` for a sound full within `within`.
    public static float Gain(float distance, float within) =>
        distance <= within ? 1f : Mathf.Pow(within / distance, Falloff);

    public static void Apply(AudioSource source, float within, float spread = 0f)
    {
        source.maxDistance = Far;
        source.minDistance = within;
        source.rolloffMode = AudioRolloffMode.Custom;
        source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, Curve(within));
        source.spread = spread;
    }

    /// Air takes the top off a sound as it travels (about 6 dB at 8 kHz over 60 m): clear within
    /// AirFrom metres, then a low-pass corner (Hz) falling with distance.
    public const float AirFrom = 15f;
    public static float AirCorner(float distance) =>
        distance <= AirFrom ? 22000f : 22000f * Mathf.Pow(AirFrom / distance, 0.65f);

    /// Puts the air between `source` and the listener's head (a filter only where it is needed).
    public static void Air(AudioSource source)
    {
        Camera cam = Camera.main;
        float d = cam != null ? Vector3.Distance(cam.transform.position, source.transform.position) : 0f;
        var filter = source.GetComponent<AudioLowPassFilter>();
        if (filter == null)
        {
            if (d <= AirFrom)
                return;
            filter = source.gameObject.AddComponent<AudioLowPassFilter>();
        }
        filter.enabled = d > AirFrom;
        filter.cutoffFrequency = AirCorner(d);
    }

    /// The close-in sounds (footsteps), which should die away: Unity's inverse falloff.
    public static void ApplyNear(AudioSource source, float within, float max)
    {
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = within;
        source.maxDistance = max;
        source.spread = 0f;
    }

    /// Gain as Unity's custom rolloff wants it: against distance / Far, points closer together near
    /// the source where it changes fastest.
    private static AnimationCurve Curve(float within)
    {
        if (curves.TryGetValue(within, out AnimationCurve curve))
            return curve;
        curve = new AnimationCurve { };
        curve.AddKey(Linear(0f, 1f));
        for (float d = within; d < Far; d *= 1.25f)
            curve.AddKey(Linear(d / Far, Gain(d, within)));
        curve.AddKey(Linear(1f, Gain(Far, within)));
        for (int i = 0; i < curve.length; i++)
        {
            Keyframe k = curve[i];
            if (i > 0)
                k.inTangent = Slope(curve[i - 1], k);
            if (i < curve.length - 1)
                k.outTangent = Slope(k, curve[i + 1]);
            curve.MoveKey(i, k);
        }
        return curves[within] = curve;
    }

    private static Keyframe Linear(float time, float value) => new Keyframe(time, value, 0f, 0f);
    private static float Slope(Keyframe a, Keyframe b) => (b.value - a.value) / (b.time - a.time);
}
