using NUnit.Framework;
using UnityEngine;

/// A captured action bowled by a medium-pacer (MocapDelivery.AsMedium): his own mark, run-up and
/// action speed when the clip's sidecar has medium values, the quick's otherwise.
public class MocapDeliveryTests
{
    private static MocapDelivery.Delivery Quick(MocapDelivery.Variant medium) => new MocapDelivery.Delivery
    {
        state = "Clip", action = 7, markForward = 1.1f, markWide = 0.6f, leftBack = 1.9f, runPace = 1f,
        actionSpeed = 1f, medium = medium,
    };

    [Test]
    public void MediumValuesReplaceTheQuicks()
    {
        var m = MocapDelivery.AsMedium(Quick(new MocapDelivery.Variant
        {
            markForward = 0.4f, markWide = 0.2f, leftBack = 1.2f, runPace = 0.9f, actionSpeed = 0.89f,
        }));
        Assert.AreEqual(0.4f, m.markForward, 1e-6f);
        Assert.AreEqual(0.2f, m.markWide, 1e-6f);
        Assert.AreEqual(1.2f, m.leftBack, 1e-6f);
        Assert.AreEqual(0.9f, m.runPace, 1e-6f);
        Assert.AreEqual(0.89f, m.actionSpeed, 1e-6f);
        Assert.AreEqual("Clip", m.state);
        Assert.AreEqual(7, m.action);
    }

    [Test]
    public void WithoutMediumValuesAMediumPacerBowlsItAsAQuick()
    {
        var m = MocapDelivery.AsMedium(Quick(null));
        Assert.AreEqual(1.1f, m.markForward, 1e-6f);
        Assert.AreEqual(1f, m.runPace, 1e-6f);
        Assert.AreEqual(1f, m.actionSpeed, 1e-6f);
    }

    /// With one clip, a bowler's draw is his own action or the clip, half and half; every choice
    /// comes up when there are more.
    [Test]
    public void TheDrawIsHisOwnActionOrAClipEquallyOften()
    {
        int own = 0, clip = 0;
        for (int roll = 0; roll < 1000; roll++)
            if (MocapDelivery.Pick(1, 1, roll) < 0) own++; else clip++;
        Assert.AreEqual(500, own);
        Assert.AreEqual(500, clip);
        var seen = new System.Collections.Generic.HashSet<int>();
        for (int roll = 0; roll < 30; roll++)
            seen.Add(MocapDelivery.Pick(1, 2, roll));
        CollectionAssert.AreEquivalent(new[] { -1, 0, 1 }, seen);
    }

    [Test]
    public void NoClipsMeansHisOwnAction()
    {
        Assert.AreEqual(-1, MocapDelivery.Pick(1, 0, 7));
        Assert.AreEqual(-1, MocapDelivery.Pick(0, 0, 7));
    }

    /// Forced (MocapDelivery.Force true: no choice of his own) a draw always lands on a clip, and a
    /// negative roll is a draw like any other.
    [Test]
    public void ForcedAlwaysAClip()
    {
        for (int roll = -5; roll < 50; roll++)
            Assert.GreaterOrEqual(MocapDelivery.Pick(0, 2, roll), 0);
        Assert.GreaterOrEqual(MocapDelivery.Pick(1, 1, int.MinValue), -1);
    }

    /// Each bowler draws when he is made, so a side of several gets a mix.
    [Test]
    public void BowlersDrawTheirOwn()
    {
        var rolls = new System.Collections.Generic.HashSet<int>();
        for (int i = 0; i < 8; i++)
            rolls.Add(new Bowler("B" + i, eBowlerKind.Fast).ActionRoll);
        Assert.Greater(rolls.Count, 1);
    }

    /// A clip marked for one kind of bowler is drawn only by that kind; an unmarked one by both.
    [Test]
    public void AClipForOneKindIsDrawnOnlyByThatKind()
    {
        var both = Quick(null);
        var medium = Quick(null); medium.pace = "medium";
        var fast = Quick(null); fast.pace = "fast";
        Assert.IsTrue(MocapDelivery.Serves(both, MocapDelivery.PaceAction));
        Assert.IsTrue(MocapDelivery.Serves(both, MocapDelivery.MediumAction));
        Assert.IsFalse(MocapDelivery.Serves(medium, MocapDelivery.PaceAction));
        Assert.IsTrue(MocapDelivery.Serves(medium, MocapDelivery.MediumAction));
        Assert.IsTrue(MocapDelivery.Serves(fast, MocapDelivery.PaceAction));
        Assert.IsFalse(MocapDelivery.Serves(fast, MocapDelivery.MediumAction));
    }

