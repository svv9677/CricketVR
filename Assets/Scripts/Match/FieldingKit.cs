using System.Collections;
using UnityEngine;

/// <summary>
/// The fielding side's coloured kit in quick play and a Local Match: its team's (TeamKits), or without
/// teams maroon shirts and darker trousers against the batting side's blue, on the fielders, the bowler and the keeper (they were all in the
/// model's plain black). Dark enough for the white ball to stand out against. A Test is in whites
/// (TestLook), and a career match keeps its own look.
///
/// The materials are the saved team kits (TeamKitBuilder). On "Fielding Kit" under Systems in
/// CricketVR.unity (AppealBuilder places it). In every kind of match it also gives each of them his
/// skin tone (SkinTones), and the bowler's as he comes on. The replay copies whatever they are wearing.
/// </summary>
public class FieldingKit : MonoBehaviour
{
    /// Of Appearance.KitColours: maroon.
    public const int Colour = 3;

    [SerializeField] private Material shirt, trousers;

    private Transform bowlerLook;
    private Bowler bowlerOn;

    private IEnumerator Start()
    {
        Skins();
        if (CareerMatchSession.Active || TestLook.Applies)
            yield break;
        Dress();
        // Anyone who came on as the match started.
        yield return new WaitForSeconds(1f);
        Dress();
    }

    /// The fielders and the keeper, by their places in the side; the bowler is drawn as a copy of the same model.
    private void Skins()
    {
        string side = MatchSides.Now(out _, out SquadTeam bowling) ? bowling.id : "";
        foreach (SkinnedMeshRenderer skin in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (skin.name != SkinTones.BodyMesh || !TestLook.IsFielders(skin))
                continue;
            Transform who = skin.transform.parent;
            if (who.parent != null && who.parent.name == ReplayActors.StageName)
                continue;   // the replay's copies dress themselves (ReplayActors.RefreshLooks)
            if (who.name.StartsWith("Bowler"))
                bowlerLook = who;
            else if (who.name.StartsWith("AFielder") || who.name.StartsWith("Body"))
                SkinTones.Wear(who, SkinTones.Fielder(side, who));
        }
    }

    private void Update()
    {
        Bowler on = HUD.Instance != null ? HUD.Instance.CurrentBowler : null;
        if (on == null || on == bowlerOn || bowlerLook == null)
            return;
        bowlerOn = on;
        SkinTones.Wear(bowlerLook, on.Name);
    }

    private void Dress()
    {
        Material shirt = this.shirt, trousers = this.trousers;
        TeamKits kits = TeamKits.Load();
        if (kits != null && MatchSides.Now(out SquadTeam batting, out SquadTeam bowling) &&
            kits.Fielding(batting, bowling, out Material theirs, out Material legs))
        {
            shirt = theirs;
            trousers = legs;
        }
        foreach (SkinnedMeshRenderer skin in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!TestLook.IsFieldersKit(skin) || skin.name.Contains("Sneakers"))
                continue;
            TeamKits.Wear(skin, shirt, trousers);
        }
    }
}
