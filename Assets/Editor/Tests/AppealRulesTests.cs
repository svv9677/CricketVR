using NUnit.Framework;
using UnityEngine;

/// <summary>What the fielders appeal for (AppealRules), and how a run out is written up (Dismissals).</summary>
public class AppealRulesTests
{
    private const float Half = BallLedgerMath.StumpHalfWidth;

    [Test]
    public void TheyAppealForEveryOneThatIsOut() =>
        Assert.IsTrue(AppealRules.ForLbw(LbwRules.Verdict.Out, 0f, 0f, 0f, 0.4f));

    [Test]
    public void ANearMissIsShoutedForAndAWideOneIsNot()
    {
        Assert.IsTrue(AppealRules.ForLbw(LbwRules.Verdict.MissingStumps, 0f, 0f, Half + 0.05f, 0.4f));
        Assert.IsFalse(AppealRules.ForLbw(LbwRules.Verdict.MissingStumps, 0f, 0f, Half + 0.4f, 0.4f));
        Assert.IsTrue(AppealRules.ForLbw(LbwRules.Verdict.GoingOver, 0f, 0f, 0f, BallLedgerMath.StumpHeight + 0.1f));
        Assert.IsFalse(AppealRules.ForLbw(LbwRules.Verdict.GoingOver, 0f, 0f, 0f, float.PositiveInfinity));
    }

    [Test]
    public void OutsideTheLineCountsOnlyIfItWasNearAndHitting()
    {
        Assert.IsTrue(AppealRules.ForLbw(LbwRules.Verdict.PitchedOutsideLeg, -Half - 0.05f, 0f, 0f, 0.4f));
        Assert.IsFalse(AppealRules.ForLbw(LbwRules.Verdict.PitchedOutsideLeg, -Half - 0.4f, 0f, 0f, 0.4f));
        Assert.IsTrue(AppealRules.ForLbw(LbwRules.Verdict.OutsideOffPlayingAShot, 0f, Half + 0.05f, 0f, 0.4f));
        Assert.IsFalse(AppealRules.ForLbw(LbwRules.Verdict.OutsideLeg, 0f, -Half - 0.05f, 1f, 0.4f));
    }

    [Test]
    public void EveryRefusalHasAReason()
    {
        foreach (LbwRules.Verdict v in System.Enum.GetValues(typeof(LbwRules.Verdict)))
            if (v != LbwRules.Verdict.Out)
                Assert.IsNotEmpty(AppealRules.Why(v), v.ToString());
    }

    [Test]
    public void RunOutNamesTheFielderWhenKnown()
    {
        Assert.AreEqual("run out (Point)", Dismissals.RunOutBy("Point"));
        Assert.AreEqual("run out", Dismissals.RunOutBy(null));
        Assert.AreEqual("run out (Point)", CareerMatchLogic.CleanHow("Ishan", "Ishan run out (Point)  7 (5)"));
        Assert.AreEqual("run out (Backward Point)", CareerMatchLogic.CleanHow("Ishan", "Ishan run out (Backward Point)  17 (25)"));
    }

    [Test]
    public void OverthrowsNeverReachTheRope()
    {
        foreach (float room in new[] { 25f, 40f, 55f })
        {
            float speed = RunOutRules.RunsOnAt(ThrowFlight.MaxSpeed, false, room);
            float gone = 0f;
            var grass = new Vector3(0f, 0f, 30f);
            for (float v = speed; v > 0f; v -= BallFlight.RollingDecelAt(grass, v) * 0.02f) gone += v * 0.02f;
            Assert.Less(gone, room);
            Assert.Greater(speed, 3f, "it still gets well past the stumps");
        }
    }

    [Test]
    public void ThereAreShoutsToPlay() =>
        Assert.AreEqual(5, System.Array.FindAll(Resources.LoadAll<AudioClip>("Sounds/Voices"), c => c.name.StartsWith(Appeal.Clips + "_")).Length);
}
