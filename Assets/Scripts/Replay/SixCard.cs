using System;
using TMPro;
using UnityEngine;

/// <summary>
/// The six's distance, as television highlights show it: over the last second of the replay, which
/// plays on underneath, a card slides up with a "SIX" strap, the distance in whole metres, the batter's name and an accent bar
/// that wipes across. Part of the ReplayOverlay prefab (SixCardBuilder), so it is drawn into the
/// replay's picture and nowhere else. CameraReplay drives it (From, Pose); it stays up through a short
/// hold on the last frame before the replay loops.
/// </summary>
public sealed class SixCard : MonoBehaviour
{
    /// Seconds to animate in; how long before the replay's end it starts; and how long the last
    /// frame holds, card up, before the replay loops.
    public const float AnimateSeconds = 0.6f, LeadSeconds = 1.1f, HoldSeconds = 1.8f;
    private const float Rise = 60f;

    [SerializeField] private CanvasGroup group;
    [SerializeField] private RectTransform card, accent;
    [SerializeField] private TMP_Text distance, batter;

    private Vector2 rest;
    private bool haveRest;

    /// Whole metres, halves up: 100 -> 100, 100.5 -> 101.
    public static int Metres(float metres) => (int)Math.Floor(Math.Max(0f, metres) + 0.5);

    public static string DistanceText(float metres) => $"{Metres(metres)}<size=45%> m</size>";

    public void Set(float metres, string name)
    {
        distance.text = DistanceText(metres);
        batter.text = string.IsNullOrEmpty(name) ? "" : name.ToUpperInvariant();
    }

    /// `time` seconds into the animate-in (held once past it); negative puts the card away.
    public void Pose(float time)
    {
        if (!haveRest)
        {
            rest = card.anchoredPosition;
            haveRest = true;
        }
        bool on = time >= 0f;
        if (gameObject.activeSelf != on)
            gameObject.SetActive(on);
        if (!on)
            return;
        float rise = Ease(time / (AnimateSeconds * 0.6f));
        group.alpha = rise;
        card.anchoredPosition = rest + Vector2.down * (Rise * (1f - rise));
        accent.localScale = new Vector3(Ease((time - AnimateSeconds * 0.35f) / (AnimateSeconds * 0.65f)), 1f, 1f);
    }

    private static float Ease(float t)
    {
        float u = 1f - Mathf.Clamp01(t);
        return 1f - u * u * u;
    }

    /// The play time at which the card comes up, in a replay running from `playFrom` to `playTo`.
    public static float From(float playFrom, float playTo) => Math.Max(playFrom, playTo - LeadSeconds);
}
