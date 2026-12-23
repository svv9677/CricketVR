using System.IO;
using CricketVR.LocalMatch;
using NUnit.Framework;
using UnityEngine;

/// The people who share the headset (FamilyProfiles): each keeps his own grip, height, bat and pace,
/// a Local Match changes person with the batter, and the short formats. The player's own settings
/// and profiles are put back after each test.
public class FamilyTests
{
    private string path;
    private eBattingStyle hand;
    private eDifficulty bat;
    private int controller;
    private bool autoRun;
    private float height;
    private SavedGrip left, right;
    private eMatchFormat format;
    private eRunCamera runCamera;
    private bool vignette;

    [SetUp]
    public void SetUp()
    {
        hand = GameSettings.BattingStyle; bat = GameSettings.Difficulty; controller = GameSettings.BatController;
        autoRun = GameSettings.AutoRun; height = GameSettings.CameraHeight; format = MatchFormat.Current;
        runCamera = GameSettings.RunCamera; vignette = GameSettings.Vignette;
        left = BatGripCalibration.Saved(true); right = BatGripCalibration.Saved(false);
        path = Path.Combine(Application.temporaryCachePath, "family-test.json");
        Clean();
        FamilyProfiles.UseFileForTests(path);
        LocalBatters.Clear();
        GameSettings.BattingStyle = eBattingStyle.RightHanded;
        GameSettings.Difficulty = eDifficulty.Hard;
        GameSettings.CameraHeight = 0.1f;
        BatGripCalibration.PutSaved(true, null);
        BatGripCalibration.PutSaved(false, new SavedGrip { saved = true, position = new Vector3(1f, 2f, 3f), euler = new Vector3(10f, 0f, 0f), scale = 0.6f });
    }

    [TearDown]
    public void TearDown()
    {
        LocalBatters.Clear();
        FamilyProfiles.UseFileForTests(null);
        Clean();
        BatGripCalibration.PutSaved(true, left); BatGripCalibration.PutSaved(false, right);
        GameSettings.BatController = controller; GameSettings.AutoRun = autoRun; GameSettings.CameraHeight = height;
        GameSettings.Difficulty = bat; GameSettings.BattingStyle = hand; MatchFormat.Current = format;
        GameSettings.RunCamera = runCamera; GameSettings.Vignette = vignette;
    }

    [Test]
    public void EachKeepsHisOwnViewWhileRunning()
    {
        GameSettings.RunCamera = eRunCamera.Glide; GameSettings.Vignette = true;
        int other = FamilyProfiles.Add("Asha");
        FamilyProfiles.Select(other);
        Assert.IsTrue(GameSettings.Vignette, "on for somebody new");
        GameSettings.RunCamera = eRunCamera.Stay; GameSettings.Vignette = false;
        FamilyProfiles.Select(0);
        Assert.AreEqual(eRunCamera.Glide, GameSettings.RunCamera); Assert.IsTrue(GameSettings.Vignette);
        FamilyProfiles.Select(other);
        Assert.AreEqual(eRunCamera.Stay, GameSettings.RunCamera); Assert.IsFalse(GameSettings.Vignette);
    }

    private void Clean()
    {
        foreach (string p in new[] { path, path + ".tmp", path + ".bad" })
            if (File.Exists(p)) File.Delete(p);
    }

    private static int AddChild(string name = "Asha")
    {
        int i = FamilyProfiles.Add(name);
        FamilyMember m = FamilyProfiles.Get(i);
        m.hand = (int)eBattingStyle.LeftHanded; m.bat = (int)eDifficulty.Easy; m.pace = (int)eFacedPace.Gentle; m.height = -0.2f; m.autoRun = true;
        FamilyProfiles.Edited(m);
        return i;
    }

    [Test]
    public void TheFirstPersonIsWhoeverWasPlaying()
    {
        Assert.AreEqual(1, FamilyProfiles.Count);
        FamilyMember m = FamilyProfiles.Current;
        Assert.AreEqual((int)eDifficulty.Hard, m.bat);
        Assert.AreEqual(0.1f, m.height, 1e-4f);
        Assert.IsTrue(m.right.saved);
        Assert.AreEqual(new Vector3(1f, 2f, 3f), m.right.position);
        Assert.IsFalse(m.left.saved);
        Assert.AreEqual(eFacedPace.Normal, m.Pace, "nothing changes until he says so");
    }

