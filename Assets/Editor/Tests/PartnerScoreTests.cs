using NUnit.Framework;

/// <summary>
/// PartnerScore: a watched partner's ball scores as his drawn outcome wherever the picture allows,
/// so watching him scores like simulating him (2026-11-06).
/// </summary>
public class PartnerScoreTests
{
    [TearDown]
    public void CleanUp() => PartnerScore.Disarm();

    [Test]
    public void NotArmedTheGameDecides()
    {
        PartnerScore.Disarm();
        Assert.IsFalse(PartnerScore.MeantToBeOut);
        Assert.AreEqual(0, PartnerScore.Missed());
    }

    [Test]
    public void AWicketHeMeantIsAWicket()
    {
        PartnerScore.Arm(CareerSim.Wicket);
        Assert.IsTrue(PartnerScore.MeantToBeOut, "fielded: a good throw");
        Assert.AreEqual(-1, PartnerScore.Missed());
        Assert.AreEqual("c wk", PartnerScore.LastHow);
    }

    [Test]
    public void ThroughToTheKeeperIsADotUnlessHeMeantToGo()
    {
        foreach (int intent in new[] { 0, 1, 2, 4, 6 })
        {
            PartnerScore.Arm(intent);
            Assert.AreEqual(0, PartnerScore.Missed(), intent.ToString());
        }
    }

    [Test]
    public void AWideIsTheUmpires()
    {
        PartnerScore.Arm(PartnerIntent.LeaveWide);
        Assert.IsFalse(PartnerScore.MeantToBeOut);
        Assert.AreEqual(0, PartnerScore.Missed());
    }
}
