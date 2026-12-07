using NUnit.Framework;
using UnityEngine;

/// The 2026-12-07 sound changes: impact loudness true to the speed, the whoosh coming in early,
/// who calls for a ball, and the distance model.
public class AudioFeelTests
{
    [Test]
    public void DoublingTheImpactSpeedIsSixDecibelsLouder()
    {
        Assert.AreEqual(2f, ImpactCurves.HitVolume(20f) / ImpactCurves.HitVolume(10f), 1e-4f);
        Assert.AreEqual(ImpactCurves.HitCeiling, ImpactCurves.HitVolume(80f), 1e-4f, "never past the ceiling");
        Assert.AreEqual(ImpactCurves.HitFloor, ImpactCurves.HitVolume(2f), 1e-4f, "a soft block is still heard");
    }

    [Test]
    public void TheSoftestTouchOnTheGroundIsHeardAndFelt()
    {
        Assert.GreaterOrEqual(ImpactCurves.TapVolume(0f, 0f), 0.3f);
        ImpactCurves.TapHaptics(0f, 0f, out float strength, out float seconds);
        Assert.GreaterOrEqual(strength, 0.35f);
        Assert.GreaterOrEqual(seconds, 0.06f);
        Assert.Greater(ImpactCurves.TapVolume(2f, 0f), ImpactCurves.TapVolume(0.2f, 0f));
        Assert.Greater(ImpactCurves.TapVolume(0.2f, 0.1f), ImpactCurves.TapVolume(0.2f, 0f), "pushed in");
        ImpactCurves.TapHaptics(0f, 0.1f, out float pushed, out _);
        Assert.Greater(pushed, strength);
        ImpactCurves.HitHaptics(1f, true, out float block, out float blockSeconds);
        Assert.GreaterOrEqual(block, 0.28f);
        Assert.GreaterOrEqual(blockSeconds, 0.07f);
    }

    [Test]
    public void ABatRestingOnTheGroundKnocksOnceAndAgainOnlyWhenPushedOrLifted()
    {
        var touch = new GroundTouch();
        Assert.IsTrue(touch.Step(0.008f, 1f), "the softest touch");
        for (int i = 1; i < 100; i++)
            Assert.IsFalse(touch.Step(i % 2 == 0 ? 0.015f : -0.01f, 1f + i * 0.014f), "resting with a trembling hand");
        Assert.IsTrue(touch.Step(-0.08f, 3f), "the hand pushes on");
        Assert.IsFalse(touch.Step(-0.08f, 3.5f), "held there");
        Assert.IsFalse(touch.Step(-0.01f, 4f), "eased off");
        Assert.IsTrue(touch.Step(-0.1f, 4.5f), "pushed again");
        Assert.IsFalse(touch.Step(0.1f, 5f));
        Assert.IsTrue(touch.Step(0f, 5.2f), "lifted and put down");
    }

    [Test]
    public void AMiddledHitIsBrighterAndAMishitBuzzesHarder()
    {
        float middled = ImpactCurves.HitCorner(25f, BatContact.ContactKind.Middled, 1f);
        float edge = ImpactCurves.HitCorner(25f, BatContact.ContactKind.ThickEdge, 0.2f);
        Assert.Greater(middled, 2f * edge);
        Assert.Greater(middled, ImpactCurves.HitCorner(8f, BatContact.ContactKind.Middled, 1f));
        ImpactCurves.HitHaptics(15f, true, out float clean, out float cleanSeconds);
        ImpactCurves.HitHaptics(15f, false, out float off, out float offSeconds);
        Assert.Greater(off, clean);
        Assert.Greater(offSeconds, cleanSeconds);
        ImpactCurves.HitHaptics(3f, true, out float soft, out _);
        Assert.Less(soft, 0.45f, "haptics have a real range above the floor");
    }

    [Test]
    public void TapSpeedIsNotFooledByOneUnevenFrame()
    {
        const float dt = 1f / 72f;
        float[] times = { 0f, dt, 2 * dt, 3 * dt };
        float[] steady = { 0.12f, 0.08f, 0.04f, 0f };
        Assert.AreEqual(0.04f / dt, ImpactCurves.TapSpeed(steady, times, 4), 0.01f);
        float[] spike = { 0.12f, 0.08f, 0.075f, 0f };
        Assert.Less(ImpactCurves.TapSpeed(spike, times, 4), 1.6f * 0.04f / dt);
        Assert.AreEqual(0f, ImpactCurves.TapSpeed(steady, times, 1));
    }

