using NUnit.Framework;
using UnityEngine;

/// <summary>
/// LBW, leg contact, stumping and leg byes: the rules on their own, without a scene.
/// Run: Window > General > Test Runner > EditMode > DismissalTests.
/// </summary>
public class DismissalTests
{
    private const float None = float.NaN;

    [TestCase(0f, 0f, 0f, 0.4f, true, LbwRules.Verdict.Out, TestName = "Plumb")]
    [TestCase(None, 0f, 0f, 0.2f, true, LbwRules.Verdict.Out, TestName = "FullToss")]
    [TestCase(-0.2f, 0f, 0f, 0.4f, true, LbwRules.Verdict.PitchedOutsideLeg, TestName = "PitchedOutsideLegIsNeverOut")]
    [TestCase(0.4f, 0f, 0f, 0.4f, true, LbwRules.Verdict.Out, TestName = "PitchedOutsideOffIsFine")]
    [TestCase(0.4f, 0.2f, 0f, 0.4f, true, LbwRules.Verdict.OutsideOffPlayingAShot, TestName = "HitOutsideOffPlayingAShot")]
    [TestCase(0.4f, 0.2f, 0f, 0.4f, false, LbwRules.Verdict.Out, TestName = "HitOutsideOffPaddingUp")]
    [TestCase(0f, -0.2f, -0.05f, 0.4f, true, LbwRules.Verdict.OutsideLeg, TestName = "HitOutsideLeg")]
    [TestCase(0f, -0.1f, -0.2f, 0.4f, true, LbwRules.Verdict.MissingStumps, TestName = "SlidingDownLeg")]
    [TestCase(0f, 0f, 0f, 0.8f, true, LbwRules.Verdict.GoingOver, TestName = "TooHigh")]
    [TestCase(0f, 0f, 0.14f, 0.4f, true, LbwRules.Verdict.MissingStumps, TestName = "OnlyClippingIsBattersDoubt")]
    public void Lbw(float pitch, float impact, float line, float height, bool shot, LbwRules.Verdict want) =>
        Assert.AreEqual(want, LbwRules.Judge(pitch, impact, line, height, shot));

    private static readonly Vector3 Head = new Vector3(9.35f, 1.65f, 0f);

    private static bool Legs(float z, float y, bool left, out Vector3 at, out Vector3 normal) =>
        LegGuard.Hit(new Vector3(8.7f, y, z), new Vector3(9.8f, y, z), Head, 0f, left, 0.036f, out at, out normal);

    [Test]
    public void ABallAtTheLegsStopsOnTheFrontPad()
    {
        Assert.IsTrue(Legs(-0.12f, 0.4f, false, out Vector3 at, out Vector3 n));
        Assert.Less(at.x, Head.x - LegGuard.HalfStance, "in front of the front leg");
        Assert.Less(n.x, -0.99f, "straight back at the bowler");
        Vector3 off = LegGuard.Off(new Vector3(30f, -1f, 0f), n);
        Assert.Less(off.x, 0f);
        Assert.Less(off.magnitude, 6f, "it drops dead, not bounces back up the pitch");
    }

    [Test]
    public void ABallPastOrOverTheLegsGoesThrough()
    {
        Assert.IsFalse(Legs(0.1f, 0.4f, false, out _, out _), "off stump line, past the pads");
        Assert.IsFalse(Legs(-0.4f, 0.4f, false, out _, out _), "down leg");
        Assert.IsFalse(Legs(-0.12f, 1.0f, false, out _, out _), "above the thigh");
    }

    [Test]
    public void ALeftHandersLegsAreTheOtherSide()
    {
        Assert.IsTrue(Legs(0.12f, 0.4f, true, out _, out _));
        Assert.IsFalse(Legs(-0.12f, 0.4f, true, out _, out _));
    }

    [Test]
    public void AGlanceKeepsMostOfItsPace()
    {
        Assert.IsTrue(Legs(-0.24f, 0.4f, false, out _, out Vector3 n));
        Vector3 off = LegGuard.Off(new Vector3(30f, 0f, 0f), n);
        Assert.Greater(off.x, 5f, "on past him");
        Assert.Less(off.z, 0f, "away to leg");
    }

    [Test]
    public void InHisGroundByFootOrGroundedBat()
    {
        Vector3 batUp = new Vector3(9.5f, 0.5f, 0f), down = new Vector3(9.2f, 0.02f, 0f), short_ = new Vector3(9.0f, 0.02f, 0f);
        Assert.IsTrue(CreaseRules.InGround(Head.x, batUp, 0f), "at his guard");
        Assert.IsFalse(CreaseRules.InGround(8.3f, batUp, 0f), "down the pitch, the bat in the air");
        Assert.IsTrue(CreaseRules.InGround(8.3f, down, 0f), "slid the bat back");
        Assert.IsFalse(CreaseRules.InGround(8.3f, short_, 0f), "grounded short of the line");
    }

    [TestCase("1lb", "1 LEG BYE")]
    [TestCase("4lb", "4 LEG BYES")]
    public void LegByesReadAndAreSignalled(string entry, string label)
    {
        BallOutcome o = HUD.Describe(entry, eGameState.InGame_BallFielded);
        Assert.AreEqual(label, o.Label);
        Assert.AreEqual(UmpireSignal.LegBye, o.Signal);
        Assert.AreEqual(entry[0] - '0', ClubScoreboardFigures.BallRuns(entry));
        StringAssert.Contains("leg bye", CareerMatchLogic.BallResult(entry, null));
    }

    [Test]
    public void TheScorecardNamesThem()
    {
        Assert.AreEqual("lbw b Khan", Dismissals.HowOut(eHowOut.Lbw, "Khan"));
        Assert.AreEqual("st wk b Khan", BattingCard.CompactHowOut(Dismissals.HowOut(eHowOut.Stumped, "Khan")));
        Assert.IsNull(Dismissals.HowOut(eHowOut.Bowled, "Khan"), "bowled and caught are HUD's own");
        Assert.AreEqual(5, (int)eHowOut.Lbw, "saves keep the number");
    }

    [Test]
    public void NotOutOffANoBallOrAFreeHit()
    {
        try
        {
            NoBalls.NewInnings();
            Dismissals.Clear();
            Assert.IsTrue(Dismissals.Give(eHowOut.Lbw));
            Dismissals.Clear();
            NoBalls.OweFreeHit(true);
            NoBalls.NewDelivery(() => 1f);
            Assert.IsFalse(Dismissals.Give(eHowOut.Lbw));
            Assert.AreEqual(eHowOut.None, Dismissals.Pending);
        }
        finally { NoBalls.NewInnings(); Dismissals.Clear(); }
    }
}
