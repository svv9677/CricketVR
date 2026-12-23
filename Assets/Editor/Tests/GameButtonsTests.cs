using NUnit.Framework;

/// Menus and the grip calibration keep the buttons to themselves (GameButtons).
public class GameButtonsTests
{
    private static readonly XRButton[] Game =
        { XRButton.A, XRButton.X, XRButton.Y, XRButton.LeftTrigger, XRButton.RightTrigger };

    [Test]
    public void AnOpenMenu_KeepsThePressesFromTheGame()
    {
        foreach (XRButton b in Game)
            Assert.IsTrue(GameButtons.Blocked(b, true, 100, 99), b.ToString());
    }

    [Test]
    public void ThePressThatClosedIt_DoesNothingElseThatFrame()
    {
        foreach (XRButton b in Game)
        {
            Assert.IsTrue(GameButtons.Blocked(b, false, 100, 100), b.ToString());
            Assert.IsFalse(GameButtons.Blocked(b, false, 101, 100), b + " works again the frame after");
        }
    }

    [Test]
    public void BAndMenu_AlwaysGetThrough_SoAMenuCanBeClosed()
    {
        Assert.IsFalse(GameButtons.Blocked(XRButton.B, true, 100, 100));
        Assert.IsFalse(GameButtons.Blocked(XRButton.Menu, true, 100, 100));
    }
}
