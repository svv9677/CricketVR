using UnityEditor;
using UnityEngine;

/// <summary>
/// Makes the real sides' kits and TeamKits.asset from the colours in TeamBook: jersey and trousers in the
/// side's colour with its second colour as the trim, on the cricketer's cloth (CricketerArt), the helmet in
/// the family kits' material, and everyone's skin tones.
/// </summary>
public static class TeamKitsBuilder
{
    private const string Folder = SceneObjectAssets.GeneratedFolder + "/TeamKits";
    private const string Asset = "Assets/Resources/" + TeamKits.Resource + ".asset";

    [MenuItem("Tools/CricketVR/Build Team Kits")]
    public static void Build()
    {
        TeamKits kits = AssetDatabase.LoadAssetAtPath<TeamKits>(Asset);
        if (kits == null)
        {
            kits = ScriptableObject.CreateInstance<TeamKits>();
            AssetDatabase.CreateAsset(kits, Asset);
        }
        int n = TeamBook.All.Count;
        kits.shirts = new Material[n];
        kits.trousers = new Material[n];
        kits.helmets = new Material[n];
        kits.changeShirts = new Material[n];
        kits.changeTrousers = new Material[n];
        for (int i = 0; i < n; i++)
        {
            SquadTeam t = TeamBook.All[i];
            kits.shirts[i] = Cloth("Top", t.id + "_shirt", t.shirt, t.trim);
            kits.trousers[i] = Cloth("Bottom", t.id + "_trousers", t.trousers, t.trim);
            kits.helmets[i] = Make("Shell_0", t.id + "_helmet", t.trim);
            kits.changeShirts[i] = Cloth("Top", t.id + "_change_shirt", t.trim, t.shirt);
            kits.changeTrousers[i] = Cloth("Bottom", t.id + "_change_trousers", t.shirt, t.trim);
        }
        kits.skins = Skins();
        EditorUtility.SetDirty(kits);
        AssetDatabase.SaveAssets();
        Debug.Log($"[TeamKitsBuilder] {n} teams' kits in {Asset}");
    }

    private const string SkinFolder = SceneObjectAssets.GeneratedFolder + "/SkinTones";

    /// The cricketer's head and arms in each tone, clean-shaven and then bearded (SkinTones.Look): his picture with
    /// the skin taken to that colour. His eyes and teeth (along its foot) are left alone.
    private static Material[] Skins()
    {
        var skins = new Material[Appearance.SkinTones.Length * 2];
        for (int beard = 0; beard < 2; beard++)
        {
            Color[] photo = CricketerArt.Read(beard == 1 ? "Skin_Bearded" : "Skin_Clean", out int size);
            // The plain skin his arms are painted with.
            Color own = photo[size / 16 * size + size / 16].linear;
            for (int t = 0; t < Appearance.SkinTones.Length; t++)
            {
                Color tone = Appearance.SkinTones[t].linear;
                var px = new Color[photo.Length];
                for (int i = 0; i < px.Length; i++)
                {
                    int x = i % size, y = i / size;
                    Color c = photo[i];
                    if (y >= size / 4 || x < size / 4 || x > size * 0.69f)
                    {
                        c = c.linear;
                        c = new Color(c.r * tone.r / own.r, c.g * tone.g / own.g, c.b * tone.b / own.b).gamma;
                    }
                    px[i] = c;
                }
                string name = $"Skin_{t}" + (beard == 1 ? "_bearded" : "");
                Texture2D picture = CricketerArt.Save(px, size, $"{SkinFolder}/{name}.jpg");
                skins[t * 2 + beard] = SceneObjectAssets.SaveMaterial(CricketerArt.Lit(name, picture, CricketerArt.OnSkin), $"{SkinFolder}/{name}.mat");
            }
        }
        return skins;
    }

    /// Cloth in two colours: the trim on the collar, cuffs and hem, and down the trousers' sides.
    private static Material Cloth(string part, string name, Color main, Color trim)
    {
        Color[] cloth = CricketerArt.Read(part + "_Cloth", out int size), trims = CricketerArt.Read(part + "_Trim", out _);
        for (int i = 0; i < cloth.Length; i++)
            cloth[i] = Color.Lerp(main, trim, trims[i].r) * Mathf.Min(1f, cloth[i].r * 1.08f);
        Texture2D picture = CricketerArt.Save(cloth, size, $"{Folder}/{name}.jpg");
        return SceneObjectAssets.SaveMaterial(CricketerArt.Lit(name, picture, part == "Top" ? CricketerArt.OnTop : CricketerArt.OnBottom), $"{Folder}/{name}.mat");
    }

    private static Material Make(string from, string name, Color colour)
    {
        var m = new Material(AssetDatabase.LoadAssetAtPath<Material>($"{TeamKitBuilder.Folder}/{from}.mat")) { name = name };
        m.SetColor("_BaseColor", colour);
        if (m.HasProperty("_Color")) m.SetColor("_Color", colour);
        return SceneObjectAssets.SaveMaterial(m, $"{Folder}/{name}.mat");
    }
}
