using CricketVR.LocalMatch;
using NUnit.Framework;
using UnityEngine;

public class LocalMatchTests
{
    [Test]
    public void SpecialBallTracker_CapsVariationsAtThreePerOver_StockRemainsUnlimited()
    {
        var tracker = new SpecialBallTracker();
        Assert.AreEqual(3, tracker.Remaining);

        Assert.IsTrue(tracker.TryConsume(eBowlerKind.Fast, eDelivery.OffCutter));
        Assert.IsTrue(tracker.TryConsume(eBowlerKind.Fast, eDelivery.SlowerBall));
        Assert.IsTrue(tracker.TryConsume(eBowlerKind.Fast, eDelivery.InSwinger));
        Assert.AreEqual(0, tracker.Remaining);

        // Fourth special ball in the same over is blocked.
        Assert.IsFalse(tracker.CanBowl(eBowlerKind.Fast, eDelivery.LegCutter));
        Assert.IsFalse(tracker.TryConsume(eBowlerKind.Fast, eDelivery.LegCutter));

        // Stock ball is still unlimited.
        Assert.IsTrue(tracker.CanBowl(eBowlerKind.Fast, eDelivery.Stock));
        Assert.IsTrue(tracker.TryConsume(eBowlerKind.Fast, eDelivery.Stock));

        // New over resets all 3 charges.
        tracker.ResetOver();
        Assert.AreEqual(3, tracker.Remaining);
        Assert.IsTrue(tracker.TryConsume(eBowlerKind.LegSpin, eDelivery.Googly));
        Assert.AreEqual(2, tracker.Remaining);
    }

    [Test]
    public void SpecialBallTracker_EveryBowlerKindHasUnlimitedBaseAndSpecialVariations()
    {
        foreach (eBowlerKind kind in new[] { eBowlerKind.Fast, eBowlerKind.Medium, eBowlerKind.OffSpin, eBowlerKind.LegSpin, eBowlerKind.Mystery })
        {
            eDelivery baseBall = SpecialBallTracker.BaseDelivery(kind);
            eDelivery[] all = SpecialBallTracker.AvailableDeliveries(kind);
            Assert.IsFalse(SpecialBallTracker.IsSpecial(kind, baseBall), $"{kind} base delivery must not spend a special charge");
            Assert.GreaterOrEqual(all.Length, 4, $"{kind} should expose multiple deliveries");
            Assert.AreEqual(baseBall, all[0], $"{kind} base delivery should appear first");
            Assert.IsTrue(SpecialBallTracker.IsSpecial(kind, all[1]), $"{kind} variation should count as special");
        }
    }

    [Test]
    public void TimingMeter_GradesGreenYellowRedAndNoBallRules()
    {
        var green = TimingMeter.Evaluate(0.02f, eTimingDifficulty.Medium, 0.9f, 0.1f, 0.0f);
        Assert.AreEqual(eTimingGrade.Green, green.grade);
        Assert.AreEqual(0f, green.scatterPitch);
        Assert.AreEqual(0f, green.scatterLine);
        Assert.IsFalse(green.isNoBall);

        var yellow = TimingMeter.Evaluate(0.35f, eTimingDifficulty.Medium, 1f, 0f, 0.0f);
        Assert.AreEqual(eTimingGrade.Yellow, yellow.grade);
        Assert.Greater(Mathf.Abs(yellow.scatterPitch), 0.15f);
        Assert.IsFalse(yellow.isNoBall);

        var redNoBall = TimingMeter.Evaluate(0.95f, eTimingDifficulty.Hard, 1f, 1f, 0.1f);
        Assert.AreEqual(eTimingGrade.Red, redNoBall.grade);
        Assert.Greater(Mathf.Abs(redNoBall.scatterPitch), 0.65f);
        Assert.IsTrue(redNoBall.isNoBall);

        var redLegal = TimingMeter.Evaluate(-0.95f, eTimingDifficulty.Easy, 0f, 0f, 0.95f);
        Assert.AreEqual(eTimingGrade.Red, redLegal.grade);
        Assert.IsFalse(redLegal.isNoBall);

        TimingMeter.ZoneBounds(eTimingDifficulty.Easy, out float easyG, out _, out float easySpd, out _);
        TimingMeter.ZoneBounds(eTimingDifficulty.Hard, out float hardG, out _, out float hardSpd, out _);
        Assert.Greater(easyG, hardG);
        Assert.Greater(hardSpd, easySpd);
    }

