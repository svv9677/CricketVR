using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Makes the dark versions of the stadium's white hoardings (Asian Paints, Oppo, Dream11: the same
/// ad, its white ground turned dark) and dimmed copies of its pale roof and middle tier, under
/// Assets/Art/Generated/BoardsLook, and lists them on the Stadium's BoardsLook. The FBX and its own
/// materials are not changed.
/// </summary>
public static class BoardsLookBuilder
{
    private const string Folder = SceneObjectAssets.GeneratedFolder + "/BoardsLook";
    private const string Source = "Assets/Resources/Materials/";

    [MenuItem("CricketVR/Scene Objects/Build Boards Look")]
    public static void Build()
    {
        Scene scene = SceneObjectAssets.Open(StadiumBuilderUtil.MatchScene);
        GameObject stadium = SceneObjectAssets.Root(scene, "Stadium");
        var made = new Dictionary<Material, Material>
        {
            { Original("ASP_paint_baseColor"), DarkAd("ASP_paint_baseColor", new Color(0.05f, 0.07f, 0.17f)) },
            { Original("Oppo_Add_baseColor"), DarkAd("Oppo_Add_baseColor", new Color(0.01f, 0.11f, 0.06f)) },
            { Original("Dreem_11_baseColor"), DarkAd("Dreem_11_baseColor", new Color(0.08f, 0.03f, 0.05f)) },
            { Original("Top_platic_cover_baseColor"), Dimmed("Top_platic_cover_baseColor", new Color(0.36f, 0.39f, 0.45f)) },
            { Original("second_floor_baseColor"), Dimmed("second_floor_baseColor", new Color(0.62f, 0.62f, 0.64f)) },
        };
        var look = SceneObjectAssets.Ensure<BoardsLook>(stadium);
        var data = new SerializedObject(look);
        SerializedProperty swaps = data.FindProperty("swaps");
        swaps.arraySize = 0;
        foreach (Renderer r in stadium.GetComponentsInChildren<Renderer>(true))
        {
            if (r.sharedMaterial == null || !made.TryGetValue(r.sharedMaterial, out Material dark))
                continue;
            swaps.arraySize++;
            SerializedProperty s = swaps.GetArrayElementAtIndex(swaps.arraySize - 1);
            s.FindPropertyRelative("renderer").objectReferenceValue = r;
            s.FindPropertyRelative("dark").objectReferenceValue = dark;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        SceneObjectAssets.Save(scene);
        Debug.Log($"[BoardsLookBuilder] {swaps.arraySize} stadium renderers get a dark material in limited overs.");
    }

    private static Material Original(string name) => AssetDatabase.LoadAssetAtPath<Material>(Source + name + ".mat");

    private static Material Dimmed(string name, Color tint)
    {
        var m = new Material(Original(name)) { name = name + " Dim" };
        m.SetColor("_BaseColor", tint);
        if (m.HasProperty("_Color")) m.SetColor("_Color", tint);
        return SceneObjectAssets.SaveMaterial(m, $"{Folder}/{name} Dim.mat");
    }

    private static Material DarkAd(string name, Color ground)
    {
        var m = new Material(Original(name)) { name = name + " Dark" };
        Texture2D dark = SaveTexture(m.GetTexture("_BaseMap"), ground, $"{Folder}/{name} Dark.png");
        m.SetTexture("_BaseMap", dark);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", dark);
        return SceneObjectAssets.SaveMaterial(m, $"{Folder}/{name} Dark.mat");
    }

    private static Texture2D SaveTexture(Texture source, Color ground, string path)
    {
        var rt = RenderTexture.GetTemporary(source.width, source.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        RenderTexture was = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(source.width, source.height, TextureFormat.RGBA32, false);
        tex.ReadPixels(new Rect(0, 0, source.width, source.height), 0, 0);
        RenderTexture.active = was;
        RenderTexture.ReleaseTemporary(rt);
        Color[] px = tex.GetPixels();
        for (int i = 0; i < px.Length; i++)
            px[i] = OnDark(px[i], ground);
        tex.SetPixels(px);
        SceneObjectAssets.EnsureFolder(Folder);
        System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        TextureImporterPlatformSettings android = importer.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.format = TextureImporterFormat.ASTC_6x6;
        android.maxTextureSize = 1024;
        importer.SetPlatformTextureSettings(android);
        importer.anisoLevel = 4;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    /// One pixel of ink on a white board, redrawn as that ink (brightened enough to read) on `ground`.
    public static Color OnDark(Color pixel, Color ground)
    {
        float cover = Mathf.Clamp01((1f - Mathf.Min(pixel.r, pixel.g, pixel.b) - 0.04f) / 0.6f);
        if (cover <= 0f)
            return ground;
        var ink = new Color(Mathf.Clamp01((pixel.r - (1f - cover)) / cover),
                            Mathf.Clamp01((pixel.g - (1f - cover)) / cover),
                            Mathf.Clamp01((pixel.b - (1f - cover)) / cover));
        Color.RGBToHSV(ink, out float h, out float s, out float v);
        Color c = Color.Lerp(ground, Color.HSVToRGB(h, s, Mathf.Max(v, 0.7f)), cover);
        c.a = 1f;
        return c;
    }
}
