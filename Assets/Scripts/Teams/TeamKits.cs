using UnityEngine;

/// <summary>
/// The materials for every side's kit, in TeamBook.All's order: shirt, trousers and helmet, and the
/// change shirt and trousers (its two colours the other way round) for when both sides wear much the same.
/// Saved in Assets/Resources/Data/TeamKits.asset by Tools > CricketVR > Build Team Kits, which has to be run
/// again when a colour in TeamBook changes.
/// </summary>
public class TeamKits : ScriptableObject
{
    public const string Resource = "Data/TeamKits";

    public Material[] shirts = new Material[0], trousers = new Material[0], helmets = new Material[0];
    public Material[] changeShirts = new Material[0], changeTrousers = new Material[0];
    /// The fielders' model's skin in each of Appearance.SkinTones, clean-shaven then bearded (SkinTones.Look).
    public Material[] skins = new Material[0];

    private static TeamKits loaded;
    public static TeamKits Load() => loaded != null ? loaded : loaded = Resources.Load<TeamKits>(Resource);

    /// One of the batting side in his team's colours. False (and nothing changed) without teams, or in a Test.
    public static bool DressBatter(PartnerKit kit)
    {
        if (TestLook.Applies || !MatchSides.Now(out SquadTeam batting, out _))
            return false;
        TeamKits kits = Load();
        int i = TeamBook.IndexOf(batting.id);
        if (kits == null || i >= kits.shirts.Length)
            return false;
        kit.Wear(kits.shirts[i], kits.trousers[i], kits.helmets[i]);
        return true;
    }

    /// What the fielding side wears against these batters.
    public bool Fielding(SquadTeam batting, SquadTeam fielding, out Material shirt, out Material legs)
    {
        shirt = legs = null;
        int i = TeamBook.IndexOf(fielding.id);
        if (i < 0 || i >= shirts.Length)
            return false;
        bool change = MatchSides.Changes(batting, fielding);
        shirt = change ? changeShirts[i] : shirts[i];
        legs = change ? changeTrousers[i] : trousers[i];
        return shirt != null && legs != null;
    }

    /// Shirt or trousers on one of a fielder's parts ("Hoody", "Pants"); the rest of him is left alone.
    public static void Wear(SkinnedMeshRenderer skin, Material shirt, Material legs)
    {
        Material wear = skin.name.Contains("Hoody") ? shirt : skin.name.Contains("Pants") ? legs : null;
        if (wear == null)
            return;
        Material[] mats = skin.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
            mats[i] = wear;
        skin.sharedMaterials = mats;
    }
}
