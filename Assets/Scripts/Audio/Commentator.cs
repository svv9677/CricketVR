using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The commentator in the match (2026-12-25, roadmap I5): watches each ball, takes the line Commentary
/// chooses for it, says it on the Commentary channel (Settings > Audio) and shows it as a caption high
/// over the stumps the player is looking at (Settings > Audio > Captions). In a Local Match the same line
/// goes to the laptop with the ball's result (Said).
///
/// The crowd and the players answer first; the line comes a moment after. One voice: a new line cuts off
/// an old one. Placed under the match scene's Systems by CricketVR > Scene Objects > Build Commentary.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class Commentator : MonoBehaviour
{
    /// Seconds after the ball is scored: a wicket is left to sink in.
    private const float After = 0.7f, AfterWicket = 1.3f;
    private const float Fade = 0.25f;

    [SerializeField] private TextMeshPro caption;

    /// The line for the ball now being played, by its clip's name; empty when there is none (yet).
    public static string Said { get; private set; } = "";

    private AudioSource voice;
    private Main main;
    private string pending;
    private float sayAt, shownAt, hideAt;
    private Vector3 creaseHome;
    private readonly Dictionary<Batsman, int> scores = new Dictionary<Batsman, int>();
    private float exitCarry;
    private bool edged, opened;
    private int overRuns, lastOvers;
    private float wearSaid = 0.3f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Said = "";

    private void Awake()
    {
        voice = GetComponent<AudioSource>();
        Said = "";
        if (caption != null)
        {
            creaseHome = caption.transform.position;
            caption.text = "";
        }
    }

    private void Start()
    {
        if (ReplayTheatre.Active)
        {
            enabled = false;
            return;
        }
        GameAudio.Route(voice, GameAudio.Channel.Commentary);
        main = Main.Instance;
        if (main != null) main.onGameStateChanged += OnState;
        HUD.BallScored += OnScored;
        Bat.ShotStruck += OnShot;
        BallFeed.Faced += OnFaced;
        FieldingErrors.Dropped += OnDropped;
        PlayerEnd.Changed += Place;
        Place();
        HUD hud = HUD.Instance;
        lastOvers = hud != null ? hud.Overs : 0;
    }

    private void OnDestroy()
    {
        if (main != null) main.onGameStateChanged -= OnState;
        HUD.BallScored -= OnScored;
        Bat.ShotStruck -= OnShot;
        BallFeed.Faced -= OnFaced;
        FieldingErrors.Dropped -= OnDropped;
        PlayerEnd.Changed -= Place;
    }

    private void OnState()
    {
        if (main.gameState != eGameState.InGame_SelectDelivery)
            return;
        Said = "";
        edged = false;
        exitCarry = 0f;
        HUD hud = HUD.Instance;
        // Only a match from its first ball: not one picked up again part of the way through.
        if (!opened && hud != null && hud.Overs == 0 && hud.Balls == 0 && hud.Runs == 0 && hud.Wickets == 0)
            Say(Commentary.Opening(MatchSetup.Weather, Target > 0), 0.2f);
        opened = true;
    }

    private void OnShot(ShotInfo info)
    {
        edged = info.edge;
        exitCarry = info.edge ? 0f : BallLedgerMath.Carry(info.contactPoint, info.exitVelocity, null);
    }

    private void OnDropped(string who) => Say("dropped", 0.4f);

    private static int Target
    {
        get
        {
            var s = CricketVR.LocalMatch.LocalMatchSession.Active ? CricketVR.LocalMatch.LocalMatchSession.Machine?.State : null;
            return s != null ? s.target : MatchFlow.Target;
        }
    }

    private void OnScored(BallOutcome o)
    {
        HUD hud = HUD.Instance;
        if (hud == null)
            return;
        var f = new Commentary.Facts { signal = o.Signal, boundary = o.Boundary, edged = edged, carry = exitCarry };
        int.TryParse(o.Label, out f.runs);
        if (o.Signal == UmpireSignal.Out)
        {
            f.howOut = WicketParty.HowNow();
            f.duck = hud.LastOut != null && hud.LastOut.Runs == 0;
        }
        foreach (Batsman b in hud.Batsmen)
        {
            // A man not seen before (the match picked up part way) has his score noted and no more.
            if (scores.TryGetValue(b, out int before))
            {
                f.hundred |= before < 100 && b.Runs >= 100;
                f.fifty |= before < 50 && b.Runs >= 50;
            }
            scores[b] = b.Runs;
        }
        int target = Target;
        f.won = target > 0 && hud.Runs >= target;
        f.overDone = hud.Overs > lastOvers;
        if (f.overDone)
        {
            f.maiden = overStart == lastOvers && hud.Runs == overRuns;
            f.tight = Commentary.Tight(target, hud.Runs, hud.TotalOvers * 6 - hud.Overs * 6 - hud.Balls);
            f.worn = StadiumConditions.Wear > wearSaid;
            lastOvers = overStart = hud.Overs;
            overRuns = hud.Runs;
        }
        string kind = Commentary.For(f, Random.value);
        if (kind == "pitch_worn")
            wearSaid = StadiumConditions.Wear + 0.25f;      // and again once it is a good deal worse
        if (kind != null)
            Say(kind, o.Signal == UmpireSignal.Out ? AfterWicket : After);
    }

    /// The over whose first ball this has seen, for a maiden.
    private int overStart;

    /// Beaten: known when the ball has been measured, after or before it is scored.
    private void OnFaced(BallRecord r)
    {
        if (Said.Length == 0 && !r.Out && !r.wide && !r.Touched && r.action == eBallAction.Missed && Random.value < 0.6f)
            Say("beaten", 0.5f);
    }

    private void Say(string kind, float after)
    {
        string line = Commentary.Pick(kind, Random.value);
        if (line == null)
            return;
        Said = pending = line;
        sayAt = Time.time + after;
    }

    private void Update()
    {
        if (pending != null && Time.time >= sayAt)
        {
            string text = Commentary.Text(pending);
            AudioClip clip = Commentary.Clip(pending);
            pending = null;
            if (clip != null)
            {
                voice.Stop();
                voice.clip = clip;
                voice.Play();
            }
            if (caption != null)
                caption.text = GameSettings.Captions ? text : "";
            shownAt = Time.time;
            hideAt = Time.time + Commentary.Seconds(text, clip);
        }
        if (caption == null || caption.text.Length == 0)
            return;
        if (Time.time > hideAt + Fade)
        {
            caption.text = "";
            return;
        }
        caption.alpha = Mathf.Clamp01((Time.time - shownAt) / Fade) * Mathf.Clamp01((hideAt + Fade - Time.time) / Fade);
        Camera eye = Camera.main;
        if (eye == null) return;
        Vector3 away = caption.transform.position - eye.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude > 1e-4f)
            caption.transform.rotation = Quaternion.LookRotation(away, Vector3.up);
    }

    /// Over the stumps at the other end from the player, like BallResultText.
    private void Place()
    {
        if (caption == null) return;
        Vector3 at = creaseHome;
        if (PlayerEnd.NonStriker)
        {
            Vector3 far = EndPose.FarStumps(true);
            at = new Vector3(far.x, creaseHome.y, far.z);
        }
        caption.transform.position = at;
    }
}
