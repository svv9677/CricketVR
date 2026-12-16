using NUnit.Framework;
using UnityEngine;

/// The stadium's dark boards, the dugout's seats and the bowling arm's widening.
public class BatterViewTests
{
    [Test]
    public void AWhiteBoardTurnsDarkAndItsInkStaysBright()
    {
        var ground = new Color(0.05f, 0.07f, 0.17f);
        Assert.AreEqual(ground, BoardsLookBuilder.OnDark(Color.white, ground));
        Color ink = BoardsLookBuilder.OnDark(new Color(0f, 0.39f, 0.19f), ground);
        Assert.Greater(ink.g, 0.6f);
        Assert.Less(ink.r, 0.2f);
    }

    [Test]
    public void TheBenchIsOutsideTheRopeAndClearOfTheSightscreen()
    {
        for (int i = 0; i < BattingSide.Count; i++)
        {
            Vector3 seat = Dugout.Seat(i, BattingSide.Count);
            Assert.Greater(new Vector2(seat.x, seat.z).magnitude, 56.64f);
            Assert.Greater(seat.z, SightScreenBuilder.Width * 0.5f + 5f);
        }
        Assert.Less((BattingSide.Count - 1) * Dugout.Spacing, Dugout.Width - 1f);
    }

    [Test]
    public void TheBowlingForearmNeverTwistsFarEnoughToFlip()
    {
        float most = 0f, stretch = 0f;
        foreach (Object o in UnityEditor.AssetDatabase.LoadAllAssetsAtPath(MocapBowlerImport.Folder + "HandAnderson.fbx"))
            if (o is AnimationClip clip && !clip.name.StartsWith("__"))
                foreach (var binding in UnityEditor.AnimationUtility.GetCurveBindings(clip))
                    foreach (Keyframe k in UnityEditor.AnimationUtility.GetEditorCurve(clip, binding).keys)
                    {
                        if (binding.propertyName == "Right Forearm Twist In-Out")
                            most = Mathf.Max(most, Mathf.Abs(k.value));
                        if (binding.propertyName == "Right Forearm Stretch")
                            stretch = Mathf.Max(stretch, k.value);
                    }
        Assert.Greater(most, 0.5f, "the curve was found");
        Assert.LessOrEqual(most, MocapTwistLimit.TwistMost);
        Assert.LessOrEqual(stretch, MocapTwistLimit.StretchMost);
    }

    [Test]
    public void TheArmWidensIntoTheReleaseAndLetsGoAfterItWithoutAJump()
    {
        Assert.AreEqual(0f, AnimatedBowler.ArmOutShare(0.3f));
        Assert.AreEqual(1f, AnimatedBowler.ArmOutShare(0.8333f), 1e-4f);
        Assert.AreEqual(0f, AnimatedBowler.ArmOutShare(1.4f), 1e-4f);
        for (float t = 0.3f; t < 1.4f; t += 0.01f)
            Assert.Less(Mathf.Abs(AnimatedBowler.ArmOutShare(t + 0.01f) - AnimatedBowler.ArmOutShare(t)), 0.06f);
    }
}

/// HandAnderson's arm after the release (AnimatedBowlerFollow).
public class FollowArmTests
{
    [Test]
    public void TheArmComesDownOneWaySlowingAndIsHandedBackLate()
    {
        float last = 0f, lastStep = float.MaxValue;
        for (int i = 1; i <= 12; i++)
        {
            float along = AnimatedBowler.FollowAlong(i * AnimatedBowler.FollowSweep / 12f);
            Assert.Greater(along, last, "never back");
            Assert.Less(along - last, lastStep, "always slowing");
            lastStep = along - last;
            last = along;
        }
        Assert.AreEqual(1f, last, 1e-4f);
        Assert.AreEqual(1f, AnimatedBowler.FollowShare(1f), "still held while the follow-through clip plays");
        Assert.AreEqual(0f, AnimatedBowler.FollowShare(2f), 1e-4f);
    }
}
