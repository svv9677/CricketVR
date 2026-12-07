using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The round ground drawn from above, to scale, for the field maps (the browser bowler's radar and
/// the headset's field preview): the rope, the 30-yard circle (27.43 m from the line between the
/// stumps) and the pitch, each one quad of the disc sprite.
/// </summary>
public static class GroundRadarArt
{
    private static readonly Color Ring = new Color(0.75f, 0.86f, 0.75f);

    /// A centred disc, or with unequal sides a stadium shape (straight sides, round ends): the
    /// disc sprite 9-sliced so its corner radius is half the shorter side.
    public static RectTransform Shape(Transform parent, string name, Vector2 size, Color color, bool raycast = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = raycast;
        image.sprite = UIStyle.Disc;
        if (!Mathf.Approximately(size.x, size.y))
        {
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = 128f / (Mathf.Min(size.x, size.y) * 0.5f);
        }
        return rt;
    }

    /// The 30-yard circle and the pitch under `parent`, whose `diameter` is the default rope.
    /// The two stumps are all but equidistant from the middle, so it reads either way up.
    public static void Markings(Transform parent, float diameter, float line, Color grass, Color strip)
    {
        float pxPerMetre = diameter * 0.5f / CricketVR.LocalMatch.LocalFieldRules.DefaultBoundary;
        float stumps = BallDelivery.BatsmanStumpsX - BallDelivery.BowlerStumpsX;
        var circle = new Vector2(2f * FieldSets.RingRadius, 2f * FieldSets.RingRadius + stumps) * pxPerMetre;
        var middle = new Vector2(0f, (BallDelivery.BatsmanStumpsX + BallDelivery.BowlerStumpsX) * 0.5f * pxPerMetre);
        Shape(parent, "InnerRing", circle, Ring).anchoredPosition = middle;
        Shape(parent, "InnerGrass", circle - Vector2.one * (2f * line), grass).anchoredPosition = middle;

        // 3.05 m wide, the stumps and the 1.22 m behind each.
        var pitch = Shape(parent, "CentrePitch", Vector2.one, strip);
        Image image = pitch.GetComponent<Image>();
        image.sprite = null;
        image.type = Image.Type.Simple;
        pitch.sizeDelta = new Vector2(3.05f, stumps + 2.44f) * pxPerMetre;
        pitch.anchoredPosition = middle;
    }
}
