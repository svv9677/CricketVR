using UnityEngine;

/// <summary>
/// A skin tone for everyone on the field (Appearance.SkinTones, the career's own six). It is picked at random
/// from what he is called, not from who he is: the same name always gets the same one, so a bowler keeps his
/// when he comes back on, and the headset and the laptop agree without sending it. The materials
/// are in TeamKits (Build Team Kits makes them).
/// </summary>
public static class SkinTones
{
    /// The tone for this name: an even spread, the same on every device (string.GetHashCode is not).
    public static int Of(string who) => (int)(Hash(who) % (uint)Appearance.SkinTones.Length);

    /// His place in TeamKits.skins: his tone, and whether he has a beard.
    public static int Look(string who) => Of(who) * 2 + (int)(Hash(who) / 97 % 2);

    private static uint Hash(string who)
    {
        uint h = 2166136261;
        foreach (char c in who ?? "")
            h = (h ^ c) * 16777619;
        h ^= h >> 15;
        h *= 2246822519;
        h ^= h >> 13;
        return h;
    }

    /// What a fielder is called here: his side and his place in the field (the same objects in the match and on the laptop).
    public static string Fielder(string side, Transform who) =>
        side + "/" + (who.name.StartsWith("AFielder") ? who.name : "Keeper");

    public static void Wear(Transform body, string who) => Put(body, Look(who));

    /// This tone, clean-shaven (the career player's own choice).
    public static void Wear(Transform body, int tone) => Put(body, tone * 2);

    /// This look on every skin mesh under `body`.
    private static void Put(Transform body, int look)
    {
        TeamKits kits = TeamKits.Load();
        if (body == null || kits == null || look < 0 || look >= kits.skins.Length || kits.skins[look] == null)
            return;
        foreach (SkinnedMeshRenderer skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (skin.name == BodyMesh)
                skin.sharedMaterial = kits.skins[look];
    }

    /// The fielders' model's head and hands (David.fbx).
    public const string BodyMesh = "Ch28_Body";
}
