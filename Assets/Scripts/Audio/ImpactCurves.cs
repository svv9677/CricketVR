using UnityEngine;

/// <summary>
/// How hard the bat met something, turned into what is heard and felt (2026-12-07: "True to
/// physics"). Pure, so it can be tested.
///
/// Loudness is proportional to the impact speed (+6 dB each time it doubles) with only a tiny floor:
/// a dead-bat block or a soft tap is quiet. Brightness rises with the speed; a mishit is duller than
/// a clean one and buzzes the hand harder.
/// </summary>
public static class ImpactCurves
{
    /// Closing speed (m/s) of a full-blooded strike, and the volume there. A little under 1: the Bat
    /// channel lifts it 4 dB, and the hardest hit must not clip.
    public const float FullHit = 32f, HitCeiling = 0.95f;
    /// A good tap on the ground (m/s), its volume, and the most a thump can be.
    public const float GoodTap = 3.5f, GoodTapVolume = 0.55f, TapCeiling = 0.9f;
    /// The quietest contact that is still played.
    public const float Floor = 0.02f;

    public static float HitVolume(float speed) => Mathf.Clamp(HitCeiling * speed / FullHit, Floor, HitCeiling);

    public static float TapVolume(float speed) => Mathf.Clamp(GoodTapVolume * speed / GoodTap, Floor, TapCeiling);

    public static bool Clean(BatContact.ContactKind kind) =>
        kind == BatContact.ContactKind.Middled || kind == BatContact.ContactKind.Good;

    /// Low-pass corner (Hz) for a contact: bright when middled and hit hard, a dull thud off the
    /// edge, toe or handle.
    public static float HitCorner(float speed, BatContact.ContactKind kind, float quality)
    {
        float hard = Mathf.Sqrt(Mathf.Clamp01(speed / FullHit));
        float corner = 3000f * Mathf.Pow(22000f / 3000f, hard);
        if (kind == BatContact.ContactKind.Middled)
            return corner;
        if (kind == BatContact.ContactKind.Good)
            return corner * Mathf.Lerp(0.6f, 0.85f, Mathf.Clamp01(quality));
        return corner * 0.3f;
    }

    public static float TapCorner(float speed) => Mathf.Lerp(1500f, 6000f, Mathf.Clamp01(speed / (1.5f * GoodTap)));

    /// Controller vibration for a hit: strength 0-1 and seconds.
    public static void HitHaptics(float speed, bool clean, out float strength, out float seconds)
    {
        float hard = Mathf.Clamp01(speed / 28f);
        strength = Mathf.Clamp01((0.1f + 0.9f * hard) * (clean ? 1f : 1.35f));
        seconds = Mathf.Lerp(0.05f, 0.24f, hard) + (clean ? 0f : 0.12f);
    }

    public static void TapHaptics(float speed, out float strength, out float seconds)
    {
        float hard = Mathf.Clamp01(speed / 5f);
        strength = Mathf.Lerp(0.1f, 1f, hard);
        seconds = Mathf.Lerp(0.03f, 0.11f, hard);
    }

    /// How fast the bat came down onto the ground (m/s), from its lowest corner's height over the
    /// last few frames, newest last. Averaged over two or three frames (the best of the two), so one
    /// noisy or uneven frame neither doubles a tap nor silences it.
    public static float TapSpeed(float[] heights, float[] times, int count)
    {
        float speed = 0f;
        int now = count - 1;
        for (int back = 2; back <= 3; back++)
        {
            int then = now - back;
            if (then < 0)
                then = 0;
            float dt = times[now] - times[then];
            if (dt > 1e-4f)
                speed = Mathf.Max(speed, (heights[then] - heights[now]) / dt);
        }
        return speed;
    }
}
