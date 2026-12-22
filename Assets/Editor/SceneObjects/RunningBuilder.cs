using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Running between the wickets in CricketVR.unity: the prefab Prefabs/Scene/Runner (a padded-up batter
/// with a bat, as the career's partner is dressed) and the root object "Running" with RunPlay,
/// RunView, two Runners (saved switched off; RunView brings them on) and the button prompt.
///
/// Run again, it rewrites the prefab and replaces the scene's "Running".
/// </summary>
public static class RunningBuilder
{
    private const string MatchScene = "Assets/Scenes/CricketVR.unity";
    public const string PrefabPath = "Assets/Prefabs/Scene/Runner.prefab";
    public const string ObjectName = "Running";

    [MenuItem("CricketVR/Scene Objects/Place Running")]
    public static void Place()
    {
        Scene scene = SceneObjectAssets.Open(MatchScene);
        GameObject prefab = MakePrefab();
        if (prefab == null)
            return;
        GameObject old = SceneObjectAssets.Root(scene, ObjectName);
        if (old != null)
            Object.DestroyImmediate(old);
        var root = new GameObject(ObjectName);
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<RunPlay>();
        var view = root.AddComponent<RunView>();
        TeamKitBuilder.SetField(view, "striker", Runner(prefab, root.transform, "Runner Striker"));
        TeamKitBuilder.SetField(view, "nonStriker", Runner(prefab, root.transform, "Runner Non-striker"));
        TeamKitBuilder.SetField(view, "prompt", Prompt(root.transform));
        SceneObjectAssets.Save(scene);
        Debug.Log($"[RunningBuilder] {ObjectName} placed in {MatchScene}");
    }

    private static RunnerFigure Runner(GameObject prefab, Transform parent, string name)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.name = name;
        go.SetActive(false);
        return go.GetComponent<RunnerFigure>();
    }

    private static TextMeshPro Prompt(Transform parent)
    {
        var go = new GameObject("Prompt");
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshPro>();
        text.fontSize = 2.2f;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.rectTransform.sizeDelta = new Vector2(4f, 0.5f);
        Material shadow = AssetDatabase.LoadAssetAtPath<Material>(BallResultTextBuilder.MaterialPath);
        if (shadow != null)
            text.fontSharedMaterial = shadow;
        text.text = "";
        go.SetActive(false);
        return text;
    }

    private static GameObject MakePrefab()
    {
        MeshFilter source = PartnerBatterBuilder.GameBat();
        var model = Resources.Load<GameObject>(PartnerBatterBuilder.ModelPath);
        var controller = Resources.Load<RuntimeAnimatorController>(PartnerBatterBuilder.ControllerPath);
        if (source == null || model == null || controller == null)
        {
            Debug.LogError("[RunningBuilder] The game bat, the model or the animator controller is missing.");
            return null;
        }
        Scene preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var who = (GameObject)PrefabUtility.InstantiatePrefab(model, preview);
            who.name = "Runner";
            Animator a = who.GetComponent<Animator>();
            a.runtimeAnimatorController = controller;
            a.applyRootMotion = false;
            a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            Debug.Assert(who.GetComponentsInChildren<Collider>(true).Length == 0, "[RunningBuilder] the model has colliders");
            PartnerKit kit = TeamKitBuilder.Dress(a, true);
            Transform bat = PartnerBatterBuilder.MakeBat(who.transform, source);
            bat.name = "Runner Bat";
            Object.DestroyImmediate(bat.GetComponent<Rigidbody>());
            var figure = who.AddComponent<RunnerFigure>();
            TeamKitBuilder.SetField(figure, "animator", a);
            TeamKitBuilder.SetField(figure, "bat", bat);
            TeamKitBuilder.SetField(figure, "kit", kit);
            TeamKitBuilder.SetField(figure, "renderers", who.GetComponentsInChildren<Renderer>(true));
            SceneObjectAssets.EnsureFolder("Assets/Prefabs/Scene");
            return PrefabUtility.SaveAsPrefabAsset(who, PrefabPath);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }
}
