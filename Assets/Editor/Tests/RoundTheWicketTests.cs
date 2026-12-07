using NUnit.Framework;
using UnityEngine;

/// Round the wicket (AnimatedBowlerRound): the other side of the stumps, a nearly straight run.
public class RoundTheWicketTests
{
    private const float ReturnCrease = 1.32f;

    private static AFInfo Over(int action, bool leftArm) =>
        new AFInfo(new Vector3(-15f, 0f, leftArm ? -2.3f : 2.3f), new Vector3(0f, 90f, 0f), action, 4.5f, 1, 3);

    [TearDown]
    public void Reset() => EndPose.SetBowlerArm(false);

    [Test]
    public void EachArmGoesToTheOtherSideOfTheStumps()
    {
        foreach (int action in new[] { 2, 3, 4 })
        {
            Assert.Less(AnimatedBowler.RoundMark(Over(action, false), false, false).startPos.z, 0f, "right-arm: -z");
            Assert.Greater(AnimatedBowler.RoundMark(Over(action, true), true, false).startPos.z, 0f, "left-arm: +z");
        }
        Assert.Less(AnimatedBowler.RoundEnd(false, 2, false).z, 0f);
        Assert.Greater(AnimatedBowler.RoundEnd(true, 2, false).z, 0f);
    }

    [Test]
    public void TheRunIsNearlyStraightAndStartsAsFarBackAsOver()
    {
        foreach (bool left in new[] { false, true })
        {
            AFInfo over = Over(2, left), round = AnimatedBowler.RoundMark(over, left, false);
            Vector3 run = AnimatedBowler.RoundEnd(left, 2, false) - round.startPos;
            Assert.AreEqual(over.startPos.x, round.startPos.x, 0.2f);
            Assert.Less(Mathf.Abs(Mathf.Atan2(run.z, run.x)) * Mathf.Rad2Deg, 2f);
        }
    }

    [Test]
    public void HeLetsGoBetweenTheStumpsAndTheReturnCrease()
    {
        foreach (int action in new[] { 2, 3, 4 })
            foreach (bool captured in new[] { false, true })
            {
                Assert.Greater(AnimatedBowler.RoundReleaseZ(action, captured), 0.6f);
                Assert.Less(AnimatedBowler.RoundReleaseZ(action, captured), ReturnCrease - 0.3f);
            }
    }

    [Test]
    public void NoRunPassesTheUmpireWithinHalfAMetre()
    {
        foreach (int action in new[] { 2, 3, 4 })
            foreach (bool left in new[] { false, true })
                Assert.Greater(Mathf.Abs(AnimatedBowler.RoundMark(Over(action, left), left, false).startPos.z), 0.5f);
    }

    [Test]
    public void ARightArmersClipDriftIsTurnedOutOfHisRun()
    {
        foreach (int action in new[] { 2, 3, 4 })
        {
            float yaw = AnimatedBowler.RoundMark(Over(action, false), false, false).startRot.y;
            // The clip's drift, carried on his new facing, comes out at RoundAngle toward the stumps (+z).
            float heading = 90f - yaw + AnimatedBowler.RunAngle(action, false);
            Assert.AreEqual(AnimatedBowler.RoundAngle, heading, 1e-3f);
        }
        Assert.AreEqual(90f, AnimatedBowler.RoundMark(Over(2, true), true, false).startRot.y, "a left-armer is steered");
    }
}
