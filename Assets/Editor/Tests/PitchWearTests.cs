using System;
using NUnit.Framework;
using UnityEngine;

public class PitchWearTests
{
    [Test]
    public void ItStartsNewAndOnlyWears()
    {
        foreach (ePitch p in Enum.GetValues(typeof(ePitch)))
            foreach (eWeather w in Enum.GetValues(typeof(eWeather)))
            {
                Assert.AreEqual(0f, PitchWear.Wear(0, p, w));
                float last = 0f;
                for (int balls = 6; balls <= PitchWear.FullWear; balls += 6)
                {
                    float now = PitchWear.Wear(balls, p, w);
                    Assert.GreaterOrEqual(now, last);
                    Assert.LessOrEqual(now, 1f);
                    last = now;
                }
            }
    }

    [Test]
    public void AShortMatchBarelyWearsItAndATestBreaksItUp()
    {
        Assert.Less(PitchWear.Wear(30, ePitch.Flat, eWeather.Sunny), 0.1f, "five overs");
        Assert.That(PitchWear.Wear(120, ePitch.Flat, eWeather.Sunny), Is.InRange(0.12f, 0.22f), "a twenty-over chase");
        Assert.AreEqual(1f, PitchWear.Wear(PitchWear.FullWear, ePitch.Flat, eWeather.Sunny), 1e-4f, "a Test's last ball");
    }

    [Test]
    public void DustWearsFasterAndCloudSlower()
    {
        Assert.Greater(PitchWear.Wear(300, ePitch.Dusty, eWeather.Sunny), PitchWear.Wear(300, ePitch.Flat, eWeather.Sunny));
        Assert.Less(PitchWear.Wear(300, ePitch.Flat, eWeather.Drizzle), PitchWear.Wear(300, ePitch.Flat, eWeather.Sunny));
    }

    [Test]
    public void ANewPitchInTheSunIsTheOneItAlwaysWas()
    {
        foreach (ePitch p in Enum.GetValues(typeof(ePitch)))
        {
            StadiumConditions.Pitch f = StadiumConditions.For(p), n = PitchWear.Worn(f, 0f, eWeather.Sunny);
            Assert.AreEqual(f.restitution, n.restitution, 1e-5f);
            Assert.AreEqual(f.grip, n.grip, 1e-5f);
            Assert.AreEqual(f.seamScale, n.seamScale, 1e-5f);
            Assert.AreEqual(f.turnScale, n.turnScale, 1e-5f);
        }
        Assert.AreEqual(0f, PitchWear.Uneven(0f, 1f));
        Assert.AreEqual(1f, PitchWear.For(eWeather.Sunny).swing);
    }

    [Test]
    public void WornItTurnsMoreAndSeamsLessAndKeepsLower()
    {
        foreach (ePitch p in Enum.GetValues(typeof(ePitch)))
        {
            StadiumConditions.Pitch f = StadiumConditions.For(p), w = PitchWear.Worn(f, 1f, eWeather.Sunny);
            Assert.Greater(w.turnScale, f.turnScale);
            Assert.Less(w.seamScale, f.seamScale);
            Assert.Less(w.restitution, f.restitution);
            Assert.GreaterOrEqual(w.restitution, PitchWear.LeastRestitution);
        }
    }

    [Test]
    public void CloudSwingsItAndRainTakesTheTurn()
    {
        Assert.Greater(PitchWear.For(eWeather.Overcast).swing, 1f);
        Assert.Less(PitchWear.For(eWeather.Drizzle).turn, 1f);
    }

    [Test]
    public void TheBounceIsUnevenBothWaysWithinLimits()
    {
        Assert.AreEqual(0.06f, PitchWear.Uneven(1f, 1f), 1e-5f);
        Assert.AreEqual(-0.06f, PitchWear.Uneven(1f, -1f), 1e-5f);
        Assert.Less(Mathf.Abs(PitchWear.Uneven(1f, 0.5f)), 0.02f);
    }

    /// A slot saved before there was weather is sunny, and the weather is kept with a slot's setup.
    [Test]
    public void ASlotKeepsItsWeather()
    {
        Assert.AreEqual((int)eWeather.Sunny, JsonUtility.FromJson<QuickPlaySetup>("{\"pitch\":1}").weather);
        eWeather was = MatchSetup.Weather;
        try
        {
            MatchSetup.Weather = eWeather.Drizzle;
            Assert.AreEqual((int)eWeather.Drizzle, QuickPlaySetup.FromCurrent().weather);
        }
        finally { MatchSetup.Weather = was; }
    }
}
