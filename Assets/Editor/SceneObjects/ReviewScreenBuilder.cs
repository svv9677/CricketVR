using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// CricketVR > Scene Objects > Place Review Track. Ball tracking's lines (ReviewTrack) in Main.prefab, with
/// CameraReplay's `track` set. The laptop's scene has its own (LocalMatchSceneBuilder), and both screens'
/// PITCHING / IMPACT / WICKETS panel is made here too. Run again to replace it.
/// </summary>
public static class ReviewScreenBuilder
{
    private const string MainPrefab = "Assets/Prefabs/Scene/Main.prefab";
    private const string Folder = SceneObjectAssets.GeneratedFolder + "/Review";
    public const string TrackName = "Review Track";
    private const float LineWidth = 0.05f, MarkSize = 0.11f;

    [MenuItem("CricketVR/Scene Objects/Place Review Track")]
    public static void Place()
    {
        GameObject main = PrefabUtility.LoadPrefabContents(MainPrefab);
        try
        {
            var replay = main.GetComponentInChildren<CameraReplay>(true);
            if (replay == null)
            {
                Debug.LogError("[ReviewScreenBuilder] No CameraReplay in " + MainPrefab);
                return;
            }
            foreach (ReviewTrack old in main.GetComponentsInChildren<ReviewTrack>(true))
                Object.DestroyImmediate(old.gameObject);
            var so = new SerializedObject(replay);
            so.FindProperty("track").objectReferenceValue = Track(main.transform, false);
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(main, MainPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(main);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[ReviewScreenBuilder] Review track placed in Main.prefab.");
    }

    public static ReviewTrack Track(Transform parent, bool alwaysSeen)
    {
        var root = new GameObject(TrackName).AddComponent<ReviewTrack>();
        root.transform.SetParent(parent, false);
        Material red = Unlit("Review Path", new Color(0.92f, 0.16f, 0.18f)), blue = Unlit("Review Ahead", new Color(0.18f, 0.52f, 0.98f));
        var so = new SerializedObject(root);
        so.FindProperty("path").objectReferenceValue = Line(root.transform, "Path", red);
        so.FindProperty("ahead").objectReferenceValue = Line(root.transform, "Ahead", blue);
        GameObject mark = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(mark.GetComponent<Collider>());
        mark.name = "Hit";
        mark.transform.SetParent(root.transform, false);
        mark.transform.localScale = Vector3.one * MarkSize;
        var r = mark.GetComponent<MeshRenderer>();
        r.sharedMaterial = Unlit("Review Hit", new Color(1f, 0.86f, 0.25f));
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.enabled = false;
        so.FindProperty("hit").objectReferenceValue = r;
        so.FindProperty("alwaysSeen").boolValue = alwaysSeen;
        so.ApplyModifiedPropertiesWithoutUndo();
        return root;
    }

    private static LineRenderer Line(Transform parent, string name, Material material)
    {
        var line = new GameObject(name).AddComponent<LineRenderer>();
        line.transform.SetParent(parent, false);
        line.useWorldSpace = true;
        line.positionCount = 0;
        line.widthMultiplier = LineWidth;
        line.numCapVertices = 3;
        line.numCornerVertices = 2;
        line.sharedMaterial = material;
        line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        line.receiveShadows = false;
        return line;
    }

    private static Material Unlit(string name, Color color)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        m.SetColor("_BaseColor", color);
        return SceneObjectAssets.SaveMaterial(m, $"{Folder}/{name}.mat");
    }

    /// The three answers down the right-hand side of a canvas, each `row` in size; saved switched off.
    public static TrackingPanel Panel(Transform canvas, Vector2 row, float fontSize, Vector2 fromTopRight)
    {
        var go = new GameObject("Ball Tracking", typeof(RectTransform), typeof(TrackingPanel));
        var rt = (RectTransform)go.transform;
        rt.SetParent(canvas, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.one;
        rt.anchoredPosition = fromTopRight;
        const float gap = 6f;
        rt.sizeDelta = new Vector2(row.x, row.y * 3f + gap * 2f);
        var rows = new List<Image>();
        var texts = new List<TMP_Text>();
        for (int i = 0; i < 3; i++)
        {
            var box = new GameObject("Row " + (i + 1), typeof(RectTransform), typeof(Image));
            var brt = (RectTransform)box.transform;
            brt.SetParent(rt, false);
            brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0f, 1f);
            brt.sizeDelta = row;
            brt.anchoredPosition = new Vector2(0f, -i * (row.y + gap));
            box.GetComponent<Image>().raycastTarget = false;
            rows.Add(box.GetComponent<Image>());
            var text = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(brt, false);
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(8f, 2f);
            text.rectTransform.offsetMax = new Vector2(-8f, -2f);
            text.fontSize = fontSize;
            text.alignment = TextAlignmentOptions.Center;
            text.color = Color.white;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            texts.Add(text);
        }
        var so = new SerializedObject(go.GetComponent<TrackingPanel>());
        SerializedProperty r = so.FindProperty("rows"), t = so.FindProperty("texts");
        r.arraySize = t.arraySize = 3;
        for (int i = 0; i < 3; i++)
        {
            r.GetArrayElementAtIndex(i).objectReferenceValue = rows[i];
            t.GetArrayElementAtIndex(i).objectReferenceValue = texts[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        go.SetActive(false);
        return go.GetComponent<TrackingPanel>();
    }
}
