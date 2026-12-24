using System.Linq;
using CricketVR.LocalMatch;
using NUnit.Framework;
using UnityEngine;

/// <summary>More for the bowler (G1, G3, G5, G6): ball reports, his own fields, tiredness and form, changing jobs.</summary>
public class BowlerSideTests
{
    // ---- Ball reports ----------------------------------------------------------------------------

    private static BallRecord Ball(float line, float height, eBallAction action = eBallAction.Missed) => new BallRecord
    {
        lineAtStumps = line, heightAtStumps = height, wouldHitStumps = BallLedgerMath.WouldHitStumps(line, height),
        action = action, closestApproach = 0.06f, speedKph = 138f, contact = action == eBallAction.Played ? 0 : -1,
    };

    private const float GoodLength = 3.8f;

    [Test]
    public void SaysWhereItWasGoing()
    {
        StringAssert.Contains("hit the stumps", BallReports.Stumps(Ball(0f, 0.4f)));
        Assert.AreEqual("Missing off stump by 20 cm", BallReports.Stumps(Ball(0.3143f, 0.4f)));
        Assert.AreEqual("Missing leg stump by 20 cm", BallReports.Stumps(Ball(-0.3143f, 0.4f)));
        Assert.AreEqual("Going over the stumps by 30 cm", BallReports.Stumps(Ball(0f, 1.01f)));
    }

    [Test]
    public void BeatingTheBatOnAGoodLengthIsAGoodBall()
    {
        LocalBallReport r = BallReports.Make(Ball(0.25f, 0.5f), null, GoodLength, 0.2f);
        Assert.AreEqual((int)eBallRating.Good, r.rating);
        StringAssert.Contains("Beat the bat by 6 cm", r.batter);
        StringAssert.Contains("straighter", r.tip);
    }

    [Test]
    public void AFullTossHitForSixIsALooseOne()
    {
        BallRecord b = Ball(0f, 0.6f, eBallAction.Played);
        b.runs = 6; b.realQuality = 0.9f; b.realContact = eRealContact.Clean; b.carry = 70f; b.launchDeg = 30f;
        LocalBallReport r = BallReports.Make(b, null, float.NaN, float.NaN);
        Assert.AreEqual((int)eBallRating.Loose, r.rating);
        Assert.IsTrue(r.fullToss);
        StringAssert.Contains("Full toss", r.where);
        StringAssert.Contains("in the air for 70 m", r.batter);
        Assert.IsFalse(float.IsNaN(r.pitchX) || float.IsNaN(r.pitchLine), "JSON has no NaN");
    }

    [Test]
    public void BadTimingIsBlamedBeforeAnythingElse()
    {
        var aim = new LocalDeliveryCommand { pitchX = GoodLength, lineZ = 0.2f, scatterPitch = 1f, timingGrade = (int)eTimingGrade.Red };
        StringAssert.Contains("off your mark", BallReports.Make(Ball(0.2f, 0.5f), aim, 4.8f, 0.2f).tip);
    }

    [Test]
    public void AWicketIsAWicketButARunOutIsNotTheBowlers()
    {
        BallRecord b = Ball(0.6f, 0.5f, eBallAction.Played);
        b.end = eBallEnd.Out; b.howOut = eHowOut.Caught;
        Assert.AreEqual((int)eBallRating.Good, BallReports.Make(b, null, 0f, 0.6f).rating);
        b.howOut = eHowOut.RunOut; b.realQuality = 0.9f;
        Assert.AreNotEqual((int)eBallRating.Good, BallReports.Make(b, null, float.NaN, 0.6f).rating);
    }

    [Test]
    public void TheStumpsAreSeenFromTheBowlersEnd()
    {
        var size = new Vector2(160f, 160f);
        Assert.Less(WebBallReport.Place(0.3f, 0.5f, false, size).x, 0f, "a right-hander's off side is on the bowler's left");
        Assert.Greater(WebBallReport.Place(0.3f, 0.5f, true, size).x, 0f);
        Assert.LessOrEqual(WebBallReport.Place(5f, 9f, true, size).x, 80f, "kept on the picture");
    }

    // ---- His own fields --------------------------------------------------------------------------

