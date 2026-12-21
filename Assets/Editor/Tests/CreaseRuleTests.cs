using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// Where each full action's ball leaves his hand and his hips pass the stumps, as the game plays it
/// (CreaseRule): measured and written in its sidecar, and the rule his mark is set by.
public class CreaseRuleTests
{
    private static IEnumerable<(MocapDelivery.Delivery d, MocapBowlerImport.Sidecar side)> FullActions()
    {
        MocapDelivery.Reload();
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
            if (d.full)
                yield return (d, MocapBowlerImport.ReadSidecar(MocapBowlerImport.Folder + d.state + ".fbx"));
    }

    /// The sidecar's release_hand_out and stumps_hips_out are what the clip does from its mark now, for
    /// either arm (a re-export, a new crease_wide or a moved clip_offset without re-measuring fails here).
    [Test]
    public void SidecarSidesAreWhatItDoes()
    {
        foreach ((MocapDelivery.Delivery d, MocapBowlerImport.Sidecar side) in FullActions())
        {
            Assert.IsFalse(float.IsNaN(side.release_hand_out), d.state + ": no release_hand_out (Measure Full Action Marks)");
            Assert.IsFalse(float.IsNaN(side.stumps_hips_out), d.state + ": no stumps_hips_out (Measure Full Action Marks)");
            foreach (bool left in new[] { false, true })
            {
                string who = d.state + (left ? " (left-armer)" : "");
                FullActionMarks.Result r = FullActionMarks.Measure(d.state, side, left);
                Assert.IsTrue(r.reached, who + " never reached its release");
                CreaseRule.Sides(r, d, out float hand, out float hips);
                Assert.AreEqual(side.release_hand_out, hand, 0.02f, who + ": the ball leaves his hand elsewhere");
                Assert.AreEqual(side.stumps_hips_out, hips, 0.02f, who + ": his hips pass the stumps elsewhere");
            }
        }
    }

    /// Every full action, approved or new, lets the ball go to his side of the middle stump and passes
    /// the stumps with his hips out (2026-12-19: "the reference point is the landing foot position on the
    /// crease, as well as the hand release point").
    /// Two approved clips' nearest grip leaves nearer than HandMin from the mark they were approved at
    /// (Starc +0.037, Muralitharan -0.021: CreaseRule); every ball's shift keeps theirs out instead
    /// (MocapDelivery.FullJitter, TheShiftEachBallKeepsHisHandOnHisSide). No other clip may need it.
    private static readonly string[] KeptOutByTheShift = { "MocapStarc", "MocapMuralitharan" };

    [Test]
    public void EveryFullActionBowlsFromHisSide()
    {
        foreach ((MocapDelivery.Delivery d, MocapBowlerImport.Sidecar side) in FullActions())
        {
            bool kept = System.Array.IndexOf(KeptOutByTheShift, d.state) >= 0;
            Assert.AreEqual(kept, side.release_hand_out < MocapDelivery.HandMin - 1e-3f,
                $"{d.state}: ball {side.release_hand_out:F3} m his side from his mark; listed as kept out by the shift: {kept}");
            Assert.IsTrue(CreaseRule.Holds(kept ? MocapDelivery.HandMin : side.release_hand_out, side.stumps_hips_out, 0f),
                $"{d.state}: ball {side.release_hand_out:F3} m his side (least {MocapDelivery.HandMin}), hips {side.stumps_hips_out:F3} m out (least {CreaseRule.HipsMin})");
        }
    }

    /// Each clip added since the rule sits on the mark it gives; the approved ones keep theirs.
    [Test]
    public void NewClipsSitWhereTheRulePutsThem()
    {
        int checkedNew = 0;
        foreach ((MocapDelivery.Delivery d, MocapBowlerImport.Sidecar side) in FullActions())
        {
            if (System.Array.IndexOf(CreaseRule.Approved, d.state) >= 0)
                continue;
            float want = CreaseRule.Choose(side.release_hand_out - side.crease_wide, side.stumps_hips_out - side.crease_wide);
            Assert.AreEqual(want, side.crease_wide, 1e-3f, d.state + " crease_wide");
            checkedNew++;
        }
        Assert.GreaterOrEqual(checkedNew, 14, "the fourteen clips of 2026-12-20 (fifteen less Akram, removed in round 2)");
    }

