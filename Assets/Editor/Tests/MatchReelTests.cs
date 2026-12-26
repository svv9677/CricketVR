using System.Collections.Generic;
using System.Linq;
using CricketVR.LocalMatch;
using NUnit.Framework;

public class MatchReelTests
{
    private static MatchReel.Clip Clip(string title, int weight) =>
        new MatchReel.Clip { title = title, weight = weight, frames = new List<byte[]> { new byte[1], new byte[1] } };

    [Test]
    public void WicketsSixesAndFoursAreHighlights()
    {
        int wicket = MatchReel.Weight(new LocalBallResult { isWicket = true });
        int six = MatchReel.Weight(new LocalBallResult { boundary = 6 });
        int four = MatchReel.Weight(new LocalBallResult { boundary = 4 });
        Assert.Greater(wicket, six);
        Assert.Greater(six, four);
        Assert.Greater(four, 0);
        Assert.AreEqual(0, MatchReel.Weight(new LocalBallResult { runs = 4 }), "all run");
        Assert.Greater(MatchReel.Weight(new LocalBallResult { runs = 1, state = new LocalMatchState { phase = (int)eLocalPhase.MatchOver } }), 0, "the winning single");
        Assert.AreEqual(0, MatchReel.Weight(null));
    }

    [Test]
    public void AFullReelLosesItsLeastAndKeepsTheOrder()
    {
        var reel = new MatchReel();
        reel.Add(Clip("first four", 30));
        reel.Add(Clip("early wicket", 100));
        for (int i = 2; i < MatchReel.Most; i++) reel.Add(Clip("six " + i, 60));
        reel.Add(Clip("last wicket", 100));
        Assert.AreEqual(MatchReel.Most, reel.Clips.Count);
        Assert.AreEqual("early wicket", reel.Clips[0].title);
        Assert.AreEqual("last wicket", reel.Clips.Last().title);
        Assert.IsFalse(reel.Wants(30), "a four, once it is full of better");
        reel.Add(Clip("late four", 30));
        Assert.IsFalse(reel.Clips.Any(c => c.title == "late four"));
        reel.Clear();
        Assert.IsEmpty(reel.Clips);
    }

    [Test]
    public void TheRunUpIsCutAndALongBallIsEnded()
    {
        var times = new List<float>();
        var states = new List<byte>();
        for (int i = 0; i < 400; i++)
        {
            times.Add(i * 0.05f);
            states.Add((byte)(i < 100 ? eGameState.InGame_SelectDeliveryLoop : eGameState.InGame_DeliverBallLoop));
        }
        MatchReel.Trim(times, states, out int from, out int to);
        Assert.AreEqual(5f - MatchReel.Before, times[from], 0.06f);
        Assert.LessOrEqual(times[to - 1] - times[from], MatchReel.Longest + 0.001f);
        MatchReel.Trim(times.Take(50).ToList(), states.Take(50).ToList(), out from, out to);
        Assert.AreEqual(0, from);
        Assert.AreEqual(50, to);
    }

    [Test]
    public void TheCaptionSaysWhoAndTheScore()
    {
        var r = new LocalBallResult { outcomeText = "SIX", boundary = 6, state = new LocalMatchState { runs = 45, wickets = 1, overs = 4, balls = 3 } };
        MatchReel.Describe(r, "Rohit", "Bumrah", out string title, out string caption);
        Assert.AreEqual("SIX", title);
        Assert.AreEqual("Rohit off Bumrah  ·  45/1 (4.3 ov)", caption);
        r.isWicket = true;
        r.howOut = "Rohit b Bumrah  12 (9)";
        MatchReel.Describe(r, "Next man", "Bumrah", out _, out caption);
        StringAssert.StartsWith("Rohit b Bumrah", caption);
    }
}