    [Test]
    public void TheWhooshIsHeardEarlyInTheSwing()
    {
        Assert.Greater(BatWhoosh.Loudness(8f), 0.08f);
        Assert.Greater(BatWhoosh.Loudness(5f), 0f);
    }

    private static CallDecision.Ball Ball(bool airborne, float seconds = 2f, float run = 10f) =>
        new CallDecision.Ball { airborne = airborne, meetHeight = 1.4f, secondsToTake = seconds, takerRun = run };

    [Test]
    public void OnlyAHighCatchIsShouted()
    {
        CallDecision.Ball skier = Ball(true), flat = Ball(true);
        skier.apex = 15f;
        flat.apex = 3f;
        Assert.AreEqual(CallDecision.Shout.Loud, CallDecision.Decide(skier, false));
        Assert.AreEqual(CallDecision.Shout.Moderate, CallDecision.Decide(flat, true));
        Assert.AreEqual(CallDecision.Shout.None, CallDecision.Decide(Ball(true, 0.3f), false), "a reflex catch");
        FieldingCalls.Level(CallDecision.Shout.Loud, out float loud, out float far);
        FieldingCalls.Level(CallDecision.Shout.Moderate, out float moderate, out _);
        FieldingCalls.Level(CallDecision.Shout.Soft, out float soft, out float near);
        Assert.Greater(loud, 1.8f * moderate);
        Assert.Greater(moderate, 1.5f * soft);
        Assert.Greater(far, near);
    }

    [Test]
    public void AGroundBallIsCalledSoftlyOnlyWhenTwoCloseByConverge()
    {
        CallDecision.Ball ground = Ball(false);
        Assert.AreEqual(CallDecision.Shout.None, CallDecision.Decide(ground, false));
        var near = new CallDecision.Rival { secondsBehind = 0.3f, meetGap = 3f, run = 8f, apart = 9f };
        Assert.IsTrue(CallDecision.Converging(ground, near));
        Assert.AreEqual(CallDecision.Shout.Soft, CallDecision.Decide(ground, true));
        CallDecision.Rival r = near;
        r.apart = 30f;
        Assert.IsFalse(CallDecision.Converging(ground, r), "nowhere near him");
        r = near; r.secondsBehind = 2f;
        Assert.IsFalse(CallDecision.Converging(ground, r));
        r = near; r.meetGap = 20f;
        Assert.IsFalse(CallDecision.Converging(ground, r));
        r = near; r.run = 1f;
        Assert.IsFalse(CallDecision.Converging(ground, r));
        Assert.IsFalse(CallDecision.Converging(Ball(false, 2f, 1f), near), "the taker is not running at it");
    }

    [Test]
    public void SoundCarriesFurtherThanTheInverseLaw()
    {
        Assert.AreEqual(1f, SoundRange.Gain(2f, 4f));
        Assert.Greater(SoundRange.Gain(40f, 4f), 4f / 40f);
        var go = new GameObject("probe");
        try
        {
            var s = go.AddComponent<AudioSource>();
            SoundRange.Apply(s, 4f, 40f);
            AnimationCurve c = s.GetCustomCurve(AudioSourceCurveType.CustomRolloff);
            foreach (float d in new[] { 6f, 15f, 40f, 90f })
                Assert.AreEqual(SoundRange.Gain(d, 4f), c.Evaluate(d / s.maxDistance), 0.03f, $"at {d} m");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [Test]
    public void TheCallsAreThere()
    {
        AudioClip[] all = Resources.LoadAll<AudioClip>("Sounds/Calls");
        Assert.GreaterOrEqual(System.Array.FindAll(all, a => a.name.StartsWith("mine_")).Length, 3);
        Assert.GreaterOrEqual(System.Array.FindAll(all, a => a.name.StartsWith("keeper_")).Length, 1);
    }
}
