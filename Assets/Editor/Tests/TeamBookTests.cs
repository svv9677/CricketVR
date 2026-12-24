using System.Collections.Generic;
using System.Linq;
using CricketVR.LocalMatch;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>The real sides (TeamBook): every squad complete and playable, and who is who in a match (MatchSides).</summary>
public class TeamBookTests
{
    public static IEnumerable<string> Ids => TeamBook.All.Select(t => t.id);

    [Test]
    public void TenIplTeamsAndTwelveNations()
    {
        Assert.AreEqual(10, TeamBook.Of(eTeamSet.IPL).Count);
        Assert.AreEqual(12, TeamBook.Of(eTeamSet.International).Count);
        Assert.AreEqual(22, Ids.Distinct().Count());
        Assert.AreEqual(eTeamSet.IPL, TeamBook.Find(TeamBook.DefaultYours).set);
        Assert.AreEqual(eTeamSet.IPL, TeamBook.Find(TeamBook.DefaultTheirs).set);
        Assert.IsNull(TeamBook.Find(""));
        Assert.IsNull(TeamBook.Find(null));
    }

    [TestCaseSource(nameof(Ids))]
    public void ASquadIsSixteenWithAnElevenThatCanPlay(string id)
    {
        SquadTeam t = TeamBook.Find(id);
        Assert.AreEqual(TeamBook.SquadSize, t.squad.Length);
        Assert.AreEqual(16, t.squad.Select(p => p.name).Distinct().Count());
        List<SidePlayer> eleven = t.Eleven();
        Assert.AreEqual(11, eleven.Count);
        Assert.AreEqual(1, t.squad.Count(p => p.captain));
        Assert.IsTrue(eleven.Any(p => p.captain), "the captain plays");
        Assert.IsTrue(eleven.Any(p => p.role == ePlayerRole.Keeper), "a keeper plays");
        if (t.set == eTeamSet.IPL)
            Assert.LessOrEqual(eleven.Count(p => p.overseas), 4);
        foreach (SidePlayer p in t.squad)
            if (p.Specialist) Assert.IsTrue(p.bowls.HasValue, p.name);
    }

    [TestCaseSource(nameof(Ids))]
    public void AnAttackCanBowlTheOversAndFitsTheLaptopsButtons(string id)
    {
        List<SidePlayer> attack = TeamBook.Find(id).Attack();
        Assert.GreaterOrEqual(attack.Count, SquadTeam.LeastBowlers);
        Assert.LessOrEqual(attack.Count, SquadTeam.MostBowlers);
        Assert.AreEqual(attack.Count, attack.Distinct().Count());
        Assert.IsTrue(attack.All(p => p.bowls.HasValue && p.plays));
        Assert.IsTrue(attack.Any(p => p.role == ePlayerRole.Pace));
        Assert.IsTrue(attack.Any(p => p.bowls != eBowlerKind.Fast && p.bowls != eBowlerKind.Medium), "a spinner");
        // The bowlers before those who only help out.
        Assert.IsTrue(attack[0].Specialist && !SquadTeam.PartTime(attack[0]));
    }

    [Test]
    public void ALineIsReadAsItIsWritten()
    {
        SidePlayer noor = TeamBook.Find("csk").squad.First(p => p.name == "Noor Ahmad");
        Assert.IsTrue(noor.overseas && noor.plays && noor.leftArm && !noor.leftHanded);
        Assert.AreEqual(eBowlerKind.LegSpin, noor.bowls);
        Assert.AreEqual("right-hand · bowler · left-arm wrist spin", noor.Traits);
        SidePlayer stokes = TeamBook.Find("kkr").squad.First(p => p.captain);
        Assert.AreEqual("Ben Stokes", stokes.name);
        Assert.IsTrue(stokes.leftHanded && !stokes.leftArm);
    }

    [Test]
    public void NoTwoSidesAreHardToTellApart()
    {
        foreach (SquadTeam a in TeamBook.All)
            foreach (SquadTeam b in TeamBook.All)
            {
                if (a == b) continue;
                Color worn = MatchSides.Changes(a, b) ? b.trim : b.shirt;
                Assert.GreaterOrEqual(MatchSides.Apart(a.shirt, worn), 0.3f, $"{a.name} batting, {b.name} in the field");
            }
    }

