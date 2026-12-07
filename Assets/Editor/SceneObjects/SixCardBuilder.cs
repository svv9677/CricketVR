using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The six's distance card (SixCard) inside the ReplayOverlay prefab, in the replay graphics' navy
/// and red. Made by CricketVR > Scene Objects > Place Replay Overlay, in the overlay's 800 x 600
/// space, above the score bar.
/// </summary>
public static class SixCardBuilder
{
    private static readonly Color Navy = new Color(0.04f, 0.06f, 0.12f, 0.94f);
    private static readonly Color Red = new Color(0.86f, 0.12f, 0.2f, 1f);
    private static readonly Color Gold = new Color(1f, 0.78f, 0.24f, 1f);

    public static SixCard Build(Transform overlay)
    {
        var root = new GameObject("Six Card", typeof(RectTransform), typeof(CanvasGroup), typeof(SixCard));
        var rootRect = (RectTransform)root.transform;
        rootRect.SetParent(overlay, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = rootRect.offsetMax = Vector2.zero;

        RectTransform card = Box(rootRect, "Card", Navy, new Vector2(0f, -70f), new Vector2(380f, 176f));
        RectTransform strap = Box(card, "Strap", Red, new Vector2(0f, 88f + 24f), new Vector2(380f, 48f));
        TMP_Text title = Text(strap, "Title", 34f, Vector2.zero, new Vector2(380f, 48f), Color.white);
        title.text = "<b><i>SIX</i></b>";
        title.characterSpacing = 24f;
        TMP_Text distance = Text(card, "Distance", 108f, new Vector2(0f, 18f), new Vector2(370f, 120f), Color.white);
        distance.fontStyle = FontStyles.Bold;
        distance.overflowMode = TextOverflowModes.Overflow;     // the line is taller than its box
        TMP_Text batter = Text(card, "Batter", 26f, new Vector2(0f, -60f), new Vector2(350f, 36f), Gold);
        batter.fontStyle = FontStyles.Bold;
        batter.characterSpacing = 6f;
        RectTransform accent = Box(card, "Accent", Gold, new Vector2(0f, -88f), new Vector2(380f, 7f));

        var so = new UnityEditor.SerializedObject(root.GetComponent<SixCard>());
        so.FindProperty("group").objectReferenceValue = root.GetComponent<CanvasGroup>();
        so.FindProperty("card").objectReferenceValue = card;
        so.FindProperty("accent").objectReferenceValue = accent;
        so.FindProperty("distance").objectReferenceValue = distance;
        so.FindProperty("batter").objectReferenceValue = batter;
        so.ApplyModifiedPropertiesWithoutUndo();
        root.SetActive(false);
        return root.GetComponent<SixCard>();
    }

    private static RectTransform Box(Transform parent, string name, Color color, Vector2 at, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = Place(go, parent, at, size);
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rt;
    }

    private static TMP_Text Text(Transform parent, string name, float size, Vector2 at, Vector2 box, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        Place(go, parent, at, box);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.richText = true;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Truncate;
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform Place(GameObject go, Transform parent, Vector2 at, Vector2 size)
    {
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = at;
        return rt;
    }
}