    /// The rule: his own mark when it does both, else the smallest 0.05 m step out that does. The named
    /// clips' figures are theirs from his mark at 0 (2026-12-20, the nearest grip: sidecar less crease_wide).
    [Test]
    public void ChooseKeepsHisMarkElseTheSmallestStep()
    {
        Assert.AreEqual(0f, CreaseRule.Choose(0.142f, 0.556f), 1e-4f, "MocapAkhtar: his own mark does both");
        Assert.AreEqual(0.05f, CreaseRule.Choose(0.143f, 0.397f), 1e-4f, "MocapRashid: 0.05 m out for his hips");
        Assert.AreEqual(0.40f, CreaseRule.Choose(0.122f, 0.071f), 1e-4f, "MocapAnderson: 0.40 m out for his hips");
        Assert.AreEqual(0.05f, CreaseRule.Choose(0.02f, 0.60f), 1e-4f, "his hand short of +0.05 by 0.03: one step out");
        Assert.AreEqual(0.10f, CreaseRule.Choose(-0.04f, 0.60f), 1e-4f, "his hand across the middle stump by 0.04: two steps out");
        Assert.IsNaN(CreaseRule.Choose(float.NaN, 0.60f), "a clip not measured gets no mark (and the search ends)");
        Assert.IsNaN(CreaseRule.Choose(0.10f, float.NaN), "nor without its hips");
    }

    /// Ball to ball his mark moves up to 0.10 m either way (AnimatedBowler.CreaseVary), but never so
    /// near the stumps that the ball leaves his hand less than HandMin to his side. A clip with room for
    /// the whole draw gets it unchanged; one without gets it spread over the room it has, so every draw
    /// still lands on its own spot ("No bowler lands on the same spot twice").
    [Test]
    public void TheShiftEachBallKeepsHisHandOnHisSide()
    {
        float vary = AnimatedBowler.CreaseVary;
        int spread = 0;
        foreach ((MocapDelivery.Delivery d, MocapBowlerImport.Sidecar _) in FullActions())
        {
            bool room = d.handOut - vary >= MocapDelivery.HandMin;
            float last = float.NegativeInfinity;
            for (int i = 0; i <= 20; i++)
            {
                float j = -vary + i * vary / 10f;
                float shift = MocapDelivery.FullJitter(d, j, vary);
                string at = $"{d.state} at a {j:F2} m draw";
                Assert.GreaterOrEqual(d.handOut + shift, MocapDelivery.HandMin - 1e-4f, at + ": his hand too near the stumps");
                Assert.LessOrEqual(shift, vary + 1e-5f, at + ": further out than any draw");
                Assert.Greater(shift, last, at + ": two draws on one spot");
                if (room)
                    Assert.AreEqual(j, shift, 1e-5f, at + ": room for it, moved anyway");
                last = shift;
            }
            spread += room ? 0 : 1;
        }
        // 2026-12-20 (round 2, re-measured), with the nearest grip: Starc, Muralitharan and Kuldeep
        // (approved), Lee, Akhtar and Archer have less room than the whole draw. Akram is removed; Boult's
        // re-made clip, on its new mark, releases 0.168 m out and has room.
        Assert.AreEqual(6, spread, "clips whose shift is spread over less than the draw");
    }

    /// The grips each kind's release is measured with: his stock ball's and every variation's.
    [Test]
    public void EachKindIsMeasuredWithEveryGripItBowls()
    {
        string Names(string kind) => string.Join(",", CreaseRule.Grips(kind).ConvertAll(g => g.name));
        Assert.AreEqual("Seam up,Off-cutter,Leg-cutter,Inswinger,Outswinger,Slower ball", Names("Fast"));
        Assert.AreEqual("Seam up,Outswinger,Inswinger,Off-cutter,Leg-cutter,Slower ball", Names("Medium"));
        Assert.AreEqual("Off-break,Top-spinner,Arm ball,Flighted", Names("OffSpin"));
        Assert.AreEqual("Leg-break,Googly,Top-spinner,Flipper,Flighted", Names("LegSpin"));
        Assert.AreEqual("Seam up,Off-break,Leg-break,Googly,Carrom ball,Top-spinner", Names("Mystery"));
        Assert.Greater(CreaseRule.Grips("").Count, CreaseRule.Grips("Mystery").Count, "an unknown kind gets every kind's grips");
    }

    /// Each full action has its own Action: two on one value would both be wired from Idle and one
    /// would never play.
    [Test]
    public void EveryFullActionHasItsOwnAction()
    {
        var seen = new Dictionary<int, string>();
        foreach ((MocapDelivery.Delivery d, MocapBowlerImport.Sidecar _) in FullActions())
        {
            Assert.IsFalse(seen.ContainsKey(d.action), $"{d.state} and {(seen.TryGetValue(d.action, out string o) ? o : "")} share Action {d.action}");
            seen[d.action] = d.state;
        }
    }
}
