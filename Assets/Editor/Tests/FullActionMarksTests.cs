using NUnit.Framework;
using UnityEngine;

/// <summary>
/// His mark's facing (a full action's start_yaw_deg) turns the clip so the game plays it as captured:
/// his facing at the release, from that mark with the clip's turn as root motion, is the capture's own
/// (the turn in the pose). Until 2026-12-19 the mark faced his body 0.3 s into the clip, and a bowler
/// turning as he steps off had his whole run-up turned with it: Bumrah's straight run-up came in from
/// 1.2 m across the stumps' line, 7 degrees off. Fails until Measure Full Action Marks has been run
/// after a clip, sidecar or controller change.
/// </summary>
public class FullActionMarksTests
{
    [Test]
    public void TheGameTurnsHimThroughTheClipAsCaptured()
    {
        MocapDelivery.Reload();
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
        {
            if (!d.full)
                continue;
            string path = MocapBowlerImport.Folder + d.state + ".fbx";
            MocapBowlerImport.Sidecar side = MocapBowlerImport.ReadSidecar(path);
            FullActionMarks.Result captured;
            try
            {
                MocapBowlerImport.Configure(path, bakeTurn: true);
                captured = FullActionMarks.Measure(d.state, side, false);
            }
            finally
            {
                MocapBowlerImport.Configure(path);
            }
            FullActionMarks.Result game = FullActionMarks.Measure(d.state, side, false);
            Assert.IsTrue(captured.reached && game.reached, d.state + " never reached its release");
            Assert.AreEqual(0f, Mathf.DeltaAngle(captured.releaseYaw, d.startYaw + game.releaseYaw), 1f,
                            d.state + ": his mark turns his run-up off where it was captured");
        }
    }

    /// The front foot is the reference the marks are set by (MocapDelivery.FullMark puts its toe on
    /// the popping crease at the release). It must be down before the release and stay where it came
    /// down, or the toe the mark is set by is not where the foot lands. Measured 2026-12-19 (Measure
    /// Full Action Marks logs the right-armer; this checks both arms): every clip lands 0.06-0.15 s
    /// before the release and slides at most 1.0 cm (Bumrah); the toe first comes within 1 cm of its
    /// height at the release at most 3.5 cm back (Muralitharan's swings in low, the last 1 cm along
    /// the ground). At the release that height is within 3 cm of the lowest the toe went.
    [Test]
    public void TheFrontFootLandsWhereTheMarkPutsItAndStays()
    {
        MocapDelivery.Reload();
        int measured = 0;
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
        {
            if (!d.full)
                continue;
            measured++;
            MocapBowlerImport.Sidecar side = MocapBowlerImport.ReadSidecar(MocapBowlerImport.Folder + d.state + ".fbx");
            foreach (bool left in new[] { false, true })
            {
                string who = d.state + (left ? " (left-armer)" : "");
                FullActionMarks.Result r = FullActionMarks.Measure(d.state, side, left);
                Assert.IsTrue(r.reached, who + " never reached its release");
                Assert.Greater(r.landedBefore, 0.04f, who + ": front foot not down before the release");
                Assert.Less(r.frontToe.y - r.toeGroundY, 0.03f, who + ": front toe off the ground at the release");
                Assert.Less(FullActionMarks.Flat(r.frontToe - r.landedToe), 0.02f, who + ": front foot slides from where it landed");
                Assert.Less(FullActionMarks.Flat(r.frontToe - r.touchedToe), 0.05f, who + ": front foot skids in to where it plants");
            }
        }
        Assert.Greater(measured, 0, "no full actions to measure");
    }
}