    [Test]
    public void LocalBowlerRules_EnforcesNoConsecutiveOversAndQuota()
    {
        Assert.AreEqual(1, LocalBowlerRules.Quota(2, false));
        Assert.AreEqual(1, LocalBowlerRules.Quota(5, false));
        Assert.AreEqual(2, LocalBowlerRules.Quota(10, false));
        Assert.AreEqual(4, LocalBowlerRules.Quota(20, false));
        Assert.AreEqual(1, LocalBowlerRules.Quota(20, true));

        int[] used = { 1, 1, 0, 0, 0, 0, 0, 0 };
        Assert.IsFalse(LocalBowlerRules.CanSelect(0, lastOverBowler: 0, used, 8, 5, false), "Cannot bowl consecutive overs");
        Assert.IsFalse(LocalBowlerRules.CanSelect(1, lastOverBowler: 0, used, 8, 5, false), "At 1-over quota in 5-over match");
        Assert.IsTrue(LocalBowlerRules.CanSelect(2, lastOverBowler: 0, used, 8, 5, false), "Fresh bowler is eligible");
    }

    [Test]
    public void LocalFieldRules_AllPresetsAreLegalForPowerplayAndBothHands()
    {
        foreach (eBattingStyle hand in new[] { eBattingStyle.RightHanded, eBattingStyle.LeftHanded })
        {
            foreach (int over in new[] { 0, 8 }) // Powerplay (max 2 outside) vs middle overs (max 5 outside)
            {
                FieldSets.Ground g = LocalFieldRules.MakeGround(over, 20, hand, eSwingType.Pace);
                foreach (LocalFieldRules.Preset preset in System.Enum.GetValues(typeof(LocalFieldRules.Preset)))
                {
                    Vector3[] pts = LocalFieldRules.BuildPreset(preset, g);
                    Assert.AreEqual(LocalFieldRules.FielderCount, pts.Length);
                    LocalFieldRules.Validation v = LocalFieldRules.Validate(pts, g);
                    Assert.IsTrue(v.isValid, $"{preset} over={over} hand={hand} failed: {v.reason}");
                }
            }
        }
    }

    [Test]
    public void LocalFieldRules_TellTheBowlerTheLimit_AndWhenItChanges()
    {
        Assert.AreEqual("POWERPLAY 2/6 · max 2 outside ring", LocalFieldRules.LimitText(1, 20));
        Assert.AreEqual("Max 5 outside ring", LocalFieldRules.LimitText(6, 20));
        Assert.AreEqual("Max 5 outside ring", LocalFieldRules.LimitText(0, 1), "one over has no powerplay");
        Assert.AreEqual("", LocalFieldRules.LimitChange(5, 20));
        StringAssert.StartsWith("Powerplay over: 5", LocalFieldRules.LimitChange(6, 20));
        StringAssert.StartsWith("Powerplay over: 4", LocalFieldRules.LimitChange(10, 50));
        StringAssert.StartsWith("New limit: 5", LocalFieldRules.LimitChange(40, 50));
        Assert.AreEqual("", LocalFieldRules.LimitChange(20, 20), "the innings is over");
    }

    [Test]
    public void LocalFieldRules_ShowWhoBreaksTheLimit()
    {
        FieldSets.Ground open = LocalFieldRules.MakeGround(6, 20, eBattingStyle.RightHanded, eSwingType.Pace);
        FieldSets.Ground pp = LocalFieldRules.MakeGround(0, 20, eBattingStyle.RightHanded, eSwingType.Pace);
        Vector3[] spread = LocalFieldRules.BuildPreset(LocalFieldRules.Preset.Death, open);
        LocalFieldRules.Validation v = LocalFieldRules.Validate(spread, pp);
        Assert.IsFalse(v.isValid);
        foreach (Vector3 p in spread)
            Assert.AreEqual(!FieldSets.InsideRing(p, pp), LocalFieldRules.Offends(p, pp, v));
        v = LocalFieldRules.Validate(spread, open);
        foreach (Vector3 p in spread)
            Assert.IsFalse(LocalFieldRules.Offends(p, open, v), "a legal field offends nobody");
    }

