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
}