    [Test]
    public void ChoosingSomebodySwapsEverythingAndBack()
    {
        int child = AddChild();
        Assert.AreEqual(eDifficulty.Hard, GameSettings.Difficulty, "editing somebody else changes nothing now");
        FamilyProfiles.Select(child);
        Assert.AreEqual(eDifficulty.Easy, GameSettings.Difficulty);
        Assert.AreEqual(eBattingStyle.LeftHanded, GameSettings.BattingStyle);
        Assert.AreEqual(-0.2f, GameSettings.CameraHeight, 1e-4f);
        Assert.IsTrue(GameSettings.AutoRun);
        Assert.IsFalse(BatGripCalibration.Saved(false).saved, "no grip of his own yet: the game's, not the last batter's");

        // He calibrates and sets his height in play; it is his, and the first person's is untouched.
        BatGripCalibration.PutSaved(false, new SavedGrip { saved = true, position = Vector3.up, scale = 0.5f });
        GameSettings.CameraHeight = -0.3f;
        FamilyProfiles.Select(0);
        Assert.AreEqual(new Vector3(1f, 2f, 3f), BatGripCalibration.Saved(false).position);
        Assert.AreEqual(0.6f, BatGripCalibration.Saved(false).scale, 1e-4f);
        Assert.AreEqual(eDifficulty.Hard, GameSettings.Difficulty);
        Assert.AreEqual(0.1f, GameSettings.CameraHeight, 1e-4f);

        FamilyProfiles.UseFileForTests(path);   // the game closed and opened again
        Assert.AreEqual(2, FamilyProfiles.Count);
        FamilyProfiles.Select(child);
        Assert.AreEqual(Vector3.up, BatGripCalibration.Saved(false).position);
        Assert.AreEqual(-0.3f, GameSettings.CameraHeight, 1e-4f);
    }

    [Test]
    public void DeletingKeepsTheRightPersonBatting()
    {
        int child = AddChild();
        FamilyProfiles.Select(child);
        Assert.IsTrue(FamilyProfiles.Remove(0));
        Assert.AreEqual("Asha", FamilyProfiles.Current.name);
        Assert.IsFalse(FamilyProfiles.Remove(0), "the last one stays");
        AddChild("Dev");
        Assert.IsTrue(FamilyProfiles.Remove(0));
        Assert.AreEqual("Dev", FamilyProfiles.Current.name);
        while (!FamilyProfiles.IsFull) FamilyProfiles.Add("Someone");
        Assert.AreEqual(-1, FamilyProfiles.Add("One more"));
    }

