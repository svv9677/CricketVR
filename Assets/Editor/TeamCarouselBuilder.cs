using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes a TeamCarousel: an arrow at each end and a window between them with the cards behind it. For the
/// headset's menu (TeamsScreen) and the laptop's setup panel, which has less room and shows fewer.
/// </summary>
public static class TeamCarouselBuilder
{
    private const float CardWide = 112f, Gap = 6f, ArrowWide = 48f;

    /// `showing` cards at once (an odd number); the row is `height` tall and as wide as its parent gives it.
    public static TeamCarousel Build(Transform parent, string name, int showing, float height)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement), typeof(TeamCarousel));
        go.transform.SetParent(parent, false);
        var row = go.GetComponent<HorizontalLayoutGroup>();
        row.spacing = Gap;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = false;
        row.childForceExpandHeight = true;
        var size = go.GetComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = height;
        size.flexibleWidth = 1f;
        TeamCarousel carousel = go.GetComponent<TeamCarousel>();

        Arrow(go.transform, "‹", carousel, -1, height);
        // Something to see a drag that starts between the cards.
        var window = new GameObject("Window", typeof(RectTransform), typeof(Image), typeof(RectMask2D), typeof(LayoutElement));
        window.transform.SetParent(go.transform, false);
        window.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
        var wide = window.GetComponent<LayoutElement>();
        wide.flexibleWidth = 1f;
        wide.preferredWidth = showing * (CardWide + Gap);
        Arrow(go.transform, "›", carousel, 1, height);

        var so = new SerializedObject(carousel);
        so.FindProperty("strip").objectReferenceValue = window.transform;
        so.FindProperty("pitch").floatValue = CardWide + Gap;
        SerializedProperty cards = so.FindProperty("cards");
        cards.arraySize = showing + 2;
        for (int i = 0; i < cards.arraySize; i++)
            MakeCard(window.transform, carousel, i - cards.arraySize / 2, height, cards.GetArrayElementAtIndex(i));
        so.ApplyModifiedProperties();
        return carousel;
    }

    private static void Arrow(Transform parent, string label, TeamCarousel carousel, int by, float height)
    {
        Button b = CareerMenuBuilder.IntButton(parent, label, carousel.OnStep, by, ArrowWide);
        var size = b.GetComponent<LayoutElement>();
        size.minHeight = size.preferredHeight = height;
    }

    private static void MakeCard(Transform parent, TeamCarousel carousel, int place, float height, SerializedProperty into)
    {
        var go = new GameObject($"Card {place}", typeof(RectTransform), typeof(CanvasGroup), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(CardWide, height);
        rect.anchoredPosition = new Vector2(place * (CardWide + Gap), 0f);
        var frame = go.GetComponent<Image>();
        UIStyle.RoundedImage(frame, Color.white, UIStyle.ControlCorners);
        var button = go.GetComponent<Button>();
        button.targetGraphic = frame;
        WorldPanelBuilder.NoNavigation(button);
        UnityEventTools.AddIntPersistentListener(button.onClick, carousel.OnStep, place);

        Image face = Block(go.transform, "Face", new Color(0.06f, 0.07f, 0.09f), new Vector2(0f, 0f), new Vector2(1f, 1f), 3f);
        // The shirt over the top three-fifths, its second colour a band below, then the name.
        Image shirt = Block(face.transform, "Shirt", Color.blue, new Vector2(0f, 0.42f), Vector2.one, 0f);
        Image trim = Block(face.transform, "Trim", Color.red, new Vector2(0f, 0.36f), new Vector2(1f, 0.42f), 0f);
        TextMeshProUGUI code = WorldPanelBuilder.FillLabel(shirt.transform, "CSK", 30f, Color.white);
        TextMeshProUGUI label = WorldPanelBuilder.FillLabel(face.transform, "Chennai Super Kings", 14f, UIStyle.Text);
        var words = label.rectTransform;
        words.anchorMax = new Vector2(1f, 0.36f);
        words.offsetMin = new Vector2(3f, 1f);
        words.offsetMax = new Vector2(-3f, -1f);
        label.textWrappingMode = TextWrappingModes.Normal;
        label.enableAutoSizing = true;
        label.fontSizeMin = 10f;
        label.fontSizeMax = 15f;

        into.FindPropertyRelative("root").objectReferenceValue = rect;
        into.FindPropertyRelative("group").objectReferenceValue = go.GetComponent<CanvasGroup>();
        into.FindPropertyRelative("frame").objectReferenceValue = frame;
        into.FindPropertyRelative("shirt").objectReferenceValue = shirt;
        into.FindPropertyRelative("trim").objectReferenceValue = trim;
        into.FindPropertyRelative("code").objectReferenceValue = code;
        into.FindPropertyRelative("label").objectReferenceValue = label;
    }

    private static Image Block(Transform parent, string name, Color colour, Vector2 from, Vector2 to, float inset)
    {
        Image image = WorldPanelBuilder.Overlay(parent, name);
        image.color = colour;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = from;
        rect.anchorMax = to;
        rect.offsetMin = Vector2.one * inset;
        rect.offsetMax = Vector2.one * -inset;
        return image;
    }
}
