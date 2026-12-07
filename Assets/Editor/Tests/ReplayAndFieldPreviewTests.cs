using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The six card's rounding, the field preview's map and change detection, and the autosave guard.
public class ReplayAndFieldPreviewTests
{
    [TestCase(0f, 0)]
    [TestCase(99.49f, 99)]
    [TestCase(99.5f, 100)]
    [TestCase(100f, 100)]
    [TestCase(100.4f, 100)]
    [TestCase(100.5f, 101)]
    [TestCase(101.5f, 102)]
    public void SixDistanceIsWholeMetresHalvesUp(float metres, int shown)
    {
        Assert.AreEqual(shown, SixCard.Metres(metres));
        StringAssert.StartsWith(shown.ToString(), SixCard.DistanceText(metres));
        StringAssert.DoesNotContain(".", SixCard.DistanceText(metres));
    }

    [Test]
    public void TheCardComesUpAboutASecondBeforeTheReplayEnds()
    {
        Assert.AreEqual(8f - SixCard.LeadSeconds, SixCard.From(1f, 8f), 1e-4f);
        Assert.AreEqual(1f, SixCard.From(1f, 1.5f), "a very short replay: from its start");
        Assert.That(SixCard.LeadSeconds, Is.InRange(0.8f, 1.5f));
        Assert.Greater(SixCard.LeadSeconds, SixCard.AnimateSeconds, "it has arrived before the picture stops");
    }

    [TestCase(72f, 2)]
    [TestCase(90f, 3)]
    [TestCase(120f, 4)]
    public void ReplayFramesAreEvenlySpacedOnTheDisplay(float refresh, int every)
    {
        Assert.AreEqual(every, CameraReplay.FramesPerRender(refresh, 36f));
    }

    [Test]
    public void MapIsTheBattersViewWithTheBowlerAtTheTop()
    {
        Assert.Greater(FieldPreview.ToMap(new Vector3(BallDelivery.BowlerStumpsX, 0f, 0f), 60f).y, 0f);
        Assert.Less(FieldPreview.ToMap(new Vector3(BallDelivery.BatsmanStumpsX, 0f, 0f), 60f).y, 0f);
        Assert.AreEqual(1f, FieldPreview.ToMap(new Vector3(0f, 0f, 200f), 60f).magnitude, 1e-4f);
    }

    [TestCase(eBattingStyle.RightHanded, 1f)]
    [TestCase(eBattingStyle.LeftHanded, -1f)]
    public void OffSideIsOnTheBattersOwnSide(eBattingStyle hand, float side)
    {
        var ground = new FieldSets.Ground
        {
            strikerX = BallDelivery.BatsmanStumpsX, nonStrikerX = BallDelivery.BowlerStumpsX,
            boundary = 60f, keeperX = 15f, offSign = FieldPreview.OffSide(hand),
        };
        Vector3 point = FieldSets.Place(new FieldSets.Position("Point", FieldSets.Kind.Ring, 92f), ground);
        Vector3 squareLeg = FieldSets.Place(new FieldSets.Position("Square leg", FieldSets.Kind.Ring, -90f), ground);
        Assert.Greater(FieldPreview.ToMap(point, 60f).x * side, 0f);
        Assert.Less(FieldPreview.ToMap(squareLeg, 60f).x * side, 0f);
    }

    private static List<Vector3> Field() => new List<Vector3>
    {
        new Vector3(-20f, 0f, 10f), new Vector3(0f, 0f, 30f), new Vector3(15f, 0f, -25f),
    };

    [Test]
    public void TheSamePlacesAreNoChangeWhoeverStandsThere()
    {
        List<Vector3> now = Field();
        now.Reverse();
        now[0] += new Vector3(1f, 0f, 1f);
        Assert.IsFalse(FieldPreview.Changed(Field(), now));
    }

    [Test]
    public void AMovedFielderIsAChange()
    {
        List<Vector3> now = Field();
        now[1] += new Vector3(8f, 0f, 0f);
        Assert.IsTrue(FieldPreview.Changed(Field(), now));
    }

    [Test]
    public void NoEarlierBallIsNoChange()
    {
        Assert.IsFalse(FieldPreview.Changed(new List<Vector3>(), Field()), "the first ball, or a match just continued");
        Assert.IsFalse(FieldPreview.Changed(null, Field()));
    }

    [TestCase(false, false, false, true)]
    [TestCase(true, false, false, false)]
    [TestCase(false, true, false, false)]
    [TestCase(false, false, true, false)]
    public void OnlyAQuickPlayMatchIsAutosaved(bool career, bool local, bool theatre, bool kept) =>
        Assert.AreEqual(kept, QuickPlayAutosave.Keeps(career, local, theatre));
}
