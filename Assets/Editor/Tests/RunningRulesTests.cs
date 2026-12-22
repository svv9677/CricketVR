using NUnit.Framework;

/// <summary>Running between the wickets: runs counted, sent back, and who is run out (RunningRules).</summary>
public class RunningRulesTests
{
    private const float Dt = 1f / 90f;

    private static float RunUntil(RunningRules r, System.Func<bool> done, float limit = 20f)
    {
        float t = 0f;
        while (!done() && t < limit) { r.Step(Dt); t += Dt; }
        Assert.Less(t, limit, "never got there");
        return t;
    }

    [Test]
    public void NobodyRunsUntilCalled()
    {
        var r = new RunningRules();
        for (int i = 0; i < 500; i++) r.Step(Dt);
        Assert.AreEqual(0, r.Completed);
        Assert.AreEqual(eRunOut.NotOut, r.StumpsBroken(true));
    }

    [Test]
    public void ARunCountsWhenFinishedAndTakesAboutThreeSeconds()
    {
        var r = new RunningRules();
        r.Call();
        float t = RunUntil(r, () => !r.Running);
        Assert.AreEqual(1, r.Completed);
        Assert.That(t, Is.InRange(2.8f, 3.6f));
        Assert.AreEqual(RunningRules.TimeFor(0f, 0f), t, 0.05f, "the estimate is the run");
    }

    [Test]
    public void CallingAgainRunsAnother()
    {
        var r = new RunningRules();
        r.Call();
        r.Step(Dt);
        r.Call();
        RunUntil(r, () => !r.Running);
        Assert.AreEqual(2, r.Completed);
    }

    [Test]
    public void SentBackBeforeHalfwayIsNoRun()
    {
        var r = new RunningRules();
        r.Call();
        RunUntil(r, () => r.Progress > 0.3f);
        r.Stop();
        RunUntil(r, () => !r.Running);
        Assert.AreEqual(0, r.Completed);
        Assert.AreEqual(0f, r.Progress);
    }

    [Test]
    public void StoppedAfterHalfwayFinishesThisOneButNotTheNext()
    {
        var r = new RunningRules();
        r.Call();
        RunUntil(r, () => r.Progress > 0.6f);
        r.Call();
        r.Stop();
        RunUntil(r, () => !r.Running);
        Assert.AreEqual(1, r.Completed);
    }

    [Test]
    public void StoppedOnTheSecondKeepsTheFirst()
    {
        var r = new RunningRules();
        r.Call(); r.Step(Dt); r.Call();
        RunUntil(r, () => r.Completed == 1 && r.Progress > 0.2f);
        r.Stop();
        RunUntil(r, () => !r.Running);
        Assert.AreEqual(1, r.Completed);
    }

    [Test]
    public void CalledOnAgainAfterBeingSentBackCarriesOn()
    {
        var r = new RunningRules();
        r.Call();
        RunUntil(r, () => r.Progress > 0.3f);
        r.Stop();
        for (int i = 0; i < 10; i++) r.Step(Dt);
        r.Call();
        RunUntil(r, () => !r.Running);
        Assert.AreEqual(1, r.Completed);
    }

    [Test]
    public void TheBatterNearerTheBrokenStumpsIsOut()
    {
        var r = new RunningRules();
        r.Call();
        RunUntil(r, () => r.Progress > 0.3f);
        // Not crossed: each is nearer the end he left.
        Assert.AreEqual(eRunOut.Striker, r.StumpsBroken(true));
        Assert.AreEqual(eRunOut.NonStriker, r.StumpsBroken(false));
        RunUntil(r, () => r.Progress > 0.7f);
        Assert.AreEqual(eRunOut.NonStriker, r.StumpsBroken(true));
        Assert.AreEqual(eRunOut.Striker, r.StumpsBroken(false));
    }

    [Test]
    public void OnTheSecondRunTheEndsAreSwapped()
    {
        var r = new RunningRules();
        r.Call(); r.Step(Dt); r.Call();
        RunUntil(r, () => r.Completed == 1 && r.Progress > 0.7f);
        Assert.AreEqual(eRunOut.Striker, r.StumpsBroken(true), "the striker is coming back to his own end");
        Assert.AreEqual(eRunOut.NonStriker, r.StumpsBroken(false));
    }

    [Test]
    public void OnceTheBallIsBackNoFurtherRunCanBeCalled()
    {
        var r = new RunningRules();
        r.Call();
        r.Step(0.02f);
        r.NoMore();
        r.Call();
        Assert.IsFalse(r.AnotherCalled);
        RunUntil(r, () => !r.Running);
        Assert.AreEqual(1, r.Completed);
        r.Call();
        Assert.IsFalse(r.Running);
        r.Clear();
        r.Call();
        Assert.IsTrue(r.Running, "the next ball starts afresh");
    }

    [Test]
    public void NoMoreThanFiveAreRunOffOneBall()
    {
        var r = new RunningRules();
        r.Call();
        for (int i = 0; i < 5000 && r.Running; i++)
        {
            r.Call();
            r.Step(0.02f);
        }
        Assert.AreEqual(RunningRules.Most, r.Completed);
    }

    [Test]
    public void ABatOverTheLineIsIn()
    {
        var r = new RunningRules();
        r.Call();
        RunUntil(r, () => (1f - r.Progress) * RunningRules.Length < RunningRules.BatReach);
        Assert.IsTrue(r.Running);
        Assert.AreEqual(eRunOut.NotOut, r.StumpsBroken(true));
        Assert.AreEqual(eRunOut.NotOut, r.StumpsBroken(false));
    }

    [Test]
    public void CloseAndGoodThrowsHitMore()
    {
        Assert.Greater(RunOutRules.HitChance(8f, 1), RunOutRules.HitChance(30f, 1));
        Assert.Greater(RunOutRules.HitChance(20f, 3), RunOutRules.HitChance(20f, 0));
        Assert.That(RunOutRules.HitChance(60f, 0), Is.InRange(0.03f, 0.1f));
    }

    [Test]
    public void HeThrowsAtTheStumpsOnlyWhenTheManThereWouldBeTooLateOrIsNotThere()
    {
        Assert.IsTrue(RunOutRules.GoForStumps(false, 5f, 1f), "nobody there");
        Assert.IsFalse(RunOutRules.GoForStumps(true, 3f, 1f), "plenty of time: to the man");
        Assert.IsTrue(RunOutRules.GoForStumps(true, 1.1f, 1f), "only a direct hit will do");
        Assert.IsFalse(RunOutRules.GoForStumps(true, 0.2f, 1f), "he is home already");
    }

    [Test]
    public void AfterAWicketTheRunTheyAreOnDoesNotCount()
    {
        var r = new RunningRules();
        r.Call();
        RunUntil(r, () => r.Progress > 0.8f);
        r.BallDead();
        RunUntil(r, () => !r.Running);
        Assert.AreEqual(0, r.Completed);
        r.Overthrown();
        r.Call();
        Assert.IsFalse(r.Running, "the ball is dead");
    }

    [Test]
    public void AnOverthrowLetsThemRunAgain()
    {
        var r = new RunningRules();
        r.Call();
        RunUntil(r, () => r.Progress > 0.5f);
        r.NoMore();
        RunUntil(r, () => !r.Running);
        r.Call();
        Assert.IsFalse(r.Running, "the ball was back");
        r.Overthrown();
        r.Call();
        RunUntil(r, () => !r.Running);
        Assert.AreEqual(2, r.Completed);
    }
}
