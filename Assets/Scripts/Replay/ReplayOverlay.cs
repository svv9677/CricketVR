using TMPro;
using UnityEngine;

/// <summary>
/// The broadcast graphics over the replay: a "REPLAY" tag at the top left, and the score bar along
/// the bottom - the batting side's score and overs, both batters' runs (balls), the bowler and his
/// figures, and the delivery's speed. A screen-space canvas on the replay camera, so it is drawn
/// into the replay's picture and nowhere else; its text changes once per replay, not per frame.
/// The canvas, bars and texts are the ReplayOverlay prefab (CricketVR > Scene Objects > Place Replay
/// Overlay puts it under the replay camera in Main); until 2026-11-15 this class built them in code.
/// </summary>
public sealed class ReplayOverlay : MonoBehaviour
{
    /// The batting side's name on the score bar. A career match puts the player's own side's name
    /// here for the match and puts this back afterwards.
    public static string Team = "INDIA";

    [Tooltip("The overlay's canvas. Off until a replay shows.")]
    [SerializeField]
    private Canvas canvas;
    [SerializeField]
    private TMP_Text score, batters, bowler;
    [Tooltip("The words at the top left: REPLAY, THIRD UMPIRE or REVIEW.")]
    [SerializeField]
    private TMP_Text tag;
    [Tooltip("Ball tracking's three answers, down the right side.")]
    [SerializeField]
    private TrackingPanel tracking;

    /// The scorecard as it stands now, and this delivery's speed (km/h, 0 if unknown).
    public void Show(float speedKmh)
    {
        HUD hud = HUD.Instance;
        if (hud != null && hud.CurrentBatsman != null)
        {
            score.text = $"<size=60%>{Team}</size>  <b>{hud.Runs}/{hud.Wickets}</b>\n<size=55%>{hud.Overs}.{hud.Balls} OVERS   RR {hud.RunRate:F2}</size>";
            batters.text = $"<b>{hud.CurrentBatsman.Name}*</b><pos=62%>{HUD.RunsAndBalls(hud.CurrentBatsman)}\n" +
                           $"<color=#B3BDD1>{hud.CurrentRunner.Name}<pos=62%>{HUD.RunsAndBalls(hud.CurrentRunner)}</color>";
            string speed = speedKmh > 1f ? $"{Mathf.RoundToInt(speedKmh)} km/h" : "";
            bowler.text = $"<b>{hud.CurrentBowler.Name}</b><pos=62%>{HUD.Figures(hud.CurrentBowler)}\n<color=#B3BDD1>{speed}</color>";
        }
        canvas.enabled = true;
    }

    [Tooltip("The six's distance card over the end of the replay (SixCard).")]
    [SerializeField]
    private SixCard sixCard;

    public bool HasSixCard => sixCard != null;
    public void SetSix(float metres, string batter) => sixCard?.Set(metres, batter);
    /// Seconds into the card's animate-in; negative puts it away.
    public void PoseSix(float time) => sixCard?.Pose(time);

    /// An appeal is being looked at: its name in place of "REPLAY".
    public void ShowReview(string title)
    {
        if (tag != null)
            tag.text = $"<b>{title}</b>";
        tracking?.Hide();
    }

    public void ShowTracking(in BallTracking read, bool pitching, bool impact, bool wickets) =>
        tracking?.Show(read, pitching, impact, wickets);

    /// Ball tracking films through a longer lens than any replay, and the canvas, held at one distance,
    /// shrinks with it until the lettering is too small for its shader and is not drawn at all. So below
    /// `NarrowestDrawn` the canvas moves away, and stays the size it was.
    public const float NarrowestDrawn = 9f;
    private float nearest;

    public void FitTo(float fov)
    {
        if (nearest <= 0f)
            nearest = canvas.planeDistance;
        canvas.planeDistance = PlaneFor(nearest, fov);
    }

    public static float PlaneFor(float nearest, float fov) => fov >= NarrowestDrawn ? nearest
        : nearest * Mathf.Tan(NarrowestDrawn * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);

    public void HideReview()
    {
        if (nearest > 0f)
            canvas.planeDistance = nearest;
        if (tag != null)
            tag.text = "<b>REPLAY</b>";
        tracking?.Hide();
    }

    public void Hide()
    {
        PoseSix(-1f);
        canvas.enabled = false;
    }
}
