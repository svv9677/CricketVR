using UnityEngine;

/// <summary>
/// How far out a full action's mark is (its sidecar's <c>crease_wide</c>: MocapDelivery.FullMark), from
/// two things measured as the game plays the clip (FullActionMarks writes them into the sidecar):
///
///   release_hand_out   how far to his own side of the middle stump's line the ball leaves his hand
///   stumps_hips_out    how far out his hips are as they pass his stumps (BallDelivery.BowlerStumpsX)
///
/// Both from his mark at its crease_wide, the lesser of the two arms' (the mirrored clip differs by up to
/// 2 cm); moving the mark moves both by the same amount (FullMark only shifts it sideways). The approved clips, measured 2026-12-20 at their own crease_wide:
///
///   clip           crease_wide  hand     hips
///   Starc          0.10         +0.103   0.500
///   Steyn          0.25         +0.465   0.502
///   Bumrah         0.25         +0.250   0.432
///   Malinga        0.60         +0.497   0.793
///   Jadeja         0.25         +0.496   0.489
///   Muralitharan   0.15         +0.055   0.496
///   Lyon           0.00         +0.536   0.830
///   Kuldeep        0.00         +0.230   0.826
///
/// The rule (2026-12-20), for every clip added since: his mark stays where every bowler's is (0) when
/// the ball leaves his hand at least <see cref="MocapDelivery.HandMin"/> (+0.05) to his side and his hips
/// pass the stumps at least <see cref="HipsMin"/> (0.43) out; else it moves out by the smallest 0.05 m
/// step that does both (both are least distances, so moving in never helps). His mark's shift from ball
/// to ball never takes his hand nearer than HandMin (MocapDelivery.FullJitter: for Starc and
/// Muralitharan among the approved clips too). The approved clips keep the marks they were approved
/// at; under the rule four would move: Starc 0.10 -> 0.05, Steyn 0.25 -> 0.20, Jadeja 0.25 -> 0.20 and
/// Malinga 0.60 -> 0.25.
///
/// CORRECTED 2026-12-20: the rule first also held a quick's and a medium-pacer's hips to at most 0.50 m
/// out (Starc, Steyn), which moved MocapAkhtar in to -0.04: his hand +0.06 m out on the hand bone (the
/// first measure), +0.071 on the ball's holder (this one), so with his mark's +/-0.10 m shift from ball
/// to ball the ball left across the middle stump on about one ball in seven. Malinga, a
/// medium-pacer, is approved at 0.79, so the bound was never the approved clips' either. It is gone; the hand's room is
/// kept in play instead.
/// </summary>
public static class CreaseRule
{
    /// The least his hips may be out as they pass his stumps (m): MocapBumrah's 0.43.
    public const float HipsMin = 0.43f;

    /// The clips approved before the rule, at the marks they were approved at.
    public static readonly string[] Approved =
    {
        "MocapStarc", "MocapSteyn", "MocapBumrah", "MocapMalinga", "MocapJadeja", "MocapMuralitharan", "MocapLyon", "MocapKuldeep",
    };

    /// From a right-armer's measured clip (FullActionMarks.Measure) and where its mark puts him (`d`: its
    /// toe_forward, toe_right, start_yaw_deg and crease_wide), how far to his side of the middle stump's
    /// line the ball leaves his hand, and how far out his hips are as they last cross his stumps.
    public static void Sides(FullActionMarks.Result r, MocapDelivery.Delivery d, out float handOut, out float hipsOut)
    {
        var mark = new AFInfo(Vector3.zero, new Vector3(0f, 90f, 0f), 0, 1f, 0, 0);
        AFInfo m = MocapDelivery.FullMark(mark, r.leftArm, d);
        Quaternion facing = Quaternion.Euler(m.startRot);
        float side = r.leftArm ? -1f : 1f;
        handOut = side * (m.startPos + facing * r.ball).z;
        hipsOut = float.NaN;
        for (int i = 1; i < r.hipsPath.Length; i++)
        {
            Vector3 a = m.startPos + facing * r.hipsPath[i - 1], b = m.startPos + facing * r.hipsPath[i];
            if (a.x < BallDelivery.BowlerStumpsX && b.x >= BallDelivery.BowlerStumpsX)
                hipsOut = side * Mathf.Lerp(a.z, b.z, (BallDelivery.BowlerStumpsX - a.x) / (b.x - a.x));
        }
    }

    /// Whether a mark `wide` further out than his measured one does both.
    public static bool Holds(float handOut, float hipsOut, float wide) =>
        handOut + wide >= MocapDelivery.HandMin - 1e-3f && hipsOut + wide >= HipsMin - 1e-3f;

    /// The crease_wide the rule gives, from where the ball leaves his hand and his hips pass the stumps
    /// with his mark at 0 (crease_wide subtracted).
    public static float Choose(float handAt0, float hipsAt0)
    {
        int k = 0;
        while (!Holds(handAt0, hipsAt0, k * Step))
            k++;
        return Mathf.Round(k * Step * 100f) / 100f;
    }

    /// The steps a mark moves out by (m).
    public const float Step = 0.05f;
}
