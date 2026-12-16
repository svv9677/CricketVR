using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Places the club ground in the match scene, switched off. Until 2026-11-15 the game instantiated
/// Resources/Prefabs/ClubGround and set the club up in code when a club match loaded;
/// ClubGroundVenue now only switches it on.
///
/// The instance is a prefab instance of Assets/Resources/Prefabs/ClubGround.prefab at the prefab's
/// own transform (as Instantiate placed it), named ClubGround and saved inactive. Build the prefab
/// first (Tools > CricketVR > Build Club Ground). Run again: the instance is kept, only its active
/// state is put right.
/// </summary>
public static class ClubGroundPlacer
{
    [MenuItem("CricketVR/Scene Objects/Place Club Ground")]
    public static void Place()
    {
        Scene scene = SceneObjectAssets.Open(StadiumBuilderUtil.MatchScene);
        if (PlaceIn(scene) == null)
            return;
        SceneObjectAssets.Save(scene);
        Debug.Log("[ClubGroundPlacer] ClubGround (inactive) placed in " + StadiumBuilderUtil.MatchScene);
    }

    /// The club ground in `scene` (placed if not there, and left switched off), or null if the
    /// prefab is missing. Does not save
    /// the scene.
    public static ClubGround PlaceIn(Scene scene)
    {
        ClubGround club = FindClub(scene);
        if (club == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ClubGroundBuilder.PrefabPath);
            if (prefab == null)
            {
                Debug.LogError("[ClubGroundPlacer] " + ClubGroundBuilder.PrefabPath + " is missing: run Tools > CricketVR > Build Club Ground first.");
                return null;
            }
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            instance.name = prefab.name;
            instance.transform.SetPositionAndRotation(prefab.transform.position, prefab.transform.rotation);
            instance.transform.localScale = prefab.transform.localScale;
            club = instance.GetComponent<ClubGround>();
        }
        club.gameObject.SetActive(false);
        return club;
    }

    private static ClubGround FindClub(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.TryGetComponent(out ClubGround club))
                return club;
        return null;
    }
}
