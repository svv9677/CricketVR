using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Places "Appeal" (the shout and the umpire's pause) and "Fielding Kit" (the fielding side's colours in
/// quick play) under Systems in CricketVR.unity. The kit's materials are the team kits TeamKitBuilder
/// saved for the partner. Safe to run again.
/// </summary>
public static class AppealBuilder
{
    [MenuItem("CricketVR/Scene Objects/Place Appeal And Fielding Kit")]
    public static void Place()
    {
        Material shirt = Kit("Shirt_"), trousers = Kit("Trousers_");
        if (shirt == null || trousers == null)
        {
            Debug.LogError($"[AppealBuilder] No kit materials in {TeamKitBuilder.Folder}: place the Partner first.");
            return;
        }
        Scene scene = SceneObjectAssets.Open(StadiumBuilderUtil.MatchScene);
        StadiumBuilderUtil.Ensure<Appeal>(StadiumBuilderUtil.SystemsChild(scene, "Appeal"));
        FieldingKit kit = StadiumBuilderUtil.Ensure<FieldingKit>(StadiumBuilderUtil.SystemsChild(scene, "Fielding Kit"));
        StadiumBuilderUtil.SetRef(kit, "shirt", shirt);
        StadiumBuilderUtil.SetRef(kit, "trousers", trousers);
        SceneObjectAssets.Save(scene);
        Debug.Log($"[AppealBuilder] Appeal and Fielding Kit placed in {StadiumBuilderUtil.MatchScene}");
    }

    private static Material Kit(string part) =>
        AssetDatabase.LoadAssetAtPath<Material>($"{TeamKitBuilder.Folder}/{part}{FieldingKit.Colour}.mat");
}
