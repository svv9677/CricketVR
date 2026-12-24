using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// <summary>SkinTones: a side is a mix, a name keeps its tone, and there is a material for each.</summary>
public class SkinTonesTests
{
    [Test]
    public void EveryToneTurnsUpAboutAsOften()
    {
        int tones = Appearance.SkinTones.Length;
        var got = new int[tones];
        int n = 0;
        foreach (SquadTeam t in TeamBook.All)
            foreach (SidePlayer p in t.squad)
            {
                got[SkinTones.Of(p.name)]++;
                n++;
            }
        foreach (int g in got)
            Assert.That(g, Is.InRange(n / tones / 2, n / tones * 2), string.Join(",", got));
    }

    [Test]
    public void EverySideIsAMix()
    {
        foreach (SquadTeam t in TeamBook.All)
        {
            Assert.GreaterOrEqual(t.Attack().Select(p => SkinTones.Of(p.name)).Distinct().Count(), 2, t.id + " bowlers");
            Assert.GreaterOrEqual(Enumerable.Range(1, 9).Select(i => SkinTones.Of($"{t.id}/AFielder_0{i}")).Distinct().Count(), 3, t.id + " fielders");
        }
    }

    [Test]
    public void ANameAlwaysGetsTheSameOne()
    {
        // Fixed numbers: the headset and the laptop must work out the same.
        Assert.AreEqual(5, SkinTones.Of("Jasprit Bumrah"));
        Assert.AreEqual(5, SkinTones.Of("csk/Keeper"));
        Assert.That(SkinTones.Of(null), Is.InRange(0, Appearance.SkinTones.Length - 1));
    }

    [Test]
    public void ThereIsAMaterialForEach()
    {
        TeamKits kits = Resources.Load<TeamKits>(TeamKits.Resource);
        Assert.AreEqual(Appearance.SkinTones.Length * 2, kits.skins.Length, "run Tools > CricketVR > Build Team Kits");
        foreach (Material m in kits.skins)
            Assert.IsNotNull(m != null ? m.GetTexture("_BaseMap") : null);
    }

    [Test]
    public void ThePlayersAreCricketers()
    {
        // CricketerModel fills the meshes as David.fbx is imported: an empty one is an invisible player.
        foreach (SkinnedMeshRenderer s in Resources.Load<GameObject>("Models/David").GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (s.name == "Ch28_Eyelashes")
                continue;
            Assert.That(s.sharedMesh.vertexCount, Is.InRange(400, 5000), s.name);
            Assert.AreEqual(s.bones.Length, s.sharedMesh.bindposes.Length, s.name);
            Assert.IsFalse(System.Array.Exists(s.bones, b => b == null), s.name);
        }
    }

    [TestCase("Assets/Resources/Prefabs/David.prefab")]
    [TestCase("Assets/Prefabs/Scene/Main.prefab")]
    [TestCase("Assets/Prefabs/Scene/Runner.prefab")]
    [TestCase("Assets/Prefabs/Scene/Umpire.prefab")]
    [TestCase("Assets/Prefabs/Scene/Batting Side.prefab")]
    [TestCase("Assets/Prefabs/Scene/Partner.prefab")]
    public void EveryCopyHasTheModelsBonesAndMaterials(string prefab)
    {
        // A copy with its own old list of bones is drawn inside out (Tools > CricketVR > Dress The Cricketer mends it).
        var model = Resources.Load<GameObject>("Models/David").GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(s => s.name);
        int seen = 0;
        foreach (SkinnedMeshRenderer s in UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(prefab).GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (!model.TryGetValue(s.name, out SkinnedMeshRenderer own))
                continue;
            seen++;
            CollectionAssert.AreEqual(own.bones.Select(b => b.name), s.bones.Select(b => b.name), s.transform.parent.name + "/" + s.name);
            Assert.IsFalse(s.sharedMaterials.Contains(null), s.transform.parent.name + "/" + s.name + " has its materials");
        }
        Assert.Greater(seen, 0);
    }

    [Test]
    public void TheKeeperHasABodyButNoHands()
    {
        Mesh his = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(KeeperHandsBuilder.MeshPath);
        Mesh whole = Resources.Load<GameObject>("Models/David").GetComponentsInChildren<SkinnedMeshRenderer>(true).First(s => s.name == "Ch28_Body").sharedMesh;
        Assert.AreEqual(whole.vertexCount, his.vertices.Length, "Build Keeper Hands goes after a new model");
        Assert.AreEqual(whole.bindposes.Length, his.bindposes.Length);
        Assert.Less(his.GetIndexCount(0), whole.GetIndexCount(0));
        Assert.Greater(his.GetIndexCount(0), whole.GetIndexCount(0) / 2);
    }
}
