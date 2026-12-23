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
/// Since 2026-12-23 the wait can be longer:
///   * a close run out or a stumping goes to the third umpire, who looks at it slowly on the big screen
///     (CameraReplay.ShowReview) before anyone is told;
///   * an LBW is given at once, and the side it went against may ask for a review (Reviews): the batter
///     with X, a person bowling from the laptop with a button there, a computer captain by himself. Ball
///     tracking then has the last word.
///
/// Catches are given at once, and nobody appeals on a no-ball or free hit. On the "Appeal" object under
/// Systems in CricketVR.unity (AppealBuilder); without it (the nets) decisions come at once.
/// </summary>
public class Appeal : MonoBehaviour
{
    /// How long the umpire takes: over an LBW, and over the stumps being broken.
    public const float LbwPause = 2.1f, StumpsPause = 1.4f;
    /// How long a side has to ask for a review; a computer captain makes up his mind in less.
    public const float AskWithin = 6f;
    private const float CaptainAsksAfter = 1.6f;
    /// The clips: Resources/Sounds/Voices (Tools/voices/build_appeal.py).
    public const string Clips = "appeal";
    /// Fielders this near the stumps in question join in; at most this many of them.
    private const float Close = 24f;
    private const int MostClose = 4;

    /// (out?, why not) - the last word, whoever has it.
    public static event Action<bool, string> Decided;
    /// Something to show: over the stumps, by the umpire, and on the bowler's laptop.
    public static event Action<Notice> Shown;

    public enum Stage { None, Thinking, Offered, Upstairs }

    public struct Notice
    {
        public string title, caption;
        /// What the umpire does with it.
        public UmpireSignal signal;
        /// The side that may ask for a review now, for `seconds`.
        public bool offered;
        public eReviewSide side;
        public float seconds;
        /// It has gone upstairs: what is on the screen.
        public bool upstairs;
    }

    private static Appeal instance;
    private Stage stage;
    private bool isOut;
    private float decideAt, askBy, captainAt;
    private string whyNot;
    private Action then;
    private bool lookUpstairs;
    private ReviewShot shot;
    private bool isLbw, reviewed;
    private LbwCase lbw;
    private BallTracking tracking;
    private eReviewSide side;

