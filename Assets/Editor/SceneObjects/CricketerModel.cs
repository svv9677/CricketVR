using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Dresses David as a cricketer. David.fbx (a man in a hoodie) is the body of every fielder, the bowler, the
/// keeper, the batters and the umpire, and all their animations, pads, gloves and reach are made on his skeleton.
/// So the skeleton stays, and as the file is imported his meshes are filled with a cricketer's instead: a jersey,
/// cricket trousers, trainers, bare arms and a new head, already fitted to his bones (Tools/Cricketer, Docs/Cricketer.md).
/// They keep their names (Ch28_Hoody is the jersey, Ch28_Pants the trousers), so nothing that uses them changes.
///
/// To go back to the hoodie, delete this file and reimport David.fbx.
/// </summary>
public class CricketerModel : AssetPostprocessor
{
    public const string Model = "Assets/Resources/Models/David.fbx";
    public const string Folder = "Assets/Art/Cricketer";
    private const string Data = Folder + "/Cricketer.bytes";
    /// His eyelashes are painted on the new head.
    private const string Unused = "Ch28_Eyelashes";

    public override uint GetVersion() => 2;

    /// Without it Unity drops everything written to the meshes below.
    private void OnPreprocessModel()
    {
        if (assetPath == Model)
            ((ModelImporter)assetImporter).isReadable = true;
    }

    private void OnPostprocessModel(GameObject man)
    {
        if (assetPath != Model || !File.Exists(Data))
            return;
        context.DependsOnSourceAsset(Data);
        Dictionary<string, Transform> bones = man.GetComponentsInChildren<Transform>(true)
            .GroupBy(t => Short(t.name)).ToDictionary(g => g.Key, g => g.First());
        Dictionary<string, SkinnedMeshRenderer> skins = man.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(s => s.name);
        using (var file = new BinaryReader(File.OpenRead(Data)))
        {
            int n = file.ReadInt32();
            for (int i = 0; i < n; i++)
                Fill(file, skins, bones, man.transform);
        }
        if (skins.TryGetValue(Unused, out SkinnedMeshRenderer lashes))
        {
            Matrix4x4[] bind = lashes.sharedMesh.bindposes;
            lashes.sharedMesh.Clear();
            lashes.sharedMesh.bindposes = bind;
        }
    }

    /// "mixamorig10:LeftHand" is LeftHand in the data.
    private static string Short(string bone) => bone.Substring(bone.IndexOf(':') + 1);

    private static string Text(BinaryReader f) => Encoding.UTF8.GetString(f.ReadBytes(f.ReadInt32()));

    private void Fill(BinaryReader f, Dictionary<string, SkinnedMeshRenderer> skins, Dictionary<string, Transform> bones, Transform man)
    {
        SkinnedMeshRenderer skin = skins[Text(f)];
        var used = new Transform[f.ReadInt32()];
        for (int i = 0; i < used.Length; i++)
            used[i] = bones[Text(f)];
        int vertices = f.ReadInt32(), corners = f.ReadInt32();
        var at = new Vector3[vertices];
        var normals = new Vector3[vertices];
        var uv = new Vector2[vertices];
        var weights = new BoneWeight[vertices];
        // The data stands in the model's own space; a mesh is in its renderer's.
        Matrix4x4 toMesh = skin.transform.worldToLocalMatrix * man.localToWorldMatrix;
        for (int i = 0; i < vertices; i++)
        {
            at[i] = toMesh.MultiplyPoint3x4(new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle()));
            normals[i] = toMesh.MultiplyVector(new Vector3(f.ReadSingle(), f.ReadSingle(), f.ReadSingle())).normalized;
            uv[i] = new Vector2(f.ReadSingle(), f.ReadSingle());
            weights[i] = new BoneWeight
            {
                boneIndex0 = f.ReadInt32(), boneIndex1 = f.ReadInt32(), boneIndex2 = f.ReadInt32(), boneIndex3 = f.ReadInt32(),
                weight0 = f.ReadSingle(), weight1 = f.ReadSingle(), weight2 = f.ReadSingle(), weight3 = f.ReadSingle(),
            };
        }
        var triangles = new int[corners];
        for (int i = 0; i < corners; i++)
            triangles[i] = f.ReadInt32();

        // The same mesh object, so every scene, prefab and distance mesh that points at it still does.
        Mesh mesh = skin.sharedMesh;
        Bounds was = mesh.bounds;
        var bind = new Matrix4x4[used.Length];
        for (int b = 0; b < used.Length; b++)
            bind[b] = used[b].worldToLocalMatrix * skin.transform.localToWorldMatrix;
        mesh.Clear();
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt16;
        mesh.vertices = at;
        mesh.normals = normals;
        mesh.uv = uv;
        mesh.triangles = triangles;
        mesh.boneWeights = weights;
        mesh.bindposes = bind;
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        skin.bones = used;
        if (mesh.vertexCount != vertices || mesh.boneWeights.Length != vertices)
            context.LogImportError($"[CricketerModel] {skin.name} was not filled: {mesh.vertexCount} of {vertices} vertices.");
        Debug.Log($"[CricketerModel] {skin.name}: {corners / 3} triangles, {mesh.bounds} (was {was})");
    }
}
