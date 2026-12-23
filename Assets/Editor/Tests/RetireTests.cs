using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Retired hurt and retired out in the scorebook and on the card (HUDRetire).</summary>
public class RetireTests
{
    private GameObject go;
    private HUD hud;

    [SetUp]
    public void SetUp()
    {
        go = new GameObject("HUD (test)");
        hud = go.AddComponent<HUD>();
        hud.Batsmen = new List<Batsman>();
        for (int i = 0; i < 11; i++)
            hud.Batsmen.Add(new Batsman("B" + i));
        hud.CurrentBatsman = hud.Batsmen[0];
        hud.CurrentRunner = hud.Batsmen[1];
        hud.NextBatsmanIndex = 2;
    }

    [TearDown]
    public void TearDown() => Object.DestroyImmediate(go);

    [Test]
    public void HurtCostsNoWicketAndHeIsLastInAgain()
    {
        hud.CurrentBatsman.Runs = 23;
        Assert.IsTrue(hud.RetireInBook(true));
        Assert.AreEqual("B2", hud.CurrentBatsman.Name);
        Assert.AreEqual(0, hud.Wickets);
        Assert.AreEqual("B0", hud.Batsmen[10].Name);
        Assert.AreEqual(23, hud.Batsmen[10].Runs);
        var came = new List<string>();
        while (hud.CanRetire(false)) { hud.RetireInBook(false); came.Add(hud.CurrentBatsman.Name); }
        CollectionAssert.AreEqual(new[] { "B3", "B4", "B5", "B6", "B7", "B8", "B9", "B10", "B0" }, came);
        Assert.AreEqual(9, hud.Wickets);
        Assert.IsFalse(hud.CanRetire(true), "nobody left to come in");
    }

    [Test]
    public void OutIsAWicketButNeverTheLast()
    {
        Assert.IsTrue(hud.RetireInBook(false));
        Assert.AreEqual(1, hud.Wickets);
        Assert.AreEqual("B2", hud.CurrentBatsman.Name);
        StringAssert.Contains("retired out", hud.LastDismissal);
        hud.Wickets = 9;
        Assert.IsFalse(hud.RetireInBook(false));
    }

    [Test]
    public void TheCardSaysSoUntilHeIsBack()
    {
        var feed = new BattingCardFeed();
        feed.UseBook(hud.Batsmen);
        Batsman gone = hud.CurrentBatsman;
        gone.Runs = 12;
        hud.RetireInBook(true);
        feed.Record(gone, hud.LastDismissal);
        BattingCard card = feed.Build(hud, "Us");
        Assert.AreEqual("retired hurt", card.Rows[10].HowOut);
        Assert.AreEqual("12", card.Rows[10].Runs);
        Assert.AreEqual("yet to bat", card.Rows[9].HowOut);
        hud.CurrentBatsman = gone;
        Assert.AreEqual("not out", feed.Build(hud, "Us").Rows[10].HowOut);
    }
}
