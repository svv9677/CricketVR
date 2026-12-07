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
    public void TheArmWidensIntoTheReleaseAndLetsGoAfterItWithoutAJump()
    {
        Assert.AreEqual(0f, AnimatedBowler.ArmOutShare(0.3f));
        Assert.AreEqual(1f, AnimatedBowler.ArmOutShare(0.8333f), 1e-4f);
        Assert.AreEqual(0f, AnimatedBowler.ArmOutShare(1.4f), 1e-4f);
        for (float t = 0.3f; t < 1.4f; t += 0.01f)
            Assert.Less(Mathf.Abs(AnimatedBowler.ArmOutShare(t + 0.01f) - AnimatedBowler.ArmOutShare(t)), 0.06f);
    }
}
