using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// The cricketer's pictures (Assets/Art/Cricketer, made by Tools/Cricketer) as materials. Every piece of him is on
/// one square sheet: skin top left, jersey top right, trousers bottom left, shoes bottom right. A picture of one
/// quarter goes on with OnSkin, OnTop or OnBottom.
///
/// Tools > CricketVR > Dress The Cricketer gives David.fbx these materials in place of his own, and puts the plain
/// kits, the umpire's and a Test's whites on the new cloth. Build Team Kits, Build Keeper Hands and then
/// Bake Person LODs (which takes in the keeper's) go after it.
/// </summary>
public static class CricketerArt
{
    /// Tiling (x, y) and offset (z, w) that spread a quarter's own picture over that quarter.
    public static readonly Vector4 OnSkin = new Vector4(2f, 2f, 0f, -1f), OnTop = new Vector4(2f, 2f, -1f, -1f), OnBottom = new Vector4(2f, 2f, 0f, 0f);
    private static readonly Vector4 Whole = new Vector4(1f, 1f, 0f, 0f);
    private const float Dull = 0.18f;
    private static readonly Color Hair = new Color(0.075f, 0.06f, 0.05f);

    [MenuItem("Tools/CricketVR/Dress The Cricketer")]
    public static void Build()
    {
        AssetDatabase.Refresh();
        Material all = SceneObjectAssets.SaveMaterial(Lit("Cricketer", Picture("Sheet"), Whole), CricketerModel.Folder + "/Cricketer.mat");
        Material hair = Lit("Cricketer Hair", null, Whole);
        hair.SetColor("_BaseColor", Hair);
        hair = SceneObjectAssets.SaveMaterial(hair, CricketerModel.Folder + "/Cricketer Hair.mat");
        var model = (ModelImporter)AssetImporter.GetAtPath(CricketerModel.Model);
        model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Ch28_body"), all);
        model.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "Ch28_hair"), hair);
        model.SaveAndReimport();

        // What is already in the scenes, in the same colours as before.
        const string kits = TeamKitBuilder.Folder, made = SceneObjectAssets.GeneratedFolder;
        for (int i = 0; i <= Appearance.KitColours.Length; i++)
        {
            Redo($"{kits}/Shirt_{i}.mat");
            Redo($"{kits}/Trousers_{i}.mat");
        }
        Redo($"{kits}/Shoes.mat");
        foreach (string part in new[] { "Ch28_Hoody", "Ch28_Pants", "Ch28_Sneakers", "Test Shirt" })
            Redo($"{made}/Umpire/Umpire {part}.mat");
        Redo($"{made}/TestLook/Materials/Test Whites.mat");
        for (int i = 1; i <= BattingSide.Count; i++)
        {
            string path = $"{made}/BattingSide/Skin_{i}.mat";
            SceneObjectAssets.SaveMaterial(new Material(all) { name = AssetDatabase.LoadAssetAtPath<Material>(path).name }, path);
        }
        AssetDatabase.SaveAssets();
        Copies();
        Debug.Log("[CricketerArt] David is dressed as a cricketer.");
    }

    /// Some of him were unpacked from the model long ago (the fielders' David.prefab, the laptop's scenes) and hold
    /// their own list of bones, in the old meshes' order, and his old materials. They are given the model's.
    private static void Copies()
    {
        string id = AssetDatabase.AssetPathToGUID(CricketerModel.Model);
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs", "Assets/Resources" }).Select(AssetDatabase.GUIDToAssetPath).Distinct())
        {
            if (!File.ReadAllText(path).Contains(id))
                continue;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            int n = Mend(root.GetComponentsInChildren<SkinnedMeshRenderer>(true));
            if (n > 0)
                PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log($"[CricketerArt] {path}: {n} mended");
        }
        foreach (string path in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }).Select(AssetDatabase.GUIDToAssetPath))
        {
            if (!File.ReadAllText(path).Contains(id))
                continue;
            var scene = EditorSceneManager.OpenScene(path);
            int n = Mend(scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true)));
            if (n > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            Debug.Log($"[CricketerArt] {path}: {n} mended");
        }
    }

    private static int Mend(IEnumerable<SkinnedMeshRenderer> all)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(CricketerModel.Model).GetComponentsInChildren<SkinnedMeshRenderer>(true).ToDictionary(s => s.name);
        int mended = 0;
        foreach (SkinnedMeshRenderer skin in all)
        {
            // By name: the keeper's body is his own mesh, made from the model's.
            if (!model.TryGetValue(skin.name, out SkinnedMeshRenderer own) || skin.sharedMesh == null || skin.bones.Length == 0)
                continue;
            bool changed = false;
            if (!skin.bones.Select(b => b != null ? b.name : "").SequenceEqual(own.bones.Select(b => b.name)))
            {
                Dictionary<string, Transform> bones = skin.transform.parent.GetComponentsInChildren<Transform>(true).GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
                Transform[] his = own.bones.Select(b => bones.TryGetValue(b.name, out Transform t) ? t : null).ToArray();
                if (his.Contains(null))
                {
                    Debug.LogError($"[CricketerArt] {skin.transform.parent.name}/{skin.name}: bones missing");
                    continue;
                }
                skin.bones = his;
                changed = true;
            }
            if (skin.sharedMaterials.Contains(null))
            {
                skin.sharedMaterials = own.sharedMaterials;
                changed = true;
            }
            if (!changed)
                continue;
            EditorUtility.SetDirty(skin);
            mended++;
        }
        return mended;
    }

    private static void Redo(string path)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
            Debug.LogError("[CricketerArt] no " + path);
        else
            SceneObjectAssets.SaveMaterial(PlainCloth(m.name, m.GetColor("_BaseColor")), path);
    }

    /// The jersey, the trousers or the shoes in one plain colour, with their folds.
    public static Material PlainCloth(string name, Color colour)
    {
        Material m = Lit(name, Picture("Sheet_Cloth"), Whole);
        m.SetColor("_BaseColor", colour);
        m.SetColor("_Color", colour);
        return m;
    }

    public static Material Lit(string name, Texture2D picture, Vector4 on)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
        m.SetTexture("_BaseMap", picture);
        m.SetTextureScale("_BaseMap", new Vector2(on.x, on.y));
        m.SetTextureOffset("_BaseMap", new Vector2(on.z, on.w));
        m.SetFloat("_Smoothness", Dull);
        return m;
    }

    private static Texture2D Picture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{CricketerModel.Folder}/{name}.png");

    /// One of the pictures' pixels, whatever its import settings are.
    public static Color[] Read(string name, out int size)
    {
        var t = new Texture2D(2, 2);
        t.LoadImage(File.ReadAllBytes($"{CricketerModel.Folder}/{name}.png"));
        size = t.width;
        Color[] px = t.GetPixels();
        Object.DestroyImmediate(t);
        return px;
    }

    public static Texture2D Save(Color[] px, int size, string path)
    {
        var t = new Texture2D(size, size, TextureFormat.RGB24, false);
        t.SetPixels(px);
        SceneObjectAssets.EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
        File.WriteAllBytes(path, t.EncodeToJPG(92));
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }
}