    private static FieldSets.Ground Ground(int over = 8, bool left = false) =>
        LocalFieldRules.MakeGround(over, 20, left ? eBattingStyle.LeftHanded : eBattingStyle.RightHanded, eSwingType.Pace);

    private string kept;

    [SetUp] public void KeepHisFields() { kept = PlayerPrefs.GetString(SavedFields.PrefKey, ""); PlayerPrefs.DeleteKey(SavedFields.PrefKey); SavedFields.Forget(); }
    [TearDown] public void PutThemBack() { if (kept.Length > 0) PlayerPrefs.SetString(SavedFields.PrefKey, kept); else PlayerPrefs.DeleteKey(SavedFields.PrefKey); SavedFields.Forget(); }

    [Test]
    public void AFieldComesBackAsItWasSaved()
    {
        FieldSets.Ground g = Ground();
        Vector3[] field = LocalFieldRules.BuildPreset(LocalFieldRules.Preset.Defend, g);
        Assert.IsFalse(SavedFields.Has(2));
        Assert.IsNull(SavedFields.Load(2, g, out _));
        SavedFields.Save(2, field, g);
        SavedFields.Forget();   // from the device
        Vector3[] back = SavedFields.Load(2, g, out int moved);
        Assert.AreEqual(0, moved);
        for (int i = 0; i < field.Length; i++)
            Assert.Less(Vector3.Distance(field[i], back[i]), 0.01f);
        StringAssert.Contains("5 out", SavedFields.Name(2));
        Assert.AreEqual("Empty", SavedFields.Name(0));
    }

    [Test]
    public void ItTurnsRoundForALeftHander()
    {
        SavedFields.Save(0, LocalFieldRules.BuildPreset(LocalFieldRules.Preset.Attack, Ground()), Ground());
        Vector3[] right = SavedFields.Load(0, Ground(), out _), left = SavedFields.Load(0, Ground(left: true), out _);
        for (int i = 0; i < right.Length; i++)
        {
            Assert.AreEqual(right[i].x, left[i].x, 0.01f);
            Assert.AreEqual(right[i].z, -left[i].z, 0.01f);
        }
    }

    [Test]
    public void InThePowerplayTheExtraMenComeIn([Values(false, true)] bool left)
    {
        foreach (LocalFieldRules.Preset p in System.Enum.GetValues(typeof(LocalFieldRules.Preset)))
        {
            SavedFields.Save(1, LocalFieldRules.BuildPreset(p, Ground()), Ground());
            Vector3[] now = SavedFields.Load(1, Ground(0, left), out int moved);
            Assert.IsTrue(LocalFieldRules.Validate(now, Ground(0, left)).isValid, p + ": " + LocalFieldRules.Validate(now, Ground(0, left)).reason);
            if (p == LocalFieldRules.Preset.Defend) Assert.AreEqual(3, moved, "five out, two allowed");
        }
    }

    [Test]
    public void AnIllegalFieldIsMadeLegal()
    {
        FieldSets.Ground g = Ground();
        var all = Enumerable.Range(0, 9).Select(i => FieldSets.Place(new FieldSets.Position("", FieldSets.Kind.Deep, -170f + i * 18f), g)).ToArray();
        Assert.Greater(SavedFields.Fit(all, g), 0);
        Assert.IsTrue(LocalFieldRules.Validate(all, g).isValid, LocalFieldRules.Validate(all, g).reason);
    }

    // ---- Tiredness and form ----------------------------------------------------------------------

    [Test]
    public void AQuickTiresOverASpellAndASpinnerHardlyDoes()
    {
        float[] e = BowlerSpell.Fresh();
        for (int i = 0; i < 24; i++) BowlerSpell.Bowled(e, 0, eBowlerKind.Fast, 1f);
        float[] s = BowlerSpell.Fresh();
        for (int i = 0; i < 24; i++) BowlerSpell.Bowled(s, 0, eBowlerKind.LegSpin, 0.5f);
        Assert.Less(e[0], 0.1f);
        Assert.Greater(s[0], 0.6f);
        Assert.Less(BowlerSpell.Pace(e, 0), 0.93f);
        Assert.AreEqual(1f, BowlerSpell.Pace(s, 0));
        Assert.Less(BowlerSpell.Green(e, null, 0), 0.75f);
        for (int i = 0; i < 24; i++) BowlerSpell.Bowled(e, 1, eBowlerKind.Fast, 1f);
        Assert.Greater(e[0], 0.45f, "a rest does him good");
    }