    /// MocapMalinga is a medium-pacer's action (its arm speed, measured 2026-12-11): it loads, and
    /// only a medium-pacer may draw it.
    [Test]
    public void MalingaIsAMediumPacersAction()
    {
        MocapDelivery.Reload();
        var found = System.Array.Find(MocapDelivery.Captured, d => d.state == "MocapMalinga");
        Assert.AreEqual("MocapMalinga", found.state, "no MocapMalinga sidecar loaded");
        Assert.AreEqual("medium", found.pace);
        Assert.IsFalse(MocapDelivery.Serves(found, MocapDelivery.PaceAction));
        Assert.IsTrue(MocapDelivery.Serves(found, MocapDelivery.MediumAction));
    }

    /// A full-length action's mark puts the clip's own front toe on the crease where every bowler's
    /// lands: back by the clip's forward travel, out by its sideways travel, mirrored for a left-armer.
    [Test]
    public void AFullActionsMarkPutsItsFrontToeOnTheCrease()
    {
        var mark = new AFInfo(new Vector3(-25f, 0f, 2.3f), new Vector3(0f, 90f, 0f), 4, 4.5f, 0, 2);
        var d = Quick(null); d.full = true; d.toeForward = 9.315f; d.toeRight = 2.317f;
        foreach (bool left in new[] { false, true })
        {
            AFInfo m = MocapDelivery.FullMark(mark, left, d);
            Quaternion facing = Quaternion.Euler(m.startRot);
            Vector3 toe = m.startPos + facing * new Vector3(left ? -d.toeRight : d.toeRight, 0f, d.toeForward);
            Assert.AreEqual(MocapDelivery.ToeAtReleaseX, toe.x, 1e-4f, left ? "left" : "right");
            Assert.AreEqual(left ? -MocapDelivery.ToeAtReleaseZ : MocapDelivery.ToeAtReleaseZ, toe.z, 1e-4f, left ? "left" : "right");
            Assert.AreEqual(left ? -2.807f : 2.807f, m.startPos.z, 1e-3f, "starts out wide on his left (a left-armer's right)");
            Assert.AreEqual(-18.415f, m.startPos.x, 1e-3f);
        }
    }

    /// On a ball he oversteps, a full action's mark is that much further on: his front toe lands
    /// NoBalls.OverstepBy past where it would, for either arm (FrontFoot moves only a jogging bowler).
    [Test]
    public void AnOverstepMovesAFullActionsMarkOn()
    {
        var mark = new AFInfo(new Vector3(-25f, 0f, 2.3f), new Vector3(0f, 90f, 0f), 4, 4.5f, 0, 2);
        var d = Quick(null); d.full = true; d.toeForward = 9.315f; d.toeRight = 2.317f;
        foreach (bool left in new[] { false, true })
        {
            AFInfo m = MocapDelivery.FullMark(mark, left, d, NoBalls.OverstepBy);
            Vector3 toe = m.startPos + Quaternion.Euler(m.startRot) * new Vector3(left ? -d.toeRight : d.toeRight, 0f, d.toeForward);
            Assert.AreEqual(MocapDelivery.ToeAtReleaseX + NoBalls.OverstepBy, toe.x, 1e-4f, left ? "left" : "right");
            Assert.AreEqual(MocapDelivery.FullMark(mark, left, d).startPos.z, m.startPos.z, 1e-4f, "no wider or closer");
        }
    }

    /// A full action that starts turned along his run-up: his mark faces that way (to a right-armer's
    /// right, a left-armer's left) and his front toe still lands on the crease.
    [Test]
    public void AFullActionsMarkFacesAlongHisRunUp()
    {
        var mark = new AFInfo(new Vector3(-25f, 0f, 2.3f), new Vector3(0f, 90f, 0f), 4, 4.5f, 0, 2);
        var d = Quick(null); d.full = true; d.toeForward = 12f; d.toeRight = -1.5f; d.startYaw = 20f;
        foreach (bool left in new[] { false, true })
        {
            AFInfo m = MocapDelivery.FullMark(mark, left, d);
            Assert.AreEqual(left ? 70f : 110f, m.startRot.y, 1e-3f, left ? "left" : "right");
            Vector3 toe = m.startPos + Quaternion.Euler(m.startRot) * new Vector3(left ? -d.toeRight : d.toeRight, 0f, d.toeForward);
            Assert.AreEqual(MocapDelivery.ToeAtReleaseX, toe.x, 1e-4f, left ? "left" : "right");
            Assert.AreEqual(left ? -MocapDelivery.ToeAtReleaseZ : MocapDelivery.ToeAtReleaseZ, toe.z, 1e-4f, left ? "left" : "right");
        }
    }

