using System.Collections;
using UnityEngine;

/// <summary>
/// The fielding side's coloured kit in quick play and a Local Match: maroon shirts and darker trousers,
/// against the batting side's blue, on the fielders, the bowler and the keeper (they were all in the
/// model's plain black). Dark enough for the white ball to stand out against. A Test is in whites
/// (TestLook), and a career match keeps its own look.
///
/// The materials are the saved team kits (TeamKitBuilder). On "Fielding Kit" under Systems in
/// CricketVR.unity (AppealBuilder places it). The replay copies whatever they are wearing.
/// </summary>
public class FieldingKit : MonoBehaviour
{
    /// Of Appearance.KitColours: maroon.
    public const int Colour = 3;

    [SerializeField] private Material shirt, trousers;

    private IEnumerator Start()
    {
        if (CareerMatchSession.Active || TestLook.Applies)
            yield break;
        Dress();
        // Anyone who came on as the match started.
        yield return new WaitForSeconds(1f);
        Dress();
    }

    private void Dress()
    {
        foreach (SkinnedMeshRenderer skin in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!TestLook.IsFieldersKit(skin) || skin.name.Contains("Sneakers"))
                continue;
            Material wear = skin.name.Contains("Hoody") ? shirt : trousers;
            Material[] mats = skin.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                mats[i] = wear;
            skin.sharedMaterials = mats;
        }
    }
}
