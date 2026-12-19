using NUnit.Framework;

/// Open practice in the nets (OpenNets): what the Bowling page offers and how each choice applies.
public class OpenNetsTests
{
    [TearDown]
    public void TearDown() => OpenNets.Reset();

    /// His draw, his own, then every clip in the Mocap folder, Malinga's included.
    [Test]
    public void ActionsAreTheDrawHisOwnAndEveryClip()
    {
        MocapDelivery.Reload();
        var list = OpenNets.Actions();
        Assert.AreEqual("", list[0]);
        Assert.AreEqual(OpenNets.OwnAction, list[1]);
        CollectionAssert.Contains(list, "MocapMalinga");
        CollectionAssert.Contains(list, "HandAnderson");
        CollectionAssert.AllItemsAreUnique(list);
    }

    /// No two choices read the same: the captured MocapAnderson and the hand-made HandAnderson both exist.
    [Test]
    public void EveryActionReadsDifferently()
    {
        MocapDelivery.Reload();
        var labels = OpenNets.Actions().ConvertAll(OpenNets.ActionLabel);
        CollectionAssert.AllItemsAreUnique(labels);
    }

    [Test]
    public void ClipsReadAsTheBowlersName()
    {
        Assert.AreEqual("Malinga", OpenNets.ClipLabel("MocapMalinga"));
        Assert.AreEqual("Anderson (hand-made)", OpenNets.ClipLabel("HandAnderson"));
        Assert.AreEqual("Anderson", OpenNets.ClipLabel("MocapAnderson"));
        Assert.AreEqual("Steyn", OpenNets.ClipLabel("Steyn"));
        Assert.AreEqual("As in a match", OpenNets.ActionLabel(""));
        Assert.AreEqual("His own", OpenNets.ActionLabel(OpenNets.OwnAction));
    }

    /// Each kind's own balls: the stock ball first (the mystery spinner has none), then his variations.
    [Test]
    public void EachKindOffersItsOwnRepertoire()
    {
        var fast = OpenNets.Repertoire(eBowlerKind.Fast);
        Assert.AreEqual(eDelivery.Stock, fast[0]);
        CollectionAssert.IsSupersetOf(fast, new[] { eDelivery.InSwinger, eDelivery.OutSwinger, eDelivery.OffCutter,
                                                    eDelivery.LegCutter, eDelivery.SlowerBall });
        Assert.AreEqual(eDelivery.OffBreak, OpenNets.Repertoire(eBowlerKind.OffSpin)[0]);
        Assert.AreEqual(eDelivery.LegBreak, OpenNets.Repertoire(eBowlerKind.LegSpin)[0]);
        CollectionAssert.DoesNotContain(OpenNets.Repertoire(eBowlerKind.Mystery), eDelivery.Stock);
        Assert.IsNull(OpenNets.DeliveryChoices(eBowlerKind.Medium)[0], "his own mix comes first");
    }

    /// A ball he does not bowl (a googly chosen while a quick is on) leaves him to his own mix.
    [Test]
    public void ABallNotHisLeavesHimToHisOwnMix()
    {
        OpenNets.Delivery = eDelivery.Googly;
        Assert.IsNull(OpenNets.DeliveryFor(eBowlerKind.Fast));
        Assert.AreEqual(eDelivery.Googly, OpenNets.DeliveryFor(eBowlerKind.LegSpin));
        OpenNets.Delivery = eDelivery.OffCutter;
        Assert.AreEqual(eDelivery.OffCutter, OpenNets.DeliveryFor(eBowlerKind.Medium));
    }

    [Test]
    public void WicketOverRoundOrEitherBallToBall()
    {
        OpenNets.Wicket = OpenNets.eWicket.Over;
        Assert.IsFalse(OpenNets.RoundNext(() => 0f));
        OpenNets.Wicket = OpenNets.eWicket.Round;
        Assert.IsTrue(OpenNets.RoundNext(() => 0.99f));
        OpenNets.Wicket = OpenNets.eWicket.Either;
        Assert.IsTrue(OpenNets.RoundNext(() => 0.2f));
        Assert.IsFalse(OpenNets.RoundNext(() => 0.8f));
    }

    [Test]
    public void SteppingWrapsAtBothEnds()
    {
        Assert.AreEqual(0, OpenNets.Step(3, 1, 4));
        Assert.AreEqual(3, OpenNets.Step(0, -1, 4));
        Assert.AreEqual(2, OpenNets.Step(1, 1, 4));
        Assert.AreEqual(0, OpenNets.Step(0, 1, 0));
    }

    /// Outside the Nets scene (the editor here, a match, the menus) none of it applies.
    [Test]
    public void NotActiveOutsideTheNets()
    {
        Assert.IsFalse(OpenNets.Active);
        Assert.AreEqual(eNetsMode.Free, NetsSession.Mode);
    }
}
