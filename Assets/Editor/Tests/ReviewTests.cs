using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>Reviews, ball tracking's reading of an LBW, and what the umpire can get wrong (Reviews.cs).</summary>
public class ReviewTests
{
    private const float Half = BallLedgerMath.StumpHalfWidth, R = BallFlight.Radius;

    private static LbwCase Plumb => new LbwCase { pitchLine = 0f, impactLine = 0f, lineAtStumps = 0f, heightAtStumps = 0.4f, playedAShot = true };

    [TearDown]
    public void Refill() => Reviews.NewInnings(0);

    [Test]
    public void TwoEachButOneInAShortMatch()
    {
        Assert.AreEqual(2, Reviews.For(0)); Assert.AreEqual(2, Reviews.For(20)); Assert.AreEqual(1, Reviews.For(1)); Assert.AreEqual(1, Reviews.For(2));
    }

    [Test]
    public void OnlyAReviewThatWasPlainlyWrongIsLost()
    {
        Reviews.NewInnings(5);
        Reviews.Used(eReviewSide.Batting, true, false);
        Reviews.Used(eReviewSide.Batting, false, true);
        Assert.AreEqual(2, Reviews.Left(eReviewSide.Batting));
        Reviews.Used(eReviewSide.Batting, false, false);
        Assert.AreEqual(1, Reviews.Left(eReviewSide.Batting));
        Assert.AreEqual(2, Reviews.Left(eReviewSide.Fielding), "the other side's are its own");
        for (int i = 0; i < 3; i++) Reviews.Used(eReviewSide.Batting, false, false);
        Assert.AreEqual("No reviews left", Reviews.LeftText(eReviewSide.Batting));
    }

    [Test]
    public void PlumbIsOutWhateverTheUmpireSaid()
    {
        BallTracking t = BallTracking.Read(Plumb);
        Assert.IsTrue(t.Out(true)); Assert.IsTrue(t.Out(false)); Assert.IsFalse(t.OnUmpiresCall);
    }

    [Test]
    public void ClippingStaysAsItWasGiven()
    {
        LbwCase c = Plumb;
        c.lineAtStumps = Half + R * 0.5f;
        BallTracking t = BallTracking.Read(c);
        Assert.AreEqual(eTracking.UmpiresCall, t.wickets);
        Assert.IsTrue(t.Out(true)); Assert.IsFalse(t.Out(false)); Assert.IsTrue(t.OnUmpiresCall);
    }

    [Test]
    public void OutsideLegOrMissingIsNeverOut()
    {
        LbwCase leg = Plumb; leg.pitchLine = -Half - 0.01f;
        LbwCase over = Plumb; over.heightAtStumps = BallLedgerMath.StumpHeight + 0.1f;
        Assert.IsFalse(BallTracking.Read(leg).Out(true)); Assert.AreEqual("Pitched outside leg", BallTracking.Read(leg).Because(false));
        Assert.IsFalse(BallTracking.Read(over).Out(true));
    }

    [Test]
    public void OutsideOffCountsOnlyWithoutAShot()
    {
        LbwCase c = Plumb; c.impactLine = Half + R + 0.05f;
        Assert.IsFalse(BallTracking.Read(c).Out(true));
        c.playedAShot = false;
        Assert.IsTrue(BallTracking.Read(c).Out(true));
    }

    [Test]
    public void AFullTossHasNoPitchToBeOutside()
    {
        LbwCase c = Plumb; c.pitchLine = float.NaN;
        Assert.IsTrue(BallTracking.Read(c).Out(true));
        Assert.IsTrue(float.IsNaN(UmpireEyes.See(c, () => 1f).pitchLine));
    }

    [Test]
    public void TheUmpireIsRightAboutThePlainOnesAndSometimesWrongAboutTheCloseOnes()
    {
        var rng = new System.Random(3);
        float Next() => (float)rng.NextDouble();
        LbwCase close = Plumb; close.lineAtStumps = Half + 0.01f;
        LbwRules.Verdict truth = UmpireEyes.Judge(close);
        int wrong = 0;
        for (int i = 0; i < 1000; i++)
        {
            Assert.AreEqual(LbwRules.Verdict.Out, UmpireEyes.Judge(UmpireEyes.See(Plumb, Next)));
            if (UmpireEyes.Judge(UmpireEyes.See(close, Next)) != truth) wrong++;
        }
        Assert.That(wrong, Is.InRange(50, 600));
    }

    [Test]
    public void ACaptainNeverAsksForOneThatWasNowhereNear()
    {
        Assert.IsFalse(Reviews.CaptainAsks(false, false, 0f));
        Assert.IsTrue(Reviews.CaptainAsks(true, true, 0.5f));
        Assert.IsFalse(Reviews.CaptainAsks(false, true, 0.5f));
    }

    [Test]
    public void ALineNeedsTwoPoints()
    {
        Assert.AreEqual(0, ReviewTrack.PointsShown(20, 0f)); Assert.AreEqual(0, ReviewTrack.PointsShown(20, 0.05f));
        Assert.AreEqual(10, ReviewTrack.PointsShown(20, 0.5f)); Assert.AreEqual(20, ReviewTrack.PointsShown(20, 3f));
        Assert.AreEqual(0, ReviewTrack.PointsShown(0, 1f));
    }

    [Test]
    public void TheWordsAreNoSmallerThroughALongLens()
    {
        float Height(float fov) => ReplayOverlay.PlaneFor(0.35f, fov) * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
        Assert.AreEqual(0.35f, ReplayOverlay.PlaneFor(0.35f, 22f));
        Assert.That(Height(4.2f), Is.EqualTo(Height(ReplayOverlay.NarrowestDrawn)).Within(1e-5f));
        Assert.Less(ReplayOverlay.PlaneFor(0.35f, 4.2f), 1f, "still in front of everything filmed");
    }

    [Test]
    public void ARunnerNeverRisesOutOfTheGroundInTheReplay()
    {
        Vector3 away = new Vector3(2f, -100f, 1f), here = new Vector3(3f, 0f, 1f), next = new Vector3(4f, 0f, 1f);
        Assert.AreEqual(away, ReplayActors.Blend(away, here, 0.4f)); Assert.AreEqual(here, ReplayActors.Blend(away, here, 0.6f));
        Assert.AreEqual(3.5f, ReplayActors.Blend(here, next, 0.5f).x, 1e-4f);
    }

    [Test]
    public void TheReviewObjectsAreInTheMatchPrefab()
    {
        var main = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Scene/Main.prefab");
        var replay = main.GetComponentInChildren<CameraReplay>(true);
        var missing = new List<string>();
        void Check(Object owner, params string[] fields)
        {
            Assert.IsNotNull(owner);
            var so = new UnityEditor.SerializedObject(owner);
            foreach (string f in fields)
                if (so.FindProperty(f).objectReferenceValue == null)
                    missing.Add($"{owner.GetType().Name}.{f}");
        }
        Check(replay, "track", "overlay");
        Check(main.GetComponentInChildren<ReviewTrack>(true), "path", "ahead", "hit");
        Check(replay.GetComponentInChildren<ReplayOverlay>(true), "tag", "tracking");
        Assert.IsEmpty(missing);
    }
}
