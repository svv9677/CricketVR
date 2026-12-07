using UnityEngine;

/// <summary>
/// How hard the bat met something, turned into what is heard and felt (2026-12-07: "True to
/// physics"). Pure, so it can be tested.
///
/// A hit's loudness is proportional to the impact speed (+6 dB each time it doubles) above a floor
/// that keeps the softest block plainly heard and felt. Brightness rises with the speed; a mishit is
/// duller than a clean one and buzzes the hand harder.
///
/// The ground has a floor, higher than the ball's (2026-12-07, headset: "even a very soft touch on the floor must have a
/// clear sound and vibration"), raised by speed and by how far the hand pushes into the ground: the
/// bat is stopped there, so in a real hand that push is force.
/// </summary>
public static class ImpactCurves
{
    /// Closing speed (m/s) of a full-blooded strike, and the volume there. A little under 1: the Bat
    /// channel lifts it 4 dB, and the hardest hit must not clip.
    public const float FullHit = 32f, HitCeiling = 0.95f;
    /// The quietest bat-ball contact: reached below about 5 m/s.
    public const float HitFloor = 0.16f;
    /// The softest touch on the ground, and the most a thump can be.
    public const float TapFloor = 0.33f, TapCeiling = 0.95f;
    /// Coming down this fast (m/s), or pushed this far into the ground (m), is as hard as it gets.
    public const float HardTap = 4f, FullPush = 0.15f;

    public static float HitVolume(float speed) => Mathf.Clamp(HitCeiling * speed / FullHit, HitFloor, HitCeiling);

    public static float TapVolume(float speed, float depth) =>
        Mathf.Min(TapCeiling, TapFloor + 0.4f * Mathf.Clamp01(speed / HardTap) + 0.35f * Mathf.Clamp01(depth / FullPush));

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

    public static float TapCorner(float speed) => Mathf.Lerp(2500f, 6000f, Mathf.Clamp01(speed / HardTap));

    /// Controller vibration for a hit: strength 0-1 and seconds.
    public static void HitHaptics(float speed, bool clean, out float strength, out float seconds)
    {
        float hard = Mathf.Clamp01(speed / 28f);
        strength = Mathf.Clamp((0.1f + 0.9f * hard) * (clean ? 1f : 1.35f), 0.28f, 1f);
        seconds = Mathf.Lerp(0.07f, 0.24f, hard) + (clean ? 0f : 0.12f);
    }

    public static void TapHaptics(float speed, float depth, out float strength, out float seconds)
    {
        float hard = Mathf.Clamp01(speed / HardTap), push = Mathf.Clamp01(depth / FullPush);
        strength = Mathf.Clamp01(0.4f + 0.55f * hard + 0.55f * push);
        seconds = 0.07f + 0.05f * hard + 0.05f * push;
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