    [Test]
    public void AnUnreadableFileIsPutAsideNotLost()
    {
        File.WriteAllText(path, "{ not json");
        UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("could not read the profiles"));
        Assert.AreEqual(1, FamilyProfiles.Count);
        Assert.AreEqual("{ not json", File.ReadAllText(path + ".bad"));
    }

    [Test]
    public void NamesMustBeRealAndDifferent()
    {
        int child = AddChild();
        Assert.IsNotNull(FamilyNameScreen.Problem("A", -1));
        Assert.IsNotNull(FamilyNameScreen.Problem("asha", -1), "taken");
        Assert.IsNull(FamilyNameScreen.Problem("Asha", child), "his own");
        Assert.IsNull(FamilyNameScreen.Problem("Dev", -1));
        Assert.AreEqual(-1, FamilyProfiles.IndexOf("Player 1"), "the laptop's own names are nobody's");
    }

    [Test]
    public void AnotherPersonsQuickPlayMatchLeavesTheBatAlone()
    {
        QuickPlaySetup was = QuickPlaySetup.FromCurrent();
        new QuickPlaySetup { difficulty = (int)eDifficulty.Medium, hand = (int)eBattingStyle.LeftHanded }.Apply();
        Assert.AreEqual(eDifficulty.Hard, GameSettings.Difficulty);
        Assert.AreEqual(eBattingStyle.RightHanded, GameSettings.BattingStyle);
        was.Apply();
    }

    // ---- Local Match ------------------------------------------------------------------------

    [Test]
    public void TheHeadsetChangesPersonWithTheBatter()
    {
        AddChild();
        LocalBatters.Pick("Dad", false);
        Assert.AreEqual(0, FamilyProfiles.CurrentIndex, "joining: whoever was chosen");
        LocalBatters.Pick("Kid", true);
        Assert.AreEqual(1, FamilyProfiles.CurrentIndex, "two people: the other one");
        LocalBatters.Pick("Dad", true);
        Assert.AreEqual(0, FamilyProfiles.CurrentIndex, "remembered, for a Super Over or a rematch");
        LocalBatters.Pick("ASHA", false);
        Assert.AreEqual(1, FamilyProfiles.CurrentIndex, "by name");
    }

    [Test]
    public void WithMorePeopleAStrangerIsLeftToTheButton()
    {
        AddChild();
        AddChild("Dev");
        LocalBatters.Pick("Dad", false);
        LocalBatters.Pick("Kid", true);
        Assert.AreEqual(0, FamilyProfiles.CurrentIndex);
        FamilyProfiles.SelectNext();
        FamilyProfiles.SelectNext();
        LocalBatters.Confirm("Kid");
        LocalBatters.Pick("Dad", true);
        Assert.AreEqual(0, FamilyProfiles.CurrentIndex);
        LocalBatters.Pick("Kid", true);
        Assert.AreEqual("Dev", FamilyProfiles.Current.name);
    }

    // ---- The pace faced ---------------------------------------------------------------------

    [Test]
    public void AGentleBallStillReachesTheKeeper()
    {
        // The slowest a quick is: Easy bowling and a gentle pace; and a Local Match's, faster.
        foreach (var (level, local) in new[] { (BowlingLevels.Easy, false), (BowlingLevels.Easy, true), (BowlingLevels.Medium, false), (BowlingLevels.Hard, false) })
            foreach (var (type, usual, cfg) in new[] { (eSwingType.Pace, Constants.KeeperPositionFast.x, Constants.paceCfg),
                                                       (eSwingType.InSwing, Constants.KeeperPositionMedium.x, Constants.inSwingCfg) })
            {
                float kph = 0.5f * (cfg[0] + cfg[1]) * Constants.KmhPerSpeedUnit * BowlingLevels.Speed(level, type, local) * FacedPace.GentleSpeed;
                float keeper = FacedPace.KeeperX(eFacedPace.Gentle, type, BowlingLevels.KeeperX(level, type, local, usual));
                foreach (float d in new[] { 3f, 5.5f, 8f, 10.5f })
                {
                    BallDelivery.Solution s = BallDelivery.Solve(BallDelivery.NominalRelease, BallDelivery.BatsmanStumpsX - d,
                                                                 kph / 3.6f, 0.2f, BallFlight.DeliveryEffects.None);
                    Assert.AreEqual(BallDelivery.BatsmanStumpsX - d, s.pitchX, 0.1f, s.ToString());
                    var flight = new System.Collections.Generic.List<BallFlight.Sample>();
                    BallFlight.Simulate(s.releasePosition, s.releaseVelocity, BallFlight.DeliveryEffects.None, 3f, flight);
                    float at = flight.Find(p => p.position.x >= keeper).position.y;
                    Assert.That(at, Is.InRange(0.15f, 1.7f), $"{type} at {kph:F0} km/h, {d} m from the stumps, reaches him at {at:F2} m");
                }
            }
        Assert.AreEqual(5f, FacedPace.KeeperX(eFacedPace.Normal, eSwingType.Pace, 5f));
        Assert.AreEqual(5f, FacedPace.KeeperX(eFacedPace.Gentle, eSwingType.OffSpin, 5f), "up to the spinners already");
    }

    // ---- Short formats ----------------------------------------------------------------------

    [Test]
    public void TheShortFormatsAreTheirLengths()
    {
        Assert.AreEqual(1, MatchFormat.OversOf(eMatchFormat.One));
        Assert.AreEqual(2, MatchFormat.OversOf(eMatchFormat.Two));
        Assert.AreEqual(1, MatchFormat.OversOf(eMatchFormat.LastOver));
        Assert.AreEqual("1 over", MatchFormat.Label(eMatchFormat.One));
        Assert.AreEqual(4, (int)eMatchFormat.Test, "saved by number: the old ones keep theirs");
        MatchFormat.Current = eMatchFormat.LastOver;
        Assert.AreEqual(eMatchFormat.LastOver, MatchFormat.Current);
        Assert.AreEqual(1, GameSettings.Overs);
        Assert.IsTrue(MatchFormat.Chasing);
        Assert.AreEqual((int)eMatchType.Chase, QuickPlaySetup.FromCurrent().type);
        Assert.AreEqual("Continue last over", QuickPlayScreen.ShortLabel(eMatchFormat.LastOver, true));
        var rng = new System.Random(3);
        foreach (eBowlingLevel l in new[] { eBowlingLevel.Easy, eBowlingLevel.Medium, eBowlingLevel.Hard, eBowlingLevel.Pro })
            for (int i = 0; i < 50; i++)
                Assert.That(LastOver.Target(l, rng), Is.InRange(7, 17));
    }

    private static LocalMatchStateMachine PlayLastOver(int runs1, int balls1, int runs2, int balls2)
    {
        var m = new LocalMatchStateMachine(new LocalMatchConfig { player1 = "Dad", player2 = "Asha", overs = 1, lastOverTarget = 12 });
        m.BeginInnings();
        Assert.AreEqual(12, m.State.target, "the first batter chases too");
        Assert.IsTrue(m.UpdateScoreAndCheckEnd(runs1, 0, balls1 / 6, balls1 % 6, 0, 0));
        Assert.AreEqual((int)eLocalPhase.InningsBreak, m.State.phase);
        Assert.AreEqual(12, m.State.target, "the same for both");
        m.BeginInnings();
        Assert.IsTrue(m.UpdateScoreAndCheckEnd(runs2, 0, balls2 / 6, balls2 % 6, 0, 0));
        return m;
    }

    [Test]
    public void TheLastOverIsTheSameChaseForBoth()
    {
        Assert.AreEqual("Dad", PlayLastOver(12, 5, 9, 6).State.winnerName, "there, and not");
        Assert.AreEqual("Asha", PlayLastOver(8, 6, 13, 6).State.winnerName);
        Assert.AreEqual("Asha", PlayLastOver(14, 5, 12, 4).State.winnerName, "both there: fewer balls");
        Assert.AreEqual("Dad", PlayLastOver(9, 6, 7, 6).State.winnerName, "neither: more runs");
        LocalMatchStateMachine tie = PlayLastOver(9, 6, 9, 6);
        Assert.AreEqual((int)eLocalPhase.SuperOverBreak, tie.State.phase);
        tie.StartSuperOver();
        Assert.AreEqual(0, tie.State.target);
    }
}
