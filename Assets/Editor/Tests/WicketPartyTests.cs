using System;
using NUnit.Framework;
using UnityEngine;

public class WicketPartyTests
{
    [Test]
    public void EveryWayOutIsCheered()
    {
        foreach (eHowOut how in Enum.GetValues(typeof(eHowOut)))
        {
            WicketParty.Plan p = WicketParty.For(how);
            Assert.Greater(p.crowd, 0f, how.ToString());
            Assert.Greater(p.roar, 0f, how.ToString());
            Assert.IsNotEmpty(p.line, how.ToString());
        }
    }

    [Test]
    public void TheRightManIsCheered()
    {
        Assert.AreEqual(WicketParty.Star.Bowler, WicketParty.For(eHowOut.Bowled).star);
        Assert.AreEqual(WicketParty.Star.Bowler, WicketParty.For(eHowOut.Lbw).star);
        Assert.AreEqual(WicketParty.Star.Catcher, WicketParty.For(eHowOut.Caught).star);
        Assert.AreEqual(WicketParty.Star.Catcher, WicketParty.For(eHowOut.RunOut).star);
        Assert.AreEqual(WicketParty.Star.Keeper, WicketParty.For(eHowOut.Stumped).star);
        Assert.AreEqual(WicketParty.Star.Keeper, WicketParty.For(eHowOut.CaughtBehind).star);
    }

    [Test]
    public void OnlyACatchIsCalledACatch()
    {
        foreach (eHowOut how in Enum.GetValues(typeof(eHowOut)))
            Assert.AreEqual(how == eHowOut.Caught || how == eHowOut.CaughtBehind || how == eHowOut.CaughtAndBowled,
                            WicketParty.For(how).line == "catch", how.ToString());
    }

    [Test]
    public void AHitWicketGaspsThenCheersLess()
    {
        WicketParty.Plan hit = WicketParty.For(eHowOut.HitWicket), bowled = WicketParty.For(eHowOut.Bowled);
        Assert.IsTrue(hit.gasp);
        Assert.Greater(hit.wait, 0f);
        Assert.Less(hit.crowd, bowled.crowd);
        Assert.IsFalse(bowled.gasp);
    }

    [Test]
    public void WhatWasGivenComesBeforeWhatTheBallDiedAs()
    {
        Assert.AreEqual(eHowOut.RunOut, WicketParty.How(eHowOut.RunOut, eGameState.InGame_BallFielded, "AFielder_01"));
        Assert.AreEqual(eHowOut.Lbw, WicketParty.How(eHowOut.Lbw, eGameState.InGame_BallMissed, null));
        Assert.AreEqual(eHowOut.Bowled, WicketParty.How(eHowOut.None, eGameState.InGame_Bowled, null));
        Assert.AreEqual(eHowOut.Caught, WicketParty.How(eHowOut.None, eGameState.InGame_BallFielded, "AFielder_01"));
        Assert.AreEqual(eHowOut.CaughtBehind, WicketParty.How(eHowOut.None, eGameState.InGame_BallMissed, null));
    }

    [Test]
    public void ALineWithNoVoiceYetFallsBack()
    {
        Assert.AreEqual("stop", WicketParty.Spoken("runout", g => g == "stop"));
        Assert.AreEqual("runout", WicketParty.Spoken("runout", g => true));
        Assert.AreEqual("wicket", WicketParty.Spoken("wicket", g => false));
    }

    [Test]
    public void NobodyRunsThroughThePlayer()
    {
        Vector3 player = new Vector3(9.3f, 1.7f, 0f);
        Assert.IsTrue(WicketParty.PassesNear(new Vector3(0f, 0f, 0f), new Vector3(14f, 0f, 0.5f), player, 1.6f));
        Assert.IsFalse(WicketParty.PassesNear(new Vector3(16f, 0f, 4f), new Vector3(14f, 0f, 0.5f), player, 1.6f));
        Assert.IsFalse(WicketParty.PassesNear(new Vector3(0f, 0f, 0f), new Vector3(-10f, 0f, 0f), player, 1.6f));
    }
}
