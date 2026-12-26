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
    /// only a medium-pacer may draw it, with either arm.
    [Test]
    public void MalingaIsAMediumPacersAction()
    {
        MocapDelivery.Reload();
        var found = System.Array.Find(MocapDelivery.Captured, d => d.state == "MocapMalinga");
        Assert.AreEqual("MocapMalinga", found.state, "no MocapMalinga sidecar loaded");
        foreach (bool left in new[] { false, true })
        {
            Assert.IsFalse(MocapDelivery.Serves(found, MocapDelivery.PaceAction, eBowlerKind.Fast, left), "a quick");
            Assert.IsTrue(MocapDelivery.Serves(found, MocapDelivery.MediumAction, eBowlerKind.Medium, left), "a medium-pacer");
        }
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
                // differ by up to 12 degrees as Jadeja stands: measured 2026-12-19. Re-exported on
                // 2026-12-19 with no action turn, Jadeja's clip measures 12.9 degrees here: his body
                // turns that much on the spot in the 0.2 s blend in. This was 11.7 before.)
                Assert.AreEqual(0f, r.entryYaw, 15f, who + ": turns on the spot from Idle");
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

    /// Of the clips that name no kind (the pace rule), a spinner draws only one marked "spin", and a
    /// quick or medium-pacer never does (2026-12-18, before the clips named their kind on 2026-12-19).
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
        const int pace = MocapDelivery.PaceAction;
        var over = MocapDelivery.Usable(clips, pace, eBowlerKind.Fast, false, false, d => true);
        CollectionAssert.AreEqual(new[] { "FullA", "FullB" }, over.ConvertAll(d => d.state));
        var round = MocapDelivery.Usable(clips, pace, eBowlerKind.Fast, false, true, d => true);
        CollectionAssert.AreEqual(new[] { "Run" }, round.ConvertAll(d => d.state));
        var notInController = MocapDelivery.Usable(clips, pace, eBowlerKind.Fast, false, false, d => d.state == "Run");
        CollectionAssert.AreEqual(new[] { "Run" }, notInController.ConvertAll(d => d.state));
        var spinner = MocapDelivery.Usable(clips, MocapDelivery.SpinAction, eBowlerKind.OffSpin, false, false, d => true);
        CollectionAssert.AreEqual(new[] { "Spin" }, spinner.ConvertAll(d => d.state));
    }

    /// The project's clips: every kind of bowler, of either arm, has a full-length action to draw
    /// from, exactly the left-armers' clips say so, and every full action has its measured front toe.
    [Test]
    public void EveryKindOfBowlerHasFullActions()
    {
        MocapDelivery.Reload();
        foreach (eBowlerKind kind in System.Enum.GetValues(typeof(eBowlerKind)))
            foreach (bool left in new[] { false, true })
                Assert.GreaterOrEqual(MocapDelivery.Usable(MocapDelivery.Captured, OwnFor(kind), kind, left, false, d => true)
                                          .FindAll(d => d.full).Count, 1, $"{kind} {(left ? "left" : "right")}-arm");
        var leftArmers = new[] { "MocapStarc", "MocapKuldeep", "MocapJadeja", "MocapShakib", "MocapShaheen", "MocapBoult" };
        foreach (string left in leftArmers)
            Assert.IsTrue(System.Array.Exists(MocapDelivery.Captured, d => d.state == left), left + " not loaded");
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
            if (d.full)
            {
                Assert.AreEqual(System.Array.IndexOf(leftArmers, d.state) >= 0, d.leftArmClip, d.state + ": clip_arm");
                Assert.Greater(d.toeForward, 1f, d.state + ": no measured toe (CricketVR > Bowling > Measure Full Action Marks)");
            }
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
                System.Array.Exists(t.conditions, c => c.parameter == "Action" && c.threshold == d.action) &&
                Mathf.Abs(t.offset - side.clip_offset) < 1e-4f), d.state + ": no way in from Idle at clip_offset " + side.clip_offset);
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

    // ---- Each kind of bowler, by arm (2026-12-19) --------------------------------------------------

    /// The own action of a kind of bowler (Bowler.Kind's BaseType): Steyn's, Bumrah's or Lyon's.
    private static int OwnFor(eBowlerKind kind) =>
        kind == eBowlerKind.Fast ? MocapDelivery.PaceAction
        : kind == eBowlerKind.Medium ? MocapDelivery.MediumAction : MocapDelivery.SpinAction;

    private static MocapDelivery.Delivery Clip(string state, string kind, string forArm, bool full = true, string pace = "")
    {
        var d = Quick(null);
        d.state = state; d.kind = kind; d.forArm = forArm; d.full = full; d.pace = pace;
        return d;
    }

    /// Who bowls which captured action (2026-12-19): each clip's sidecar kind and for_arm.
    private static readonly (string state, string kind, string forArm)[] Sidecars =
    {
        ("MocapSteyn", "Fast", "right"), ("MocapStarc", "Fast", "left"),
        ("MocapMalinga", "Medium", ""), ("MocapBumrah", "Medium", ""),
        ("MocapLyon", "OffSpin", "right"), ("MocapJadeja", "OffSpin", "left"),
        ("MocapKuldeep", "LegSpin", ""), ("MocapMuralitharan", "Mystery", ""),
        // 2026-12-20 batch: the same table, each by his own kind and arm. Re-kinded the next day
        // (f76d72e8): Anderson and Boult medium, Narine a mystery spinner beside Muralitharan.
        ("MocapLee", "Fast", "right"), ("MocapAkhtar", "Fast", "right"), ("MocapCummins", "Fast", "right"),
        ("MocapAnderson", "Medium", "right"), ("MocapArcher", "Fast", "right"),
        ("MocapShaheen", "Fast", "left"), ("MocapBoult", "Medium", "left"),
        ("MocapBhuvneshwar", "Medium", "right"),
        ("MocapNarine", "Mystery", "right"), ("MocapAshwin", "OffSpin", "right"), ("MocapHarbhajan", "OffSpin", "right"),
        ("MocapShakib", "OffSpin", "left"),
        ("MocapRashid", "LegSpin", "right"), ("MocapChahal", "LegSpin", "right"),
    };

    /// The clips each kind of bowler draws over the wicket, right arm then left.
    private static readonly (eBowlerKind kind, string[] right, string[] left)[] Table =
    {
        (eBowlerKind.Fast, new[] { "MocapSteyn", "MocapLee", "MocapAkhtar", "MocapCummins", "MocapArcher" },
                           new[] { "MocapStarc", "MocapShaheen" }),
        (eBowlerKind.Medium, new[] { "MocapMalinga", "MocapBumrah", "MocapAnderson", "MocapBhuvneshwar" },
                             new[] { "MocapMalinga", "MocapBumrah", "MocapBoult" }),
        (eBowlerKind.OffSpin, new[] { "MocapLyon", "MocapAshwin", "MocapHarbhajan" },
                              new[] { "MocapJadeja", "MocapShakib" }),
        (eBowlerKind.LegSpin, new[] { "MocapKuldeep", "MocapRashid", "MocapChahal" }, new[] { "MocapKuldeep" }),
        (eBowlerKind.Mystery, new[] { "MocapMuralitharan", "MocapNarine" }, new[] { "MocapMuralitharan" }),
    };

    /// The synthetic clips of the table, an old clip bowled off the game's run with no kind
    /// (HandAnderson's: pace empty) and an old spinner's full action with no kind (pace "spin").
    private static MocapDelivery.Delivery[] TableClips(bool withOldSpin)
    {
        var list = new System.Collections.Generic.List<MocapDelivery.Delivery> { Clip("OldRun", "", "", full: false) };
        foreach (var s in Sidecars)
            list.Add(Clip(s.state, s.kind, s.forArm, pace: s.kind == "Fast" ? "fast" : s.kind == "Medium" ? "medium" : "spin"));
        if (withOldSpin)
            list.Add(Clip("OldSpin", "", "", pace: "spin"));
        return list.ToArray();
    }

    /// Over the wicket each kind of bowler, of each arm, draws exactly his own full actions (the Table:
    /// quicks, off-spinners and the right-arm-only leg-spinners and medium pacer by arm; Kuldeep, Malinga,
    /// Bumrah and Muralitharan either arm).
    [Test]
    public void EachKindAndArmDrawsExactlyItsOwnFullActions()
    {
        MocapDelivery.Delivery[] clips = TableClips(false);
        foreach (var row in Table)
            foreach (bool left in new[] { false, true })
            {
                var usable = MocapDelivery.Usable(clips, OwnFor(row.kind), row.kind, left, false, d => true);
                CollectionAssert.AreEquivalent(left ? row.left : row.right, usable.ConvertAll(d => d.state),
                                               $"{row.kind} {(left ? "left" : "right")}-arm");
                Assert.AreEqual(0, MocapDelivery.OwnChoices(false, usable), "never his own action beside full ones");
            }
    }

    /// A medium-pacer of either arm can draw Malinga or Bumrah, a right-armer Anderson and Bhuvneshwar too,
    /// and a left-armer Boult (his ActionRoll picks), and nothing else.
    [Test]
    public void AMediumPacerOfEitherArmDrawsEveryMediumClipForHisArm()
    {
        MocapDelivery.Delivery[] clips = TableClips(false);
        foreach (bool left in new[] { false, true })
        {
            var usable = MocapDelivery.Usable(clips, MocapDelivery.MediumAction, eBowlerKind.Medium, left, false, d => true);
            var drawn = new System.Collections.Generic.HashSet<string>();
            for (int roll = 0; roll < 20; roll++)
                drawn.Add(usable[MocapDelivery.Pick(MocapDelivery.OwnChoices(false, usable), usable.Count, roll)].state);
            // Malinga and Bumrah either arm; Anderson and Bhuvneshwar a right-armer's, Boult a left-armer's.
            CollectionAssert.AreEquivalent(left ? new[] { "MocapMalinga", "MocapBumrah", "MocapBoult" }
                                                : new[] { "MocapMalinga", "MocapBumrah", "MocapAnderson", "MocapBhuvneshwar" },
                                           drawn, left ? "left" : "right");
        }
    }

    /// A clip with a kind is drawn by that kind only, whatever its pace says; one for an arm only by a
    /// bowler of that arm; a mystery spinner (whose own action is the off-spinner's) only a Mystery clip.
    [Test]
    public void AClipsKindAndArmDecideWhoDrawsIt()
    {
        var steyn = Clip("S", "Fast", "right", pace: "medium");
        Assert.IsTrue(MocapDelivery.Serves(steyn, MocapDelivery.PaceAction, eBowlerKind.Fast, false));
        Assert.IsFalse(MocapDelivery.Serves(steyn, MocapDelivery.PaceAction, eBowlerKind.Fast, true), "wrong arm");
        Assert.IsFalse(MocapDelivery.Serves(steyn, MocapDelivery.MediumAction, eBowlerKind.Medium, false), "pace ignored");
        var murali = Clip("M", "Mystery", "", pace: "spin");
        foreach (bool left in new[] { false, true })
        {
            Assert.IsTrue(MocapDelivery.Serves(murali, MocapDelivery.SpinAction, eBowlerKind.Mystery, left));
            Assert.IsFalse(MocapDelivery.Serves(murali, MocapDelivery.SpinAction, eBowlerKind.OffSpin, left));
            Assert.IsFalse(MocapDelivery.Serves(murali, MocapDelivery.SpinAction, eBowlerKind.LegSpin, left));
        }
        Assert.AreEqual(eBowlerKind.Fast, MocapDelivery.KindFor(MocapDelivery.PaceAction));
        Assert.AreEqual(eBowlerKind.Medium, MocapDelivery.KindFor(MocapDelivery.MediumAction));
        Assert.AreEqual(eBowlerKind.OffSpin, MocapDelivery.KindFor(MocapDelivery.SpinAction));
    }

    /// A clip that names no kind is drawn by its pace, as before 2026-12-19, by any kind and either arm:
    /// an old "spin" full action joins every spinner's draw, and none of the others'.
    [Test]
    public void AClipWithoutAKindFollowsThePaceRule()
    {
        foreach (string pace in new[] { "", "fast", "medium", "spin" })
            foreach (eBowlerKind kind in System.Enum.GetValues(typeof(eBowlerKind)))
                foreach (bool left in new[] { false, true })
                {
                    var d = Clip("Old", "", "", pace: pace);
                    Assert.AreEqual(MocapDelivery.Serves(d, OwnFor(kind)), MocapDelivery.Serves(d, OwnFor(kind), kind, left),
                                    $"pace '{pace}', {kind}, {(left ? "left" : "right")}");
                }
        MocapDelivery.Delivery[] clips = TableClips(true);
        foreach (var row in Table)
        {
            var usable = MocapDelivery.Usable(clips, OwnFor(row.kind), row.kind, false, false, d => true).ConvertAll(d => d.state);
            Assert.AreEqual(OwnFor(row.kind) == MocapDelivery.SpinAction, usable.Contains("OldSpin"), row.kind.ToString());
        }
    }

    /// Round the wicket a full action not measured for it is not bowled: every kind and arm falls back to
    /// the clips bowled off the game's run that serve him (the old run clip serves quicks and
    /// medium-pacers; spinners none).
    [Test]
    public void RoundTheWicketAnUnmeasuredActionFallsBackToTheGamesRun()
    {
        MocapDelivery.Delivery[] clips = TableClips(false);
        foreach (var row in Table)
            foreach (bool left in new[] { false, true })
            {
                var usable = MocapDelivery.Usable(clips, OwnFor(row.kind), row.kind, left, true, d => true);
                bool pacer = OwnFor(row.kind) != MocapDelivery.SpinAction;
                CollectionAssert.AreEqual(pacer ? new[] { "OldRun" } : new string[0], usable.ConvertAll(d => d.state),
                                          $"{row.kind} {(left ? "left" : "right")}-arm");
                // His own action is back in the draw; with no clip at all (a spinner) it is the only choice.
                Assert.AreEqual(1, MocapDelivery.OwnChoices(false, usable), "his own action back in the draw");
                Assert.AreEqual(-1, MocapDelivery.Pick(MocapDelivery.OwnChoices(false, usable), usable.Count, 0), "a roll of 0 is his own action");
            }
    }

    /// The project's captured actions carry the 2026-12-19 table in their sidecars (kind and
    /// for_arm), and over the wicket each kind and arm draws exactly its own of them.
    [Test]
    public void CapturedActionsFollowTheTable()
    {
        MocapDelivery.Reload();
        foreach (var s in Sidecars)
        {
            var d = System.Array.Find(MocapDelivery.Captured, c => c.state == s.state);
            Assert.AreEqual(s.state, d.state, $"no {s.state} sidecar loaded");
            Assert.IsTrue(d.full, $"{s.state}: sidecar's \"full_action\" is not true");
            Assert.AreEqual(s.kind, d.kind, $"{s.state}: sidecar's \"kind\" is '{d.kind}' (empty: missing), want '{s.kind}'");
            Assert.AreEqual(s.forArm, d.forArm, $"{s.state}: sidecar's \"for_arm\" is '{d.forArm}' (empty: missing or either arm), want '{s.forArm}'");
        }
        foreach (var row in Table)
            foreach (bool left in new[] { false, true })
                CollectionAssert.AreEquivalent(left ? row.left : row.right,
                    MocapDelivery.Usable(MocapDelivery.Captured, OwnFor(row.kind), row.kind, left, false, d => true)
                        .FindAll(d => d.full).ConvertAll(d => d.state),
                    $"{row.kind} {(left ? "left" : "right")}-arm: check each clip's \"kind\" and \"for_arm\"");
    }

    /// Round the wicket (2026-12-25) he draws from the full actions measured for it, and only those.
    [Test]
    public void RoundTheWicketDrawsTheActionsMeasuredForIt()
    {
        var round = Clip("Round", "Fast", "right");
        round.full = true; round.roundOut = 0.5f; round.releaseAt = 0.6f;
        var over = Clip("Over", "Fast", "right");
        over.full = true;
        var clips = new[] { over, round };
        CollectionAssert.AreEqual(new[] { "Round" },
            MocapDelivery.Usable(clips, MocapDelivery.PaceAction, eBowlerKind.Fast, false, true, d => true).ConvertAll(d => d.state));
        Assert.AreEqual(2, MocapDelivery.Usable(clips, MocapDelivery.PaceAction, eBowlerKind.Fast, false, false, d => true).Count);
    }

    /// The turn he sets off with is held, then all gone at the release and after it.
    [Test]
    public void TheRoundTheWicketTurnIsGoneByTheRelease()
    {
        Assert.AreEqual(-20f, MocapDelivery.Bend(-20f, 0f, 0.6f), 1e-4f);
        Assert.AreEqual(-20f, MocapDelivery.Bend(-20f, 0.6f * MocapDelivery.BendFrom, 0.6f), 1e-4f);
        Assert.AreEqual(0f, MocapDelivery.Bend(-20f, 0.6f, 0.6f), 1e-4f);
        Assert.AreEqual(0f, MocapDelivery.Bend(-20f, 1f, 0.6f), 1e-4f);
        Assert.AreEqual(0f, MocapDelivery.Bend(-20f, 0.2f, 0f), 1e-4f);
    }

    /// Round the wicket his mark is on the other side, and his toe lands at round_out there, either arm.
    [Test]
    public void TheRoundMarkPutsHisToeOnTheOtherSide()
    {
        var d = new MocapDelivery.Delivery { full = true, startYaw = 12f, roundTurn = -15f, roundToeForward = 12f, roundToeRight = -1f, roundOut = 0.5f, releaseAt = 0.6f };
        var mark = new AFInfo(new Vector3(-20f, 0f, 2f), new Vector3(0f, 90f, 0f), 2, 4.5f, 1, 3);
        foreach (bool left in new[] { false, true })
        {
            AFInfo m = MocapDelivery.FullRoundMark(mark, left, d);
            Quaternion captured = Quaternion.Euler(m.startRot) * Quaternion.Euler(0f, left ? d.roundTurn : -d.roundTurn, 0f);
            Vector3 toe = m.startPos + captured * new Vector3(left ? -d.roundToeRight : d.roundToeRight, 0f, d.roundToeForward);
            Assert.AreEqual(MocapDelivery.ToeAtReleaseX, toe.x, 1e-3f);
            Assert.AreEqual(left ? 0.5f : -0.5f, toe.z, 1e-3f);
        }
    }

    /// As the game plays them, the measured actions keep clear of the umpire and the stumps round the
    /// wicket, and every kind of bowler has at least one but a left-arm leg-spinner (Kuldeep only).
    [Test]
    public void RoundTheWicketTheRunUpKeepsClearOfTheUmpire()
    {
        MocapDelivery.Reload();
        int round = 0;
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
        {
            if (!d.Round)
                continue;
            round++;
            FullActionMarks.Result r = FullActionMarks.Measure(d.state, MocapBowlerImport.ReadSidecar(MocapBowlerImport.Folder + d.state + ".fbx"), false);
            Assert.IsTrue(FullActionMarks.Bent(r, d.startYaw, d.releaseAt, d.roundTurn, out Vector3 toe, out float outBy, out float nearest, out bool clear), d.state);
            Assert.IsTrue(clear, $"{d.state}: hips {nearest:F2} m from the line");
            Assert.AreEqual(d.roundOut, outBy, 0.02f, d.state);
            Assert.AreEqual(d.roundToeForward, toe.z, 0.02f, d.state);
            Assert.AreEqual(d.roundToeRight, toe.x, 0.02f, d.state);
        }
        Assert.GreaterOrEqual(round, 18);
        foreach (eBowlerKind kind in System.Enum.GetValues(typeof(eBowlerKind)))
            foreach (bool left in new[] { false, true })
                if (kind != eBowlerKind.LegSpin || !left)
                {
                    int over = MocapDelivery.Usable(MocapDelivery.Captured, OwnFor(kind), kind, left, false, d => true).FindAll(d => d.full).Count;
                    int about = MocapDelivery.Usable(MocapDelivery.Captured, OwnFor(kind), kind, left, true, d => true).FindAll(d => d.full).Count;
                    Assert.IsTrue(over == 0 || about > 0, $"{kind} {(left ? "left" : "right")}: none round the wicket");
                }
    }
}
