using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// The keeper is never seen without his gloves, and no pose of the fingers keeps them inside the
/// glove's own: so the copy drawn for him (Main.prefab, "Body (fielder look)") wears a copy of
/// David's skin mesh with the hands taken off at the wrists, inside the gloves' cuffs. The replay's
/// stand-ins copy the same mesh. David.fbx is not changed.
/// </summary>
public static class KeeperHandsBuilder
{
    private const string Prefab = "Assets/Prefabs/Scene/Main.prefab";
    public const string MeshPath = SceneObjectAssets.GeneratedFolder + "/Keeper/Ch28_Body_NoHands.asset";

    [MenuItem("CricketVR/Scene Objects/Build Keeper Hands")]
    public static void Build()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            FielderLook look = null;
            foreach (FielderLook l in root.GetComponentsInChildren<FielderLook>(true))
                if (l.name != "Bowler")      // the keeper's: the bowler shows his hands
                    look = l;
            foreach (SkinnedMeshRenderer skin in look.Look.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (skin.name != "Ch28_Body")
                    continue;
                // From the model's own mesh each time, so running again never cuts a cut.
                SkinnedMeshRenderer source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(skin);
                skin.sharedMesh = Write(WithoutHands(source));
            }
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
    }

    /// The file is written new, under its old id: copied onto the mesh already there, it was saved without its vertices.
    private static Mesh Write(Mesh mesh)
    {
        const string fresh = SceneObjectAssets.GeneratedFolder + "/Keeper/New.asset";
        SceneObjectAssets.EnsureFolder(SceneObjectAssets.GeneratedFolder + "/Keeper");
        AssetDatabase.CreateAsset(mesh, fresh);
        AssetDatabase.SaveAssets();
        System.IO.File.WriteAllText(MeshPath, System.IO.File.ReadAllText(fresh).Replace("m_Name: New", "m_Name: Ch28_Body_NoHands"));
        AssetDatabase.DeleteAsset(fresh);
        AssetDatabase.ImportAsset(MeshPath, ImportAssetOptions.ForceUpdate);
        return AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
    }

    private static Mesh WithoutHands(SkinnedMeshRenderer skin)
    {
        Mesh from = skin.sharedMesh;
        var mesh = new Mesh { name = "Ch28_Body_NoHands", vertices = from.vertices, normals = from.normals, tangents = from.tangents, uv = from.uv };
        mesh.subMeshCount = from.subMeshCount;
        mesh.boneWeights = from.boneWeights;
        mesh.bindposes = from.bindposes;
        Transform[] bones = skin.bones;
        var isHand = new bool[bones.Length];
        for (int i = 0; i < bones.Length; i++)
            for (Transform t = bones[i]; t != null; t = t.parent)
                if (t.name.EndsWith("LeftHand") || t.name.EndsWith("RightHand"))
                    isHand[i] = true;
        BoneWeight[] weights = skin.sharedMesh.boneWeights;
        float Share(BoneWeight w) =>
            (isHand[w.boneIndex0] ? w.weight0 : 0f) + (isHand[w.boneIndex1] ? w.weight1 : 0f) +
            (isHand[w.boneIndex2] ? w.weight2 : 0f) + (isHand[w.boneIndex3] ? w.weight3 : 0f);
        int cut = 0;
        for (int s = 0; s < mesh.subMeshCount; s++)
        {
            int[] t = skin.sharedMesh.GetTriangles(s);
            var keep = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                if (Share(weights[t[i]]) > 0.5f || Share(weights[t[i + 1]]) > 0.5f || Share(weights[t[i + 2]]) > 0.5f)
                    cut++;
                else
                    keep.AddRange(new[] { t[i], t[i + 1], t[i + 2] });
            }
            mesh.SetTriangles(keep, s, false);
        }
        mesh.bounds = from.bounds;
        Debug.Log($"[KeeperHandsBuilder] {cut} triangles of hand taken off.");
        return mesh;
    }
}