    /// His own action is a choice in the draw only when the clips he may draw are bowled off the
    /// game's run: never beside full-length actions, never when forced.
    [Test]
    public void HisOwnActionIsNeverDrawnBesideFullActions()
    {
        var run = Quick(null);
        var full = Quick(null); full.full = true;
        var runs = new System.Collections.Generic.List<MocapDelivery.Delivery> { run };
        var fulls = new System.Collections.Generic.List<MocapDelivery.Delivery> { full };
        Assert.AreEqual(1, MocapDelivery.OwnChoices(false, runs));
        Assert.AreEqual(0, MocapDelivery.OwnChoices(false, fulls));
        Assert.AreEqual(0, MocapDelivery.OwnChoices(true, runs));
        for (int roll = 0; roll < 50; roll++)
            Assert.GreaterOrEqual(MocapDelivery.Pick(MocapDelivery.OwnChoices(false, fulls), fulls.Count, roll), 0);
    }

    /// Every full action's sidecar holds what FullActionMarks measures as the game plays it: he faces
    /// straight ahead where the clip starts (its import turn and his mark's facing), and his front toe
    /// at the release is where the sidecar says. Fails until Measure Full Action Marks has been run
    /// after a clip, sidecar or controller change.
    [Test]
    public void FullActionSidecarsHoldWhatIsMeasured()
    {
        MocapDelivery.Reload();
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
        {
            if (!d.full)
                continue;
            MocapBowlerImport.Sidecar side = MocapBowlerImport.ReadSidecar(MocapBowlerImport.Folder + d.state + ".fbx");
            foreach (bool left in new[] { false, true })
            {
                string who = d.state + (left ? " (left-armer)" : "");
                FullActionMarks.Result r = FullActionMarks.Measure(d.state, side, left);
                Assert.IsTrue(r.reached, who + " never reached its release");
                // His facing is his body's from his mark to the clip's end (its turn is root motion), so
                // nothing turns him on the spot into it from Idle or out of it to its exit_to state.
                // (Unity's body facing, which the root follows, and the hips and shoulders measured here
                // differ by up to 12 degrees as Jadeja stands: measured 2026-12-19.)
                Assert.AreEqual(0f, r.entryYaw, 12f, who + ": turns on the spot from Idle");
                Assert.AreEqual(0f, r.endTurn, 20f, who + ": turns on the spot as it hands over");
                Assert.LessOrEqual(r.exitSwing, 20f, who + ": swings round in the blend out");
                // His mark faces start_yaw_deg (mirrored for a left-armer): with it he delivers down the
                // pitch, as captured; with it wrong or the wrong way round he delivers across it.
                float yaw = left ? -d.startYaw : d.startYaw;
                Assert.AreEqual(0f, Mathf.DeltaAngle(0f, yaw + r.releaseYaw), 30f, who + ": delivers across the pitch");
                Assert.AreEqual(d.toeForward, r.frontToe.z, 0.03f, who + " toe forward");
                Assert.AreEqual(left ? -d.toeRight : d.toeRight, r.frontToe.x, 0.03f, who + " toe right");
            }
        }
    }

    /// MocapMalinga is a full-length action: its sidecar says so and carries where its front toe goes.
    [Test]
    public void MalingaIsAFullLengthAction()
    {
        MocapDelivery.Reload();
        var found = System.Array.Find(MocapDelivery.Captured, d => d.state == "MocapMalinga");
        Assert.IsTrue(found.full);
        Assert.Greater(found.toeForward, 5f);
        // toe_right is in the facing along his run-up (start_yaw_deg), so its side is the clip's own:
        // FullActionSidecarsHoldWhatIsMeasured checks the value.
        Assert.AreNotEqual(0f, found.toeRight);
    }

    /// A spinner draws only a clip marked "spin", and a quick or medium-pacer never does (2026-12-18:
    /// the spinners' own full actions, Lyon and Muralitharan, Kuldeep and Jadeja).
    [Test]
    public void SpinnersDrawOnlySpinClips()
    {
        var spin = Quick(null); spin.pace = "spin";
        var both = Quick(null);
        Assert.IsTrue(MocapDelivery.Serves(spin, MocapDelivery.SpinAction));
        Assert.IsFalse(MocapDelivery.Serves(spin, MocapDelivery.PaceAction));
        Assert.IsFalse(MocapDelivery.Serves(spin, MocapDelivery.MediumAction));
        Assert.IsFalse(MocapDelivery.Serves(both, MocapDelivery.SpinAction));
    }

