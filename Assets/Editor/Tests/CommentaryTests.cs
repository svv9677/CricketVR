using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class CommentaryTests
{
    private static string For(Commentary.Facts f, float roll = 0f) => Commentary.For(f, roll);

    /// Everything the rules can ask for has words, at least two of them.
    [Test]
    public void EveryKindHasLines()
    {
        var kinds = new HashSet<string> { "beaten", "dropped" };
        foreach (eHowOut h in Enum.GetValues(typeof(eHowOut))) kinds.Add(Commentary.Wicket(h));
        foreach (eWeather w in Enum.GetValues(typeof(eWeather))) { kinds.Add(Commentary.Opening(w, false)); kinds.Add(Commentary.Opening(w, true)); }
        foreach (UmpireSignal s in Enum.GetValues(typeof(UmpireSignal)))
            foreach (int boundary in new[] { 0, 4, 6 })
                for (int bits = 0; bits < 512; bits++)
                    foreach (float roll in new[] { 0f, 1f })
                    {
                        string k = For(new Commentary.Facts
                        {
                            signal = s, boundary = boundary, runs = bits & 3, edged = (bits & 4) != 0, duck = (bits & 8) != 0,
                            fifty = (bits & 16) != 0, overDone = (bits & 32) != 0, maiden = (bits & 64) != 0,
                            tight = (bits & 128) != 0, worn = (bits & 256) != 0, carry = (bits & 1) * 120f, howOut = eHowOut.Bowled,
                        }, roll);
                        if (k != null) kinds.Add(k);
                    }
        kinds.Add(For(new Commentary.Facts { hundred = true }));
        kinds.Add(For(new Commentary.Facts { won = true }));
        foreach (string k in kinds)
        {
            Assert.IsTrue(Commentary.Lines.TryGetValue(k, out string[] lines), $"no lines for {k}");
            Assert.GreaterOrEqual(lines.Length, 2, k);
        }
        foreach (string written in Commentary.Lines.Keys)
            Assert.IsTrue(kinds.Contains(written), $"{written} is never said");
    }

    [Test]
    public void TheBiggestThingIsSaid()
    {
        Assert.AreEqual("won", For(new Commentary.Facts { won = true, boundary = 6, signal = UmpireSignal.Six }));
        Assert.AreEqual("hundred", For(new Commentary.Facts { hundred = true, boundary = 4, signal = UmpireSignal.Four }));
        Assert.AreEqual("noball_boundary", For(new Commentary.Facts { boundary = 6, signal = UmpireSignal.NoBall }));
        Assert.AreEqual("six_big", For(new Commentary.Facts { boundary = 6, signal = UmpireSignal.Six, carry = 110f }));
        Assert.AreEqual("four_edge", For(new Commentary.Facts { boundary = 4, signal = UmpireSignal.Four, edged = true }));
        Assert.AreEqual("runout", For(new Commentary.Facts { signal = UmpireSignal.Out, howOut = eHowOut.RunOut }));
    }

    [Test]
    public void AnOrdinaryBallIsMostlyLeftAlone()
    {
        Assert.IsNull(For(new Commentary.Facts(), 0.5f));
        Assert.IsNull(For(new Commentary.Facts { runs = 1 }, 0f));
        Assert.IsNull(For(new Commentary.Facts { signal = UmpireSignal.Bye }, 0f));
    }

    [Test]
    public void NoLineTwiceRunning()
    {
        string last = null;
        for (int i = 0; i < 40; i++)
        {
            string line = Commentary.Pick("four", 0.3f);
            Assert.AreNotEqual(last, line);
            Assert.IsNotEmpty(Commentary.Text(line));
            last = line;
        }
        Assert.IsNull(Commentary.Pick("no such kind", 0f));
    }

    [Test]
    public void ALineFromANewerHeadsetIsNotShown()
    {
        foreach (string line in new[] { null, "", "four", "four_0", "four_99", "nothing_1" })
            Assert.IsNull(Commentary.Text(line));
    }

    [TestCase(150, 140, 6, true)]
    [TestCase(150, 149, 6, false)]     // a stroll
    [TestCase(150, 120, 6, false)]     // gone
    [TestCase(150, 140, 30, false)]    // a long way off yet
    [TestCase(0, 40, 6, false)]        // no chase
    public void ACloseChase(int target, int runs, int ballsLeft, bool tight) =>
        Assert.AreEqual(tight, Commentary.Tight(target, runs, ballsLeft));
}
