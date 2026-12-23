using UnityEngine;

/// <summary>
/// The help the Easy bat gives beyond its width (2026-12-22: "even on easy difficulty, I am unable
/// to time the stroke well enough to score 4s and 6s"). Shots recorded on the headset met the toe or
/// the top of the blade, with the bat slow at that instant: a wider bat finds those hits but did
/// nothing for their power. On Easy only:
///
///   * timing        a hit takes most of the fastest the bat went toward the ball in the last
///                   PeakWindow seconds, so meeting it a little after the peak keeps the power;
///   * the middle    the swing is read at the sweet spot, not at the (slower) place that touched,
///                   and a hit counts as MiddlePull of the way closer to the sweet spot. A ball on
///                   the end of the toe comes off the face;
///   * power         the whole swing, not 90% of it.
///
/// It only ever uses pace the batter swung with: a dead bat still drops the ball at his feet. The
/// back of the bat gets no help, and an edge still goes off the edge. Pure maths, tested by BattingHelpTests; Bat calls it.
/// </summary>
public static class BattingHelp
{
    public const float PeakWindow = 0.12f;
    /// How much of the pace lost since the peak is given back.
    public const float PeakShare = 0.85f;
    public const float MiddlePull = 0.7f;

    public static bool For(eDifficulty level) => level == eDifficulty.Easy;

    /// The sweet spot's velocity over the last few frames.
    public class Swing
    {
        private readonly Vector3[] velocities = new Vector3[32];
        private readonly float[] times = new float[32];
        private int next, count;

        public void Clear() => count = 0;

        public void Add(Vector3 velocity, float time)
        {
            velocities[next] = velocity;
            times[next] = time;
            next = (next + 1) % times.Length;
            count = Mathf.Min(count + 1, times.Length);
        }

        /// The fastest it went along `direction` within PeakWindow of `now`; 0 if never that way.
        public float Peak(Vector3 direction, float now)
        {
            float best = 0f;
            for (int i = 0; i < count; i++)
                if (now - times[i] <= PeakWindow)
                    best = Mathf.Max(best, Vector3.Dot(velocities[i], direction));
            return best;
        }
    }

    /// The hit moved toward the sweet spot. Only a ball met with the hitting face toward it.
    public static BatContact.Hit TowardMiddle(BatContact.Hit hit, BatContact.Blade blade, Vector3 ballVelocity)
    {
        Vector3 face = hit.rotation * Vector3.up;
        if (Vector3.Dot(face, ballVelocity) >= 0f)
            return hit;
        if (hit.localNormal.y < -0.5f)
            return hit;   // off the back
        BatContact.Hit helped = hit;
        helped.localBat.z = Mathf.Lerp(hit.localBat.z, blade.sweetZ, MiddlePull);
        if (Mathf.Abs(hit.localNormal.z) > 0.5f)
        {
            helped.localNormal = Vector3.up;   // the end of the toe: off the face instead
            helped.localBat.y = blade.faceY;
        }
        return helped;
    }

    /// The bat's velocity for a helped hit: the sweet spot's now, plus most of what it has lost
    /// along the face since its peak.
    public static Vector3 Velocity(Vector3 sweetSpotNow, Vector3 worldNormal, Swing swing, float now)
    {
        float lost = swing.Peak(worldNormal, now) - Mathf.Max(0f, Vector3.Dot(sweetSpotNow, worldNormal));
        return lost > 0f ? sweetSpotNow + worldNormal * (PeakShare * lost) : sweetSpotNow;
    }
}