    [Test]
    public void OneFlatOutOverIsNoTrouble()
    {
        float[] e = BowlerSpell.Fresh();
        for (int i = 0; i < 6; i++) BowlerSpell.Bowled(e, 0, eBowlerKind.Fast, 1f);
        Assert.AreEqual(1f, BowlerSpell.Pace(e, 0));
        Assert.AreEqual(1f, BowlerSpell.Green(e, new float[8], 0), 0.001f);
    }

    [Test]
    public void WicketsLiftHimAndSixesDoNot()
    {
        var f = new float[BowlerSpell.Men];
        BowlerSpell.Went(f, 3, true, false, 0);
        Assert.Greater(BowlerSpell.Green(null, f, 3), 1f);
        StringAssert.Contains("on a roll", BowlerSpell.Words(null, f, 3));
        for (int i = 0; i < 4; i++) BowlerSpell.Went(f, 3, false, false, 6);
        Assert.Less(BowlerSpell.Green(null, f, 3), 1f);
        StringAssert.Contains("rattled", BowlerSpell.Words(null, f, 3));
        Assert.DoesNotThrow(() => BowlerSpell.Went(f, 9, true, false, 0));
    }

    [Test]
    public void ANarrowerGreenCatchesFewerBalls()
    {
        TimingMeter.ZoneBounds(eTimingDifficulty.Medium, out float green, out float yellow, out _, out _);
        float at = green * 0.9f;
        Assert.AreEqual(eTimingGrade.Green, TimingMeter.Evaluate(at, eTimingDifficulty.Medium, 0.5f, 0.5f, 0.5f).grade);
        Assert.AreEqual(eTimingGrade.Yellow, TimingMeter.Evaluate(at, eTimingDifficulty.Medium, 0.5f, 0.5f, 0.5f, 0.62f).grade);
        Assert.Less(TimingMeter.Green(green, yellow, 50f), yellow);
    }

    [Test]
    public void EveryInningsStartsFresh()
    {
        var m = new LocalMatchStateMachine(new LocalMatchConfig());
        m.State.energy[2] = 0.1f; m.State.form[2] = -1f;
        m.BeginInnings();
        Assert.AreEqual(1f, m.State.energy[2]);
        Assert.AreEqual(0f, m.State.form[2]);
        // A state from an older headset has neither.
        var old = JsonUtility.FromJson<LocalMatchState>("{\"runs\":12}");
        Assert.AreEqual(BowlerSpell.Men, old.energy.Length);
        Assert.AreEqual(1f, old.energy[7]);
    }

    // ---- Two headsets ----------------------------------------------------------------------------

    [Test]
    public void TheBattersHeadsetTakesTheMatchWithItWhenItGoesOverToBowling()
    {
        try
        {
            LocalMatchSession.StartVRSession("4321", new LocalMatchConfig { player1 = "Asha", player2 = "Ben", headset = true, build = LocalVersion.Current });
            Assert.AreEqual("Asha", LocalMatchSession.PlayerHere);
            Assert.IsTrue(LocalMatchSession.BowlerCanAppeal);
            LocalMatchSession.Machine.BeginInnings();
            LocalMatchSession.Machine.UpdateScoreAndCheckEnd(41, 5, 4, 2, 3, 1);
            Assert.AreEqual("Ben", LocalMatchSession.Machine.State.battingPlayer, "not the one in this headset: they change jobs");
            LocalMatchSession.Machine.BeginInnings();
            LocalMatchSession.BecomeBowler("claim");
            Assert.IsTrue(LocalMatchSession.IsWebClient);
            Assert.AreEqual("claim", LocalMatchSession.BowlerToken);
            Assert.AreEqual("4321", LocalMatchSession.RoomCode);
            Assert.AreEqual("Asha", LocalMatchSession.PlayerHere);
            Assert.AreEqual(42, LocalMatchSession.Machine.State.target);
        }
        finally { LocalMatchSession.Clear(); }
        Assert.IsNull(LocalMatchSession.BowlerToken);
    }
}
