using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Howzat!" The keeper, the bowler and those close in go up for an LBW, a stumping or a close run out;
/// the umpire thinks about it, then raises his finger or shakes his head (UmpireSignals), and "NOT OUT"
/// with the reason goes up over the stumps (BallResultText). Whoever judged it (BodyContact,
/// KeeperCatcher, RunPlay) already knows the answer: this is the wait, during which the ball is not
/// scored, so nobody can tell which way it is going.
///
/// Catches are given at once, and nobody appeals on a no-ball or free hit. On the "Appeal" object under
/// Systems in CricketVR.unity (AppealBuilder); without it (the nets) decisions come at once.
/// </summary>
public class Appeal : MonoBehaviour
{
    /// How long the umpire takes: over an LBW, and over the stumps being broken.
    public const float LbwPause = 2.1f, StumpsPause = 1.4f;
    /// The clips: Resources/Sounds/Voices (Tools/voices/build_appeal.py).
    public const string Clips = "appeal";
    /// Fielders this near the stumps in question join in; at most this many of them.
    private const float Close = 24f;
    private const int MostClose = 4;

    /// (out?, why not) - as the umpire makes up his mind.
    public static event Action<bool, string> Decided;

    private static Appeal instance;
    private bool deciding, isOut;
    private float decideAt;
    private string whyNot;
    private Action then;

    /// The umpire has been asked and has not answered.
    public static bool Deciding => instance != null && instance.deciding;

    private struct Shout { public float at; public Transform head; public float volume, pitch; }
    private readonly List<Shout> shouts = new List<Shout>();

    private void Awake() => instance = this;

    private void Start()
    {
        if (Main.Instance != null)
            Main.Instance.onGameStateChanged += OnState;
    }

    private void OnDestroy()
    {
        if (Main.Instance != null)
            Main.Instance.onGameStateChanged -= OnState;
        if (instance == this)
            instance = null;
    }

    private void OnState()
    {
        // Bowled off his pads (the stumps have answered), or a new ball.
        eGameState s = Main.Instance.gameState;
        if (s != eGameState.InGame_Bowled && s != eGameState.InGame_SelectDelivery && s != eGameState.InGame_ResetToReady)
            return;
        deciding = false;
        then = null;
        shouts.Clear();
    }

    /// They go up. The umpire answers `pause` seconds from now, and then `then` is done.
    public static void Up(bool isOut, float pause, string whyNot, Action then = null)
    {
        if (instance == null)
        {
            then?.Invoke();
            return;
        }
        instance.Begin(isOut, pause, whyNot, then);
    }

    private void Begin(bool isOut, float pause, string whyNot, Action then)
    {
        deciding = true;
        this.isOut = isOut;
        this.whyNot = whyNot;
        this.then = then;
        decideAt = Time.time + pause;
        Debug.Log($"[Appeal] {(isOut ? "out" : "not out: " + whyNot)}, in {pause:F1} s");
        Main main = Main.Instance;
        shouts.Clear();
        if (main.theKeeper != null)
            GoUp(main.theKeeper, 0.12f, pause, SoundRange.KeeperTrim);
        if (AnimatedBowler.Instance != null)
            GoUp(AnimatedBowler.Instance.gameObject, 0.2f, pause, 1f);
        Vector3 stumps = new Vector3(BallDelivery.BatsmanStumpsX, 0f, 0f);
        var near = new List<AnimatedFielder>();
        foreach (AnimatedFielder f in AnimatedFielder.All)
            if (f != null && !f.IsBowler && f.isActiveAndEnabled && (f.transform.position - stumps).sqrMagnitude < Close * Close)
                near.Add(f);
        near.Sort((a, b) => (a.transform.position - stumps).sqrMagnitude.CompareTo((b.transform.position - stumps).sqrMagnitude));
        for (int i = 0; i < near.Count && i < MostClose; i++)
            GoUp(near[i].gameObject, 0.2f + 0.1f * i + UnityEngine.Random.Range(0f, 0.1f), pause, 0.85f);
    }

    private void GoUp(GameObject who, float after, float pause, float volume)
    {
        Celebration.On(who, Celebration.Pose.Appeal, pause + 0.3f);
        Animator a = who.GetComponentInChildren<Animator>();
        Transform head = a != null && a.isHuman ? a.GetBoneTransform(HumanBodyBones.Head) : null;
        shouts.Add(new Shout { at = Time.time + after, head = head != null ? head : who.transform, volume = volume, pitch = UnityEngine.Random.Range(0.95f, 1.05f) });
    }

    private void Update()
    {
        for (int i = shouts.Count - 1; i >= 0; i--)
        {
            Shout s = shouts[i];
            if (Time.time < s.at)
                continue;
            shouts.RemoveAt(i);
            if (s.head != null)
                GameSfx.Play(Clips, s.head.position, GameAudio.Channel.Fielders, s.volume, s.pitch, SoundRange.VoiceWithin,
                             SoundRange.Far, 30, spread: SoundRange.VoiceSpread);
        }
        if (!deciding || Time.time < decideAt)
            return;
        deciding = false;
        Action next = then;
        then = null;
        Decided?.Invoke(isOut, whyNot);
        next?.Invoke();
    }
}