    [Test]
    public void LocalFieldRules_FlagsPowerplayViolationAndClampsRadar()
    {
        FieldSets.Ground pp = LocalFieldRules.MakeGround(0, 20, eBattingStyle.RightHanded, eSwingType.Pace);
        Vector3[] pts = LocalFieldRules.BuildPreset(LocalFieldRules.Preset.Standard, pp);
        // Push 3 fielders far outside the 30-yard circle.
        pts[2] = new Vector3(-35f, 0f, 35f);
        pts[3] = new Vector3(-40f, 0f, -25f);
        pts[4] = new Vector3(30f, 0f, 35f);

        LocalFieldRules.Validation v = LocalFieldRules.Validate(pts, pp);
        Assert.IsFalse(v.isValid);
        Assert.Greater(v.outside, pp.MaxOutsideNow);

        Vector3 world = new Vector3(-18f, 0f, 24f);
        Vector2 radar = LocalFieldRules.WorldToRadar(world, 56f);
        Vector3 back = LocalFieldRules.RadarToWorld(radar, 56f);
        Assert.Less(Vector3.Distance(world, back), 0.01f);
    }

    [Test]
    public void LocalTelemetryFrame_BinaryRoundTripIsExactAndCompact()
    {
        var src = new LocalTelemetryFrame
        {
            gameState = (byte)eGameState.InGame_BallHitLoop,
            time = 1.42f,
            ballPos = new Vector3(11.2f, 1.4f, -3.5f),
            ballVel = new Vector3(-22f, 8.5f, 12f),
            batPos = new Vector3(9.4f, 0.9f, 0.1f),
            batRot = Quaternion.Euler(15f, 45f, -20f),
            headPos = new Vector3(9.3f, 1.65f, 0.05f),
            headRot = Quaternion.Euler(5f, -88f, 0f),
            contactPoint = new Vector3(9.8f, 0.85f, 0.2f),
            contactTime = 0.68f,
            actorCount = 11,
            stumpCount = 0,
        };
        src.Released = true;
        src.HasContact = true;
        src.BallVisible = true;
        src.LeftArm = true;
        for (int i = 0; i < 11; i++)
        {
            src.actors[i] = new LocalTelemetryActor
            {
                position = new Vector3(-10f + i * 2f, 0f, i - 5f),
                rotation = Quaternion.Euler(0f, i * 30f, 0f),
                hipsLocalPos = new Vector3(0f, 0.95f, 0f),
                role = (byte)(i == 0 ? 0 : i == 1 ? 1 : 2),
                hasBones = 1,
            };
            int baseIdx = i * LocalTelemetryBones.Count;
            for (int b = 0; b < LocalTelemetryBones.Count; b++)
                src.boneLocalRots[baseIdx + b] = Quaternion.Euler(b * 5f, i * 3f, -b * 2f);
        }

        byte[] bytes = src.Encode();
        Assert.Less(bytes.Length, 2400, "Full 11-player bone-pose telemetry frame should stay compact (<2.4 KB)");

        var dst = new LocalTelemetryFrame();
        Assert.IsTrue(LocalTelemetryFrame.TryDecode(bytes, bytes.Length, dst));
        Assert.IsTrue(dst.Released);
        Assert.IsTrue(dst.HasContact);
        Assert.IsTrue(dst.BallVisible);
        Assert.IsTrue(dst.LeftArm);
        Assert.AreEqual(src.gameState, dst.gameState);
        Assert.AreEqual(11, dst.actorCount);
        Assert.Less(Vector3.Distance(src.ballPos, dst.ballPos), 0.001f);
        Assert.Less(Vector3.Distance(src.actors[5].position, dst.actors[5].position), 0.001f);
        Assert.Less(Quaternion.Angle(src.boneLocalRots[7], dst.boneLocalRots[7]), 0.1f);
    }

