using System;
using TMPro;
using UnityEngine;

/// <summary>
/// The six's distance, as television highlights show it: over the replay's held last frame a card
/// slides up with a "SIX" strap, the distance in whole metres, the batter's name and an accent bar
/// that wipes across. Part of the ReplayOverlay prefab (SixCardBuilder), so it is drawn into the
/// replay's picture and nowhere else. CameraReplay drives it (Phase, Pose): the replay camera films
/// only while it animates, and the screen then holds that frame.
/// </summary>
public sealed class SixCard : MonoBehaviour
{
    /// Seconds to animate in, and how long the card is up before the replay loops.
    public const float AnimateSeconds = 0.6f, HoldSeconds = 3.5f;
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

    /// The card's turn at the end of a replay: Start, then Step each frame until `over`.
    public struct Phase
    {
        private float time;
        public bool Running { get; private set; }

        public void Start()
        {
            time = 0f;
            Running = true;
        }

        public void Stop() => Running = false;

        /// True while the card still moves (the frame it arrives included).
        public bool Step(float dt, out float at, out bool over)
        {
            bool moving = time < AnimateSeconds;
            time += dt;
            at = Mathf.Min(time, AnimateSeconds);
            over = time >= HoldSeconds;
            return moving;
        }
    }
}
