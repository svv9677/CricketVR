using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The field preview (FieldPreviewPanel) on the NextBallMenu: a card floating to the left of the
/// dock, turned to the player, outside its layout and with nothing to press. Part of Tools >
/// CricketVR > Build Player UI; CricketVR > Scene Objects > Place Field Preview puts it into the
/// saved prefab without rebuilding the rest.
/// </summary>
public static class FieldPreviewBuilder
{
    private const string PrefabPath = "Assets/Resources/Prefabs/UI/NextBallMenu.prefab";
    private const string ViewName = "Field Preview";
    private const float Width = 400f, Height = 500f, Diameter = 330f, Line = 2f;

    private static readonly Color Grass = new Color(0.13f, 0.38f, 0.2f);
    private static readonly Color Strip = new Color(0.76f, 0.66f, 0.45f);
    private static readonly Color Amber = new Color(0.96f, 0.62f, 0.04f);

    [MenuItem("CricketVR/Scene Objects/Place Field Preview")]
    public static void Place()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            var menu = root.GetComponent<NextBallMenu>();
            var panel = (GameObject)new SerializedObject(menu).FindProperty("panel").objectReferenceValue;
            Transform old = panel.transform.Find(ViewName);
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            Build(root, panel.transform);
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    public static void Build(GameObject root, Transform panel)
    {
        var view = new GameObject(ViewName, typeof(RectTransform), typeof(LayoutElement));
        var rt = (RectTransform)view.transform;
        rt.SetParent(panel, false);
        view.GetComponent<LayoutElement>().ignoreLayout = true;
        // Beside the dock's left edge, top aligned, swung round toward the player.
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(1f, 1f);
        rt.sizeDelta = new Vector2(Width, Height);
        rt.anchoredPosition = new Vector2(-24f, 0f);
        rt.localRotation = Quaternion.Euler(0f, -22f, 0f);
        WorldPanelBuilder.MakeCard(view);
        foreach (LayoutGroup group in view.GetComponents<LayoutGroup>())
            Object.DestroyImmediate(group);
        view.GetComponent<Image>().raycastTarget = false;

        Label(rt, "Title", "FIELD", 24f, new Vector2(0f, 222f), new Vector2(200f, 32f), UIStyle.TextMuted);
        RectTransform ground = GroundRadarArt.Shape(rt, "Ground", Vector2.one * Diameter, Color.white);
        ground.anchoredPosition = new Vector2(0f, 36f);
        GroundRadarArt.Shape(ground, "Grass", Vector2.one * (Diameter - 2f * Line), Grass);
        var markings = new GameObject("Markings", typeof(RectTransform));
        markings.transform.SetParent(ground, false);
        GroundRadarArt.Markings(markings.transform, Diameter, Line, Grass, Strip);

        var dots = new RectTransform[9];
        for (int i = 0; i < dots.Length; i++)
            dots[i] = Dot(ground, "Fielder " + (i + 1), 17f, Color.white);
        RectTransform keeper = Dot(ground, "Keeper", 17f, new Color(0.22f, 0.74f, 0.97f));
        RectTransform bowler = Dot(ground, "Bowler", 17f, new Color(0.96f, 0.25f, 0.37f));
        RectTransform batter = Dot(ground, "Batter", 15f, new Color(1f, 0.86f, 0.2f));

        TMP_Text left = Label(rt, "Left", "LEG", 22f, new Vector2(-155f, 196f), new Vector2(70f, 30f), UIStyle.Text);
        TMP_Text right = Label(rt, "Right", "OFF", 22f, new Vector2(155f, 196f), new Vector2(70f, 30f), UIStyle.Text);
        Label(rt, "Key", "<color=#FFDB33>●</color> You   <color=#38BDF8>●</color> Keeper   <color=#F43F5E>●</color> Bowler",
              20f, new Vector2(0f, -152f), new Vector2(380f, 28f), UIStyle.TextMuted);

        RectTransform banner = GroundRadarArt.Shape(rt, "Banner", new Vector2(340f, 50f), Amber);
        UIStyle.RoundedImage(banner.GetComponent<Image>(), Amber, UIStyle.ControlCorners);
        banner.anchoredPosition = new Vector2(0f, -205f);
        Label(banner, "Text", "FIELD CHANGE", 28f, Vector2.zero, new Vector2(340f, 50f), new Color(0.1f, 0.07f, 0f));
        banner.gameObject.SetActive(false);

        FieldPreviewPanel c = root.GetComponent<FieldPreviewPanel>();
        if (c == null)
            c = root.AddComponent<FieldPreviewPanel>();
        var so = new SerializedObject(c);
        so.FindProperty("view").objectReferenceValue = view;
        so.FindProperty("ground").objectReferenceValue = ground;
        so.FindProperty("markings").objectReferenceValue = markings.transform;
        SerializedProperty list = so.FindProperty("fielderDots");
        list.arraySize = dots.Length;
        for (int i = 0; i < dots.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = dots[i];
        so.FindProperty("keeperDot").objectReferenceValue = keeper;
        so.FindProperty("bowlerDot").objectReferenceValue = bowler;
        so.FindProperty("batterDot").objectReferenceValue = batter;
        so.FindProperty("leftSide").objectReferenceValue = left;
        so.FindProperty("rightSide").objectReferenceValue = right;
        so.FindProperty("banner").objectReferenceValue = banner.gameObject;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static RectTransform Dot(Transform parent, string name, float size, Color color) =>
        GroundRadarArt.Shape(parent, name, Vector2.one * size, color);

    private static TMP_Text Label(Transform parent, string name, string value, float size, Vector2 at, Vector2 box, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = box;
        rt.anchoredPosition = at;
        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.raycastTarget = false;
        return text;
    }
}