    /// Where full-length actions serve him, a bowler draws only among them: not his own action and
    /// not a clip bowled off the game's run (2026-12-18: "we want the full action for all the bowlers,
    /// not the standard running animation"). Round the wicket, where no full action is bowled, he
    /// draws as before.
    [Test]
    public void FullActionsReplaceTheGamesRun()
    {
        var run = Quick(null); run.state = "Run";
        var fullA = Quick(null); fullA.state = "FullA"; fullA.full = true;
        var fullB = Quick(null); fullB.state = "FullB"; fullB.full = true;
        var spin = Quick(null); spin.state = "Spin"; spin.full = true; spin.pace = "spin";
        var clips = new[] { run, fullA, spin, fullB };
        var over = MocapDelivery.Usable(clips, MocapDelivery.PaceAction, false, d => true);
        CollectionAssert.AreEqual(new[] { "FullA", "FullB" }, over.ConvertAll(d => d.state));
        var round = MocapDelivery.Usable(clips, MocapDelivery.PaceAction, true, d => true);
        CollectionAssert.AreEqual(new[] { "Run" }, round.ConvertAll(d => d.state));
        var notInController = MocapDelivery.Usable(clips, MocapDelivery.PaceAction, false, d => d.state == "Run");
        CollectionAssert.AreEqual(new[] { "Run" }, notInController.ConvertAll(d => d.state));
        var spinner = MocapDelivery.Usable(clips, MocapDelivery.SpinAction, false, d => true);
        CollectionAssert.AreEqual(new[] { "Spin" }, spinner.ConvertAll(d => d.state));
    }

    /// The project's clips: a quick, a medium-pacer and a spinner each have full-length actions to
    /// draw from, the left-armers' clips say so, and every full action has its measured front toe.
    [Test]
    public void EveryKindOfBowlerHasFullActions()
    {
        MocapDelivery.Reload();
        foreach (int own in new[] { MocapDelivery.PaceAction, MocapDelivery.MediumAction, MocapDelivery.SpinAction })
            Assert.GreaterOrEqual(MocapDelivery.Usable(MocapDelivery.Captured, own, false, d => true).FindAll(d => d.full).Count, 2,
                                  $"own action {own}");
        foreach (string left in new[] { "MocapStarc", "MocapKuldeep", "MocapJadeja" })
            Assert.IsTrue(System.Array.Find(MocapDelivery.Captured, d => d.state == left).leftArmClip, left);
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
            if (d.full)
                Assert.Greater(d.toeForward, 1f, d.state + ": no measured toe (CricketVR > Bowling > Measure Full Action Marks)");
    }

    /// Each full action is wired as the game plays it: entered from Idle on its own Action, in real
    /// time (not the ball's Time), and a left-armer's clip mirrored the other way from the bowler.
    [Test]
    public void FullActionsAreWiredFromIdleAtTheirOwnSpeed()
    {
        var ctrl = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(BowlerMirrorSetup.ControllerPath);
        Assert.IsNotNull(ctrl);
        Assert.IsTrue(System.Array.Exists(ctrl.parameters, p => p.name == MocapDelivery.ClipMirrorParam));
        UnityEditor.Animations.AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        UnityEditor.Animations.AnimatorState idle = System.Array.Find(sm.states, c => c.state.name == "Idle").state;
        MocapDelivery.Reload();
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
        {
            if (!d.full)
                continue;
            UnityEditor.Animations.AnimatorState st = System.Array.Find(sm.states, c => c.state.name == d.state).state;
            Assert.IsNotNull(st, d.state);
            Assert.IsFalse(st.speedParameterActive, d.state + " plays at the ball's Time");
            Assert.IsTrue(st.mirrorParameterActive, d.state + " is never mirrored");
            MocapBowlerImport.Sidecar side = MocapBowlerImport.ReadSidecar(MocapBowlerImport.Folder + d.state + ".fbx");
            Assert.IsTrue(System.Array.Exists(st.transitions, t => t.destinationState != null &&
                t.destinationState.name == side.exit_to && Mathf.Approximately(t.exitTime, side.exit_time)),
                d.state + ": does not leave for " + side.exit_to + " at " + side.exit_time);
            Assert.AreEqual(d.leftArmClip ? MocapDelivery.ClipMirrorParam : AnimatedBowler.MirrorParam, st.mirrorParameter, d.state);
            Assert.IsTrue(System.Array.Exists(idle.transitions, t => t.destinationState == st &&
                System.Array.Exists(t.conditions, c => c.parameter == "Action" && c.threshold == d.action)), d.state + ": no way in from Idle");
        }
    }

    /// The clips in the project: every one loads with an action speed, and a medium variant only
    /// when its sidecar has a medium run-up pace.
    [Test]
    public void SidecarsLoad()
    {
        MocapDelivery.Reload();
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
        {
            Assert.Greater(d.actionSpeed, 0f, d.state);
            if (d.medium != null)
            {
                Assert.Greater(d.medium.runPace, 0f, d.state);
                Assert.Greater(d.medium.actionSpeed, 0f, d.state);
            }
        }
    }
}
