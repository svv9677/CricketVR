using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>What a saved match keeps for Continue: bowlers' actions, the field and the batter
/// book; older saves still load. Also the longer run-up and the hub's next-level lines.</summary>
public class ContinueMatchStateTests
{
    [Test]
    public void ActionRollAndFieldSurviveASaveRoundTrip()
    {
        var m = new MatchSnapshot();
        m.bowlers.Add(new MatchSnapshot.BowlerLine { name = "A", actionRoll = 12345 });
        m.field.saved = true;
        m.field.plan = BowlingPlans.OffTheory.name;
        m.field.fielders.Add(new Vector3(1f, 0f, -2f));
        m.field.places.Add(new Vector3(1f, 0f, -2f));
        m.field.names.Add("Point");

        MatchSnapshot back = JsonUtility.FromJson<MatchSnapshot>(JsonUtility.ToJson(m));

        Assert.AreEqual(12345, back.bowlers[0].actionRoll);
        Assert.IsTrue(back.field.saved);
        Assert.AreEqual(m.field.plan, back.field.plan);
        CollectionAssert.AreEqual(m.field.fielders, back.field.fielders);
        CollectionAssert.AreEqual(m.field.names, back.field.names);
    }

    [Test]
    public void AnOldSaveHasNoRollAndNoField()
    {
        MatchSnapshot old = JsonUtility.FromJson<MatchSnapshot>(
            "{\"version\":1,\"bowlers\":[{\"name\":\"A\",\"balls\":6,\"conceded\":4,\"wickets\":1}]}");
        Assert.AreEqual(-1, old.bowlers[0].actionRoll);
        Assert.IsFalse(old.field != null && old.field.saved);
    }

    [Test]
    public void ABowlersActionIsNotDrawnAgainForALaterInnings()
    {
        var before = new List<Bowler> { new Bowler("A", eBowlerKind.Fast) { ActionRoll = 7 } };
        var after = new List<Bowler> { new Bowler("A", eBowlerKind.Fast) };
        HUD.KeepActions(before, after);
        Assert.AreEqual(7, after[0].ActionRoll);
    }

    [Test]
    public void TheBatterBookSurvivesASaveRoundTrip()
    {
        var book = new BatterBook();
        for (int i = 0; i < 9; i++)
            book.Add(i % 2 == 0 ? eSwingType.Pace : eSwingType.OffSpin, 0.3f, eLengthBand.GoodLength,
                     i % 5, true, i == 3, false, 40f + i);
        var field = new SavedField { book = book.Save() };
        var back = new BatterBook();
        back.Load(JsonUtility.FromJson<SavedField>(JsonUtility.ToJson(field)).book);

        Assert.AreEqual(book.BallsSinceWicket, back.BallsSinceWicket);
        Assert.AreEqual(book.DotsInARow, back.DotsInARow);
        Assert.AreEqual(book.RecentSingles(), back.RecentSingles());
        foreach (eSwingType t in new[] { eSwingType.Pace, eSwingType.OffSpin })
        {
            CollectionAssert.AreEqual(book.For(t).wheel, back.For(t).wheel);
            CollectionAssert.AreEqual(book.For(t).runs, back.For(t).runs);
            Assert.AreEqual(book.For(t).totalFalse, back.For(t).totalFalse);
        }
    }

    [Test]
    public void OnlyTheQuicksRunUpGrowsByOneStrideLoop()
    {
        var quick = new AFInfo(new Vector3(-15f, 0f, 2.3f), new Vector3(0f, 90f, 0f), MocapDelivery.PaceAction, 4.5f, 1, 3);
        var medium = new AFInfo(new Vector3(-16f, 0f, 2f), new Vector3(0f, 90f, 0f), MocapDelivery.MediumAction, 4.5f, 0, 2);
        AFInfo longer = AnimatedBowler.LongerRunUp(quick);
        Assert.AreEqual(quick.runRepeat + 1, longer.runRepeat);
        Assert.AreEqual(quick.startPos - AnimatedBowler.RunLoop, longer.startPos);
        Assert.AreSame(medium, AnimatedBowler.LongerRunUp(medium));
    }

    [Test]
    public void TheNextLevelSaysWhatIsMissing()
    {
        var p = new CareerProfile { name = "Sam", rung = eRung.Club };
        string text = CareerNextLevel.Text(p);
        StringAssert.Contains("Overall", text);
        StringAssert.Contains("need " + Mathf.CeilToInt(Ladder.PromotionRating(eRung.Club)), text);
        StringAssert.Contains("need " + Scouting.MinReports, text);
    }
}
