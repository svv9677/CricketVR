using NUnit.Framework;

public class AppVersionTests
{
    [TestCase("0.20.4.1", "0.20.4.2")]
    [TestCase("0.20.4.9", "0.20.4.10")]
    [TestCase("1.0", "1.1")]
    [TestCase("3", "4")]
    [TestCase("1.0-beta", "1.0-beta.1")]
    [TestCase("", "0.0.1")]
    [TestCase(null, "0.0.1")]
    public void EachBuildIsTheNextOne(string now, string next) => Assert.AreEqual(next, AppVersion.Next(now));
}