    /// The umpire has been asked and there is no final answer yet.
    public static bool Deciding => instance != null && instance.stage != Stage.None;
    public static Stage Now => instance != null ? instance.stage : Stage.None;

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
        if (stage == Stage.Upstairs)
            CameraReplay.Instance?.EndReview();
        stage = Stage.None;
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
        instance.isLbw = instance.lookUpstairs = false;
        instance.Begin(isOut, pause, whyNot, then);
    }

    /// The same for a run out or a stumping too close to call: the third umpire looks at `shot` first.
    public static void UpToThird(bool isOut, string whyNot, ReviewShot shot, Action then)
    {
        Up(isOut, StumpsPause, whyNot, then);
        if (instance == null)
            return;
        instance.lookUpstairs = true;
        instance.shot = shot;
    }

    /// The same for an LBW: `isOut` is what the umpire makes of it, `actual` what happened.
    public static void UpForLbw(bool isOut, string whyNot, LbwCase actual)
    {
        Up(isOut, LbwPause, whyNot);
        if (instance == null)
            return;
        instance.isLbw = true;
        instance.lbw = actual;
        instance.tracking = BallTracking.Read(actual);
    }

    private void Begin(bool isOut, float pause, string whyNot, Action then)
    {
        stage = Stage.Thinking;
        reviewed = false;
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
        switch (stage)
        {
            case Stage.Thinking:
                if (Time.time < decideAt)
                    return;
                if (lookUpstairs)
                    GoUpstairs();
                else if (!isLbw || !Offer())
                    Finish();
                break;
            case Stage.Offered:
                if (side == eReviewSide.Batting && Time.timeScale > 0f && Main.Instance.GetButton(XRButton.X))
                    Ask(side);
                else if (captainAt > 0f && Time.time >= captainAt)
                    Ask(side);
                else if (Time.time >= askBy)
                    Finish();
                break;
            case Stage.Upstairs:
                if (Time.time >= decideAt)
                    Answer();
                break;
        }
    }

    // ---- The third umpire and reviews ------------------------------------------------------------

    /// A person is choosing the field and asking for its reviews (the laptop).
    private static bool PersonBowling =>
        CricketVR.LocalMatch.LocalMatchSession.BowlerCanCall;

    /// The umpire's own answer, and the chance to question it. False: nobody can, or nobody would.
    private bool Offer()
    {
        side = isOut ? eReviewSide.Batting : eReviewSide.Fielding;
        // Off his legs and running already: nobody stops the runs to ask.
        if (Reviews.Left(side) == 0 || Main.Instance.gameState != eGameState.InGame_DeliverBallLoop)
            return false;
        captainAt = 0f;
        if (side == eReviewSide.Fielding && !PersonBowling)
        {
            bool near = AppealRules.ForLbw(LbwRules.Verdict.GoingOver, lbw.pitchLine, lbw.impactLine, lbw.lineAtStumps, lbw.heightAtStumps);
            if (!Reviews.CaptainAsks(tracking.Out(false), near, UnityEngine.Random.value))
                return false;
            captainAt = Time.time + CaptainAsksAfter;
        }
        stage = Stage.Offered;
        askBy = Time.time + AskWithin;
        StopBall();
        string left = Reviews.LeftText(side);
        Shown?.Invoke(new Notice
        {
            title = isOut ? "OUT" : "NOT OUT",
            caption = isOut ? $"LBW.  X to review  ({left})" : captainAt > 0f ? whyNot : $"{whyNot}.  Bowler may review",
            signal = isOut ? UmpireSignal.Out : UmpireSignal.NotOut,
            offered = captainAt <= 0f,
            side = side,
            seconds = AskWithin,
        });
        return true;
    }

    /// Dead where it lies while they talk about it.
    private static void StopBall()
    {
        Rigidbody ball = Main.Instance.theBallRigidBody;
        if (ball != null && !ball.isKinematic)
            ball.linearVelocity = ball.angularVelocity = Vector3.zero;
    }

    /// Asked for a review. False when that side may not have one now.
    public static bool Ask(eReviewSide by)
    {
        if (instance == null || instance.stage != Stage.Offered || instance.side != by)
            return false;
        instance.reviewed = true;
        instance.GoUpstairs();
        return true;
    }

    private void GoUpstairs()
    {
        stage = Stage.Upstairs;
        CameraReplay screen = CameraReplay.Instance;
        float takes = 0f;
        if (screen != null)
            takes = isLbw ? screen.ShowTracking(lbw, tracking) : screen.ShowReview(shot);
        if (takes <= 0f && !isLbw)
        {
            Finish();   // nothing to look at
            return;
        }
        decideAt = Time.time + Mathf.Max(takes, 1.5f);
        Shown?.Invoke(new Notice
        {
            title = isLbw ? "REVIEW" : "THIRD UMPIRE",
            caption = isLbw ? (side == eReviewSide.Batting ? "The batter has asked" : "The bowling side has asked") : "Checking",
            signal = UmpireSignal.None,
            upstairs = true,
        });
    }

    /// Back from upstairs.
    private void Answer()
    {
        CameraReplay.Instance?.EndReview();
        if (reviewed)
        {
            bool given = isOut;
            isOut = tracking.Out(given);
            Reviews.Used(side, isOut != given, tracking.OnUmpiresCall);
            whyNot = (isOut != given ? "Decision changed: " : "Decision stands: ") + tracking.Because(isOut).ToLowerInvariant();
            if (isOut)
                Dismissals.Give(eHowOut.Lbw);
            else
                Dismissals.Clear();
            Debug.Log($"[Appeal] review: {(isOut ? "out" : "not out")}, {whyNot}; {Reviews.Batting} batting and {Reviews.Fielding} fielding left");
        }
        Finish();
    }

    private void Finish()
    {
        stage = Stage.None;
        Action next = then;
        then = null;
        // Out is shown and signalled as the wicket is scored, right after this.
        Shown?.Invoke(isOut ? new Notice { title = "OUT", caption = reviewed ? whyNot : "" }
                            : new Notice { title = "NOT OUT", caption = whyNot, signal = UmpireSignal.NotOut });
        Decided?.Invoke(isOut, isOut ? "" : whyNot);
        next?.Invoke();
    }
}
