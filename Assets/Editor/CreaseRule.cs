using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// How far out a full action's mark is (its sidecar's <c>crease_wide</c>: MocapDelivery.FullMark), from
/// two things measured as the game plays the clip (FullActionMarks writes them into the sidecar):
///
///   release_hand_out   how far to his own side of the middle stump's line the ball leaves his hand,
///                      with the nearest of the grips his kind bowls (Sides)
///   stumps_hips_out    how far out his hips are as they pass his stumps (BallDelivery.BowlerStumpsX)
///
/// Both from his mark at its crease_wide, the lesser of the two arms' (the mirrored clip's nearest grip
/// differs by at most 0.4 cm, 2026-12-20; the test allows 2 cm); moving the mark moves both by the same amount (FullMark only shifts it sideways). The approved
/// clips, measured 2026-12-20 at their own crease_wide (hand: the nearest grip; bare: the holder with no
/// wrist turn, the first measure). The hand figures are the sidecars'; a separate per-grip run the same
/// day read 1 mm different for two clips (Lyon +0.536, Narine +0.351):
///
///   clip           crease_wide  hand     bare     hips
///   Starc          0.10         +0.037   +0.103   0.500
///   Steyn          0.25         +0.392   +0.465   0.502
///   Bumrah         0.25         +0.208   +0.250   0.432
///   Malinga        0.60         +0.457   +0.497   0.793
///   Jadeja         0.25         +0.487   +0.496   0.489
///   Muralitharan   0.15         -0.021   +0.055   0.496
///   Lyon           0.00         +0.537   +0.536   0.830
///   Kuldeep        0.00         +0.133   +0.230   0.826
///
/// The rule (2026-12-20), for every clip added since: his mark stays where every bowler's is (0) when
/// the ball leaves his hand at least <see cref="MocapDelivery.HandMin"/> (+0.05) to his side and his hips
/// pass the stumps at least <see cref="HipsMin"/> (0.43) out; else it moves out by the smallest 0.05 m
/// step that does both (both are least distances, so moving in never helps). His mark's shift from ball
/// to ball never takes his hand nearer than HandMin (MocapDelivery.FullJitter: for Starc, Muralitharan
/// and Kuldeep among the approved clips too; Starc's and Muralitharan's shift is now always out). The
/// approved clips keep the marks they were approved at; under the rule five would move: Starc 0.10 ->
/// 0.15, Steyn 0.25 -> 0.20, Jadeja 0.25 -> 0.20, Malinga 0.60 -> 0.25 and Muralitharan 0.15 -> 0.25.
///
/// CORRECTED 2026-12-20 (review): release_hand_out was first measured on the ball's holder with the
/// hand as the animation poses it. The game lets the ball go from the grip's centre with the wrist
/// turned by the grip (BowlerGrip.ReleaseCentre), up to 10.6 cm nearer the stumps (MocapChahal);
/// Muralitharan's leg-break left 2.1 cm across the middle stump's line at his approved mark. The nearest
/// grip, measured per clip and arm (2026-12-20): the leg-cutter for every quick and medium-pacer (their
/// off-cutter the furthest), the top-spinner or arm ball for an off-spinner (within 0.7 cm of each
/// other: Jadeja 0.6-0.7, Harbhajan 0.4-0.5, Shakib 0.2-0.3, Narine 0.2, Ashwin and Lyon 0), the flighted ball for a leg-spinner, the leg-break for the mystery spinner. Checked in Play mode (the Nets, 2026-12-20, each grip
/// forced on one ball, the ball's own shift taken off): Muralitharan's leg-break -0.031 (R) and -0.035
/// (L) against -0.017 and -0.021 here, his off-break +0.096 against +0.111, Starc's leg-cutter +0.043
/// (R) against +0.039, Kuldeep's flighted ball (R) +0.128 against +0.135, Archer's leg-cutter +0.102 (L) against
/// +0.090 (his clip before its spine_share re-make; +0.118 now): within 1.5 cm either way, inside
/// HandMin's 5 cm.
///
/// CORRECTED 2026-12-20: the rule first also held a quick's and a medium-pacer's hips to at most 0.50 m
/// out (Starc, Steyn), which moved MocapAkhtar in to -0.04: his hand +0.06 m out on the hand bone (the
/// first measure), +0.071 on the bare holder, so with his mark's +/-0.10 m shift from ball to ball the
/// ball left across the middle stump on about one ball in seven by that measure; by the grip-turned
/// one (below) his leg-cutter left from +0.022, across on about two leg-cutters in five. Malinga, a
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

    /// From a measured clip (FullActionMarks.Measure) and where its mark puts him (`d`: its toe_forward,
    /// toe_right, start_yaw_deg, crease_wide and kind), how far to his side of the middle stump's line the
    /// ball leaves his hand, and how far out his hips are as they last cross his stumps. The ball leaves
    /// where the game lets it go (BowlerGrip.ReleaseCentre): his hand turned by the grip's wrist work.
    /// That differs by grip, by up to 13.8 cm across (a quick's off-cutter against his leg-cutter: Cummins
    /// 13.7-13.8, Steyn 13.7, Starc and Boult 13.6-13.7, by arm; 2026-12-20), so this is the nearest of every grip his kind bowls
    /// (Grips), to a right- and a left-handed batter.
    public static void Sides(FullActionMarks.Result r, MocapDelivery.Delivery d, out float handOut, out float hipsOut)
    {
        var mark = new AFInfo(Vector3.zero, new Vector3(0f, 90f, 0f), 0, 1f, 0, 0);
        AFInfo m = MocapDelivery.FullMark(mark, r.leftArm, d);
        Quaternion facing = Quaternion.Euler(m.startRot);
        float side = r.leftArm ? -1f : 1f;
        // The ball's line (AnimatedBowler.BallLine): his mark's before FullMark turned it, from his mark.
        Vector3 travel = Quaternion.Inverse(facing) * (Quaternion.Euler(mark.startRot) * Vector3.forward);
        handOut = float.PositiveInfinity;
        foreach (BowlerGrips.Grip g in Grips(d.kind))
            for (float off = -1f; off <= 1f; off += 2f)
            {
                Vector3 ball = BowlerGrip.ReleaseCentre(g, r.hand, r.index1, r.middle1, r.little1, r.leftArm, travel, off);
                handOut = Mathf.Min(handOut, side * (m.startPos + facing * ball).z);
            }
        hipsOut = float.NaN;
        for (int i = 1; i < r.hipsPath.Length; i++)
        {
            Vector3 a = m.startPos + facing * r.hipsPath[i - 1], b = m.startPos + facing * r.hipsPath[i];
            if (a.x < BallDelivery.BowlerStumpsX && b.x >= BallDelivery.BowlerStumpsX)
                hipsOut = side * Mathf.Lerp(a.z, b.z, (BallDelivery.BowlerStumpsX - a.x) / (b.x - a.x));
        }
    }

    /// The grips a kind of bowler bowls with (BowlerGrips.For): his stock ball's and every variation's
    /// (BowlerRepertoire), each once. A mystery spinner's "stock ball" (seam up) he never bowls in a
    /// match (OpenNets, OverPlanner); kept, it can only make the least stricter. A kind the game does not
    /// know gets every kind's.
    public static List<BowlerGrips.Grip> Grips(string kind)
    {
        var grips = new List<BowlerGrips.Grip>();
        eBowlerKind[] kinds = System.Enum.TryParse(kind, out eBowlerKind k)
            ? new[] { k } : (eBowlerKind[])System.Enum.GetValues(typeof(eBowlerKind));
        foreach (eBowlerKind each in kinds)
        {
            var deliveries = new List<eDelivery> { BowlerRepertoire.StockBall(each) };
            foreach (BowlerRepertoire.Weighted w in BowlerRepertoire.VariationWeights(each))
                deliveries.Add(w.delivery);
            foreach (eDelivery del in deliveries)
            {
                BowlerGrips.Grip g = BowlerGrips.For(new BowlingParams { kind = each, delivery = del });
                if (!grips.Contains(g))
                    grips.Add(g);
            }
        }
        return grips;
    }

    /// Whether a mark `wide` further out than his measured one does both.
    public static bool Holds(float handOut, float hipsOut, float wide) =>
        handOut + wide >= MocapDelivery.HandMin - 1e-3f && hipsOut + wide >= HipsMin - 1e-3f;

    /// The crease_wide the rule gives, from where the ball leaves his hand and his hips pass the stumps
    /// with his mark at 0 (crease_wide subtracted).
    public static float Choose(float handAt0, float hipsAt0)
    {
        if (float.IsNaN(handAt0) || float.IsNaN(hipsAt0))
            return float.NaN;       // not measured: no mark, rather than a search that never ends
        int k = 0;
        while (!Holds(handAt0, hipsAt0, k * Step))
            k++;
        return Mathf.Round(k * Step * 100f) / 100f;
    }

    /// The steps a mark moves out by (m).
    public const float Step = 0.05f;
}
