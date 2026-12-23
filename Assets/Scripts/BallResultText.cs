using TMPro;
using UnityEngine;

/// <summary>
/// What happened on the last ball, over the bowler's stumps where the batter is looking - only when
/// it is worth saying (2026-11-05: "not so cluttered, and AI sloppy, make it professional"):
///   * a boundary, a wicket (with the batter's scorecard line), a wide, a no-ball / free hit:
///     a clean title with a small caption under it, soft shadow, no outline;
///   * an appeal: "NOT OUT" and why, "OUT" with a review to be had, or that it has gone upstairs (Appeal);
///   * a catch put down: "DROPPED", until the ball is scored;
///   * 1, 2 or 3 runs: a small grey figure; a dot ball: nothing (the scoreboard has it).
/// It eases in when the ball is scored (HUD.BallScored), holds still - no bobbing, no pulsing -
/// turned to face the player, and fades as the bowler starts his next run-up. While the player
/// watches his partner from the non-striker's end (PlayerEnd) it is over the far stumps from him,
/// the striker's, where he is looking then.
/// </summary>
public class BallResultText : MonoBehaviour
{
    /// Metres up, over the stumps.
    public const float Height = 3.4f;
    private const float PopTime = 0.3f, HideTime = 0.3f;
    /// Runs alone are shown this much smaller than a headline.
    private const float RunsScale = 0.55f;

    private TextMeshPro text;
    private Vector3 home;
    /// Over the bowler's stumps, as the scene placed it.
    private Vector3 creaseHome;
    private float shownAt = -100f, hiddenAt = -100f;
    private bool showing;

    /// The object is "Ball Result Text" in CricketVR.unity, over the bowler's stumps, with its
    /// TextMeshPro already set up (BallResultTextBuilder; until 2026-11-15 both were made in code as
    /// the scene loaded).
    private void Awake()
    {
        home = creaseHome = transform.position;
        text = GetComponent<TextMeshPro>();
        text.text = "";
        transform.localScale = Vector3.zero;
    }

    private void OnEnable()
    {
        HUD.BallScored += Show;
        Appeal.Shown += ShowDecision;
        FieldingErrors.Dropped += ShowDrop;
        PlayerEnd.Changed += FollowEnd;
        FollowEnd();
    }

    private void OnDisable()
    {
        HUD.BallScored -= Show;
        Appeal.Shown -= ShowDecision;
        FieldingErrors.Dropped -= ShowDrop;
        PlayerEnd.Changed -= FollowEnd;
    }

    /// Over the stumps at the other end from the player.
    private void FollowEnd()
    {
        if (!PlayerEnd.NonStriker)
        {
            home = creaseHome;
            return;
        }
        Vector3 far = EndPose.FarStumps(true);
        home = new Vector3(far.x, Height, far.z);
    }

    private void Start()
    {
        if (Main.Instance != null)
            Main.Instance.onGameStateChanged += OnGameState;
    }

    private void OnDestroy()
    {
        if (Main.Instance != null)
            Main.Instance.onGameStateChanged -= OnGameState;
    }

    private void OnGameState()
    {
        if (showing && Main.Instance.gameState == eGameState.InGame_SelectDeliveryLoop)
        {
            showing = false;
            hiddenAt = Time.time;
        }
    }

    private float size = 1f;

    /// "NOT OUT" stays up for this long through the ball being scored just after it.
    private const float DecisionStays = 1.8f;
    private float decidedAt = -100f;

    /// The last word being "out" is shown as the wicket is scored, right after this.
    private void ShowDecision(Appeal.Notice n)
    {
        if (n.title == "OUT" && !n.offered)
            return;
        size = 1f;
        text.text = Titled(n.title, n.caption);
        text.color = n.title == "OUT" ? new Color(0.95f, 0.3f, 0.3f) : new Color(0.85f, 0.88f, 0.92f);
        shownAt = decidedAt = Time.time;
        showing = true;
    }

    /// Put down: up until the ball is scored.
    private void ShowDrop(string who)
    {
        size = 0.8f;
        text.text = Titled("DROPPED", null);
        text.color = new Color(0.85f, 0.88f, 0.92f);
        shownAt = Time.time;
        showing = true;
    }

    private static string Titled(string title, string caption) =>
        string.IsNullOrEmpty(caption) ? title : $"{title}\n<size=34%><color=#E5E7EB><cspace=0>{caption}</cspace></color></size>";

    private void Show(BallOutcome outcome)
    {
        string caption = null;
        size = 1f;
        switch (outcome.Signal)
        {
            case UmpireSignal.Out:
                caption = HUD.Instance != null ? HUD.Instance.LastDismissal : null;    // "Ishan b Shami  0 (1)"
                break;
            case UmpireSignal.NoBall:
                caption = "Free hit next ball";
                break;
            case UmpireSignal.None:
                // Runs off the bat: a small figure, and nothing at all for a dot.
                if (outcome.Label == "0")
                {
                    if (Time.time - decidedAt < DecisionStays)
                        return;
                    // Only a result still up fades; one already gone stays gone. Restarting the fade
                    // on a hidden one brought the last ball's "2" back to fade out again after a dot
                    // (2026-11-06).
                    if (showing)
                    {
                        showing = false;
                        hiddenAt = Time.time;
                    }
                    return;
                }
                size = RunsScale;
                break;
        }
        if (NoBalls.FreeHit && outcome.Signal != UmpireSignal.NoBall && outcome.Signal != UmpireSignal.Wide)
            caption = caption ?? "Free hit";
        text.text = Titled(outcome.Label, caption);
        text.color = outcome.Signal == UmpireSignal.None ? new Color(0.85f, 0.88f, 0.92f) : outcome.Color;
        shownAt = Time.time;
        showing = true;
    }

    private void LateUpdate()
    {
        float scale;
        if (showing)
        {
            float t = Time.time - shownAt;
            // Eased in (rising a little into place), then held still.
            float k = Mathf.Clamp01(t / PopTime);
            float e = 1f - (1f - k) * (1f - k) * (1f - k);
            scale = size * Mathf.Lerp(0.85f, 1f, e);
            transform.position = home + Vector3.down * (0.15f * (1f - e));
            text.alpha = e;
        }
        else
        {
            float t = (Time.time - hiddenAt) / HideTime;
            if (t >= 1f)
            {
                if (transform.localScale != Vector3.zero)
                    transform.localScale = Vector3.zero;
                return;
            }
            scale = size * (1f - 0.15f * t);
            text.alpha = 1f - Mathf.SmoothStep(0f, 1f, t);
        }
        transform.localScale = Vector3.one * scale;
        Face();
    }

    /// Turned about the vertical to face the player (text reads from its -Z side).
    private void Face()
    {
        Camera eye = Camera.main;
        if (eye == null)
            return;
        Vector3 away = transform.position - eye.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude > 1e-4f)
            transform.rotation = Quaternion.LookRotation(away, Vector3.up);
    }

    /// 0 to 1 with a springy overshoot (ease-out-back).
    private static float Overshoot(float t)
    {
        const float s = 1.9f;
        t -= 1f;
        return t * t * ((s + 1f) * t + s) + 1f;
    }
}