    [Test]
    public void LocalMatchStateMachine_TwoInningsSwapSuperOverAndRematch()
    {
        var cfg = new LocalMatchConfig
        {
            player1 = "Tarun",
            player2 = "Alex",
            player1BatsFirst = true,
            overs = 2,
            wickets = 3,
        };
        var sm = new LocalMatchStateMachine(cfg);
        sm.BeginInnings();
        Assert.AreEqual("Tarun", sm.State.battingPlayer);
        Assert.AreEqual("Alex", sm.State.bowlingPlayer);

        // Mid-innings: not ended
        Assert.IsFalse(sm.UpdateScoreAndCheckEnd(14, 1, 1, 2, 2, 0));

        // All out at custom 3 wickets -> Innings Break & swap!
        Assert.IsTrue(sm.UpdateScoreAndCheckEnd(22, 3, 1, 5, 3, 0));
        Assert.AreEqual((int)eLocalPhase.InningsBreak, sm.State.phase);
        Assert.AreEqual(2, sm.State.inningsNumber);
        Assert.AreEqual(23, sm.State.target);
        Assert.AreEqual("Alex", sm.State.battingPlayer);
        Assert.AreEqual("Tarun", sm.State.bowlingPlayer);

        // Innings 2 ends tied at 22 -> Super Over prompt!
        sm.BeginInnings();
        Assert.IsTrue(sm.UpdateScoreAndCheckEnd(22, 2, 2, 0, 2, 1));
        Assert.AreEqual((int)eLocalPhase.SuperOverBreak, sm.State.phase);
        Assert.IsTrue(sm.State.isTie);

        // Start Super Over (1 over, 2 wickets, chasing side Alex bats first)
        sm.StartSuperOver();
        Assert.AreEqual(3, sm.State.inningsNumber);
        Assert.AreEqual(1, sm.State.totalOvers);
        Assert.AreEqual(2, sm.State.maxWickets);
        Assert.AreEqual("Alex", sm.State.battingPlayer);

        // Alex makes 11/1 in Super Over -> Swap for Tarun to chase 12
        Assert.IsTrue(sm.UpdateScoreAndCheckEnd(11, 1, 1, 0, 1, 1));
        Assert.AreEqual((int)eLocalPhase.InningsBreak, sm.State.phase);
        Assert.AreEqual(12, sm.State.target);
        Assert.AreEqual("Tarun", sm.State.battingPlayer);

        // Tarun hits 12/0 in 4 balls -> Tarun wins Super Over!
        sm.BeginInnings();
        Assert.IsTrue(sm.UpdateScoreAndCheckEnd(12, 0, 0, 4, 0, 2));
        Assert.AreEqual((int)eLocalPhase.MatchOver, sm.State.phase);
        Assert.AreEqual("Tarun", sm.State.winnerName);
        Assert.IsFalse(sm.State.isTie);

        // Rematch with swapped order -> Alex bats first!
        sm.ResetMatch(swapOrder: true);
        Assert.AreEqual("Alex", sm.State.battingPlayer);
        Assert.AreEqual("Tarun", sm.State.bowlingPlayer);
    }

    [Test]
    public void LocalMatchSession_ClearResetsSessionAiBowlingAndOverrides()
    {
        var cfg = new LocalMatchConfig { player1 = "A", player2 = "B", overs = 5, wickets = 5 };
        LocalMatchSession.StartVRSession("1234", cfg);
        LocalMatchSession.AiBowling = true;
        LocalMatchSession.BatterReadyForBall = true;
        LocalMatchSession.BowlerLockedBall = true;
        FieldCaptain.Suspended = true;
        BowlingAttack.LocalDeliveryOverride = (h, p) => null;

        Assert.IsTrue(LocalMatchSession.Active);
        Assert.IsTrue(LocalMatchSession.InterceptStartBall);

        LocalMatchSession.Clear();

        Assert.IsFalse(LocalMatchSession.Active);
        Assert.IsFalse(LocalMatchSession.InterceptStartBall);
        Assert.IsFalse(LocalMatchSession.AiBowling);
        Assert.IsFalse(LocalMatchSession.BatterReadyForBall);
        Assert.IsFalse(LocalMatchSession.BowlerLockedBall);
        Assert.IsFalse(FieldCaptain.Suspended);
        Assert.IsNull(BowlingAttack.LocalDeliveryOverride);
    }
}
