using NUnit.Framework;
using UnityEngine;

/// <summary>Sliding in, relays, hurrying, misfields and hit wicket: the rules, without a scene.</summary>
public class FieldingAndRunningTests
{
    private const float Dt = 1f / 72f;

    private static RunningRules RunTo(float toGo)
    {
        var r = new RunningRules();
        r.Call();
        for (int i = 0; i < 2000 && r.ToGo > toGo; i++) r.Step(Dt);
        return r;
    }

    [Test]
    public void ASlideBeatsAThrowTheRunWouldNot()
    {
        RunningRules up = RunTo(2f), down = RunTo(2f);
        Assert.IsTrue(down.Slide(true));
        for (int i = 0; i < 9; i++) { up.Step(Dt); down.Step(Dt); }   // an eighth of a second
        // The striker is making for the bowler's end.
        Assert.IsTrue(down.StrikerMakingFor(false));
        Assert.AreEqual(eRunOut.Striker, up.StumpsBroken(false));
        Assert.AreEqual(eRunOut.NotOut, down.StumpsBroken(false));
        Assert.AreEqual(eRunOut.NonStriker, down.StumpsBroken(true), "his partner did not");
    }

    [Test]
    public void NobodySlidesFromHalfway()
    {
        Assert.IsFalse(RunTo(RunningRules.SlideFrom + 1f).Slide(true));
        Assert.IsFalse(new RunningRules().Slide(true));
    }

    [Test]
    public void HeHasToGetUpBeforeTheNextOne()
    {
        float Two(bool slide)
        {
            RunningRules r = RunTo(2f);
            r.Call();
            if (slide) r.Slide(true);
            float t = 0f;
            for (; r.Completed < 2 && t < 30f; t += Dt) r.Step(Dt);
            Assert.AreEqual(RunningRules.BatReach, r.StrikerReach);
            return t;
        }
        Assert.That(Two(true) - Two(false), Is.EqualTo(RunningRules.GetUp).Within(0.05f));
    }

    [Test]
    public void TheBatIsGroundedInASlide()
    {
        float lean = RunnerFigure.GroundedLean(0.5f, 0.8f);
        Assert.That(0.5f - 0.8f * Mathf.Cos(lean * Mathf.Deg2Rad), Is.EqualTo(0.03f).Within(0.001f));
        Assert.AreEqual(0f, RunnerFigure.GroundedLean(2f, 0.8f), "too high to reach: straight down");
    }

    [Test]
    public void SentBackHeMakesForTheEndHeLeft()
    {
        RunningRules r = RunTo(RunningRules.Length * 0.8f);
        r.Stop();
        Assert.IsTrue(r.StrikerMakingFor(true));
        Assert.That(r.ToGo, Is.EqualTo(RunningRules.Length * 0.2f).Within(0.3f));
    }

    [Test]
    public void OnlyAQuickPushCounts()
    {
        var quick = new BatPush.Hand(); var slow = new BatPush.Hand();
        bool q = false, s = false;
        for (int i = 0; i <= 20; i++)
        {
            q |= quick.Pushed(0.2f + 0.02f * i, i * Dt);    // 1.4 m/s
            s |= slow.Pushed(0.2f + 0.004f * i, i * Dt);    // 0.3 m/s
        }
        Assert.IsTrue(q); Assert.IsFalse(s);
    }

    [Test]
    public void TheyHurryForARunAndStrollForNothing()
    {
        Assert.Greater(RunOutRules.Legs(true, true, 2f), 1f);
        Assert.Less(RunOutRules.Legs(false, true, 2f), 1f);
        Assert.AreEqual(1f, RunOutRules.Legs(false, true, 20f), "one racing to the rope is chased flat out");
        Assert.AreEqual(1f, RunOutRules.Legs(false, false, 2f), "so is a catch");
    }

    [Test]
    public void ADeepThrowWithNobodyToRunOutComesInThroughSomebody()
    {
        Assert.IsTrue(RunOutRules.RelayIt(50f, 0.5f, 2f));
        Assert.IsFalse(RunOutRules.RelayIt(50f, 3f, 2f), "a run out is on");
        Assert.IsFalse(RunOutRules.RelayIt(25f, 0.1f, 1f), "near enough");
        Vector3 deep = new Vector3(0f, 0f, 50f), stumps = Vector3.zero;
        Assert.Less(RunOutRules.OnTheWay(deep, stumps, new Vector3(3f, 0f, 26f)), 6f);
        Assert.IsTrue(float.IsInfinity(RunOutRules.OnTheWay(deep, stumps, new Vector3(20f, 0f, 25f))));
        Assert.IsTrue(float.IsInfinity(RunOutRules.OnTheWay(deep, stumps, new Vector3(0f, 0f, 45f))));
    }

    [Test]
    public void DropsAndMisfieldsAreAboutAsCommonAsInARealSide()
    {
        for (int level = 0; level < 4; level++)
        {
            Assert.That(FieldingErrors.DropChance(12f, level), Is.InRange(0.02f, 0.05f), "a sitter");
            Assert.That(FieldingErrors.DropChance(34f, level), Is.InRange(0.2f, 0.4f), "a flat drive");
            Assert.That(FieldingErrors.MisfieldChance(12f, false, level), Is.InRange(0.005f, 0.04f));
            Assert.Greater(FieldingErrors.MisfieldChance(12f, true, level), FieldingErrors.MisfieldChance(12f, false, level));
        }
        Assert.Greater(FieldingErrors.DropChance(20f, 0), FieldingErrors.DropChance(20f, 3));
    }

    [Test]
    public void TheBatIntoTheStumpsIsHitWicketAndPastThemIsNot()
    {
        const float x = BallDelivery.BatsmanStumpsX;
        Vector3 inFront = new Vector3(x - 0.3f, 0.4f, 0f), behind = new Vector3(x + 0.3f, 0.4f, 0f);
        Assert.IsTrue(HitWicketRules.Touches(inFront, behind, 0f, x, 0f), "even at a speed that skips them in a frame");
        Vector3 wide = Vector3.forward * (BallLedgerMath.StumpHalfWidth + 0.05f), high = Vector3.up * 0.5f;
        Assert.IsFalse(HitWicketRules.Touches(inFront + wide, behind + wide, 0f, x, 0f));
        Assert.IsTrue(HitWicketRules.Touches(inFront + wide, behind + wide, 0.07f, x, 0f), "a leg is thicker");
        Assert.IsFalse(HitWicketRules.Touches(inFront + high, behind + high, 0f, x, 0f));
        Assert.IsFalse(HitWicketRules.Touches(new Vector3(x, 0.4f, 0f), behind, 0f, x, 0f), "resting in them already");
    }

    [Test]
    public void HitWicketAndAWideStumpingAreWrittenUp()
    {
        Assert.AreEqual("HIT WICKET", Dismissals.Label(eHowOut.HitWicket));
        Assert.AreEqual(8, (int)eHowOut.HitWicket, "saves keep the number");
        BallOutcome o = HUD.Describe("wdW", eGameState.InGame_BallMissed);
        Assert.AreEqual(UmpireSignal.Out, o.Signal);
        Assert.IsTrue(HUD.IsWicket("wdW"));
        Assert.IsFalse(CareerMatchLogic.IsLegal("wdW"));
        Assert.AreEqual("wide, OUT - st wk b Lee", CareerMatchLogic.BallResult("wdW", "st wk b Lee"));
        Assert.AreEqual("1 run, OUT", CareerMatchLogic.BallResult("1W", null));
    }
}
