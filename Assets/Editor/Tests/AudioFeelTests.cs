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
        Assert.AreEqual(2f, ImpactCurves.TapVolume(3f) / ImpactCurves.TapVolume(1.5f), 1e-4f);
        Assert.AreEqual(ImpactCurves.HitCeiling, ImpactCurves.HitVolume(80f), 1e-4f, "never past the ceiling");
        Assert.Less(ImpactCurves.HitVolume(5f), 0.2f, "a soft block is quiet");
        Assert.Less(ImpactCurves.TapVolume(0.4f), 0.1f, "a soft tap is quiet");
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
        Assert.Less(soft, 0.25f, "haptics have a real range");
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
    public void ACatchIsCalledButAReflexOneIsNot()
    {
        Assert.IsTrue(CallDecision.ShouldCall(Ball(true), false));
        Assert.IsFalse(CallDecision.ShouldCall(Ball(true, 0.3f), false));
    }

    [Test]
    public void AGroundBallIsCalledOnlyWhenTwoConverge()
    {
        CallDecision.Ball ground = Ball(false);
        Assert.IsFalse(CallDecision.ShouldCall(ground, false));
        var near = new CallDecision.Rival { secondsBehind = 0.3f, meetGap = 3f, run = 8f };
        Assert.IsTrue(CallDecision.Converging(ground, near));
        Assert.IsTrue(CallDecision.ShouldCall(ground, true));
        Assert.IsFalse(CallDecision.Converging(ground, new CallDecision.Rival { secondsBehind = 2f, meetGap = 3f, run = 8f }));
        Assert.IsFalse(CallDecision.Converging(ground, new CallDecision.Rival { secondsBehind = 0.3f, meetGap = 20f, run = 8f }));
        Assert.IsFalse(CallDecision.Converging(ground, new CallDecision.Rival { secondsBehind = 0.3f, meetGap = 3f, run = 1f }));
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