    [Test]
    public void WhoBatsSaysWhichSideIsWhich()
    {
        var config = new LocalMatchConfig { player1 = "Tarun", player2 = "Rao", team1 = "csk", team2 = "mi", player1BatsFirst = false };
        Assert.IsTrue(MatchSides.Of(config, null, out SquadTeam batting, out SquadTeam bowling));
        Assert.AreEqual("mi", batting.id);
        Assert.AreEqual("csk", bowling.id);
        Assert.IsTrue(MatchSides.Of(config, new LocalMatchState { battingPlayer = "Tarun" }, out batting, out bowling));
        Assert.AreEqual("csk", batting.id);
        Assert.IsFalse(MatchSides.Of(new LocalMatchConfig(), null, out _, out _), "a page from before there were teams");
    }

    [Test]
    public void TheKitsAreMadeInTheTeamsColours()
    {
        TeamKits kits = Resources.Load<TeamKits>(TeamKits.Resource);
        Assert.IsNotNull(kits, "Tools > CricketVR > Build Team Kits");
        for (int i = 0; i < TeamBook.All.Count; i++)
        {
            SquadTeam t = TeamBook.All[i];
            Assert.Greater(Share(kits.shirts[i], t.shirt), 0.4f, t.name + " shirt: build the kits again");
            Assert.Greater(Share(kits.trousers[i], t.trousers), 0.4f, t.name + " trousers");
            Assert.Less(MatchSides.Apart(t.trim, kits.helmets[i].GetColor("_BaseColor")), 0.01f, t.name);
            Assert.Greater(Share(kits.changeShirts[i], t.trim), 0.4f, t.name + " change shirt");
        }
    }

    /// How much of a kit's picture is this colour, in light or in a fold.
    private static float Share(Material kit, Color colour)
    {
        var picture = new Texture2D(2, 2);
        picture.LoadImage(System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(kit.GetTexture("_BaseMap"))));
        Color32[] px = picture.GetPixels32();
        Object.DestroyImmediate(picture);
        var want = new Vector3(colour.r, colour.g, colour.b);
        int seen = 0, like = 0;
        for (int i = 0; i < px.Length; i += 13, seen++)
        {
            var p = new Vector3(px[i].r, px[i].g, px[i].b) / 255f;
            float light = Vector3.Dot(p, want) / want.sqrMagnitude;
            if (light > 0.5f && light < 1.15f && (p - light * want).magnitude < 0.08f)
                like++;
        }
        return like / (float)seen;
    }

    [Test]
    public void TheRowGoesRound()
    {
        Assert.AreEqual(9, TeamCarousel.Wrap(-1, 10));
        Assert.AreEqual(0, TeamCarousel.Wrap(10, 10));
        Assert.AreEqual(1, TeamCarousel.Steps(-100f, 118f), "dragged to the left: the next");
        Assert.AreEqual(0, TeamCarousel.Steps(40f, 118f));
        Assert.AreEqual(-1, TeamCarousel.Steps(90f, 118f));
    }

    [Test]
    public void ASavedMatchFromBeforeTeamsKeepsItsOwnNames()
    {
        string yours = MatchSetup.YourTeam, theirs = MatchSetup.TheirTeam;
        try
        {
            var old = JsonUtility.FromJson<QuickPlaySetup>("{\"venue\":0}");
            Assert.AreEqual("", old.yours);
            StringAssert.StartsWith("Medium", new QuickPlaySetup().Summary.Substring(new QuickPlaySetup().Summary.IndexOf("Medium")));
            old.Apply();
            Assert.AreEqual("", MatchSetup.YourTeam);
            MatchSetup.NeedTeams();
            Assert.AreEqual(TeamBook.DefaultYours, MatchSetup.YourTeam);
            Assert.AreEqual(TeamBook.DefaultTheirs, MatchSetup.TheirTeam);
            StringAssert.StartsWith("CSK v MI", QuickPlaySetup.FromCurrent().Summary);
        }
        finally
        {
            MatchSetup.YourTeam = yours;
            MatchSetup.TheirTeam = theirs;
        }
    }
}
