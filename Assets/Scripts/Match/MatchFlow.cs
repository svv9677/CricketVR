using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// The match as a match: it starts with the overs and the target (a chase) from Match Setup, and
/// ends - when the overs are bowled, the batting side is all out, or the target is reached - with
/// a result card (the score, the result, the boundaries) and then, on Home (A), to the Splash menu, where
/// the full result is shown (MatchResultScreen). No more balls can be started once it is over
/// (Main.StartNextBall, NextBallMenu).
///
/// The other side is the AI (AIInnings): in a chase it has batted first and set the target; setting
/// a total, it chases what the player made once the innings is over, and the result is decided by
/// that chase (shown over by over on the result screen at home).
///
/// HUD shows the state of the match beside the run rate (Status): "Need 23 off 14 · RRR 9.9" in a
/// chase, "Over 3 of 5 · AI chases" otherwise.
///
/// A Test (MatchFormat) is its own flow: two innings a side, cards between them (MatchFlowTest).
///
/// A component on CricketVR's Systems, like OverBreak; its card is the ResultCard prefab
/// (CardPrefabBuilder), in the next-ball card's look, working the same (laser or A).
/// </summary>
public partial class MatchFlow : MonoBehaviour
{
    private const string MatchScene = "CricketVR", HomeScene = "Splash";
    private const string CardResource = "Prefabs/UI/ResultCard";
    private const float Ahead = 1.5f, Below = 0.1f, Bigger = 1.25f;

    public static bool Over { get; private set; }
    /// The target in a chase; 0 when setting a total.
    public static int Target { get; private set; }
    /// A Test's second and third innings: how far ahead the player's side is (negative behind),
    /// for a board that has no room for the status line (ClubScoreboard). Null otherwise.
    public static int? Lead { get; private set; }
    public static string Status { get; private set; }
    /// The AI's first innings, in a chase (null when the player bats first).
    public static AIInnings.Result AIFirst { get; private set; }

    // ---- What a career match changes (CareerMatch sets these before the scene loads; Build does
    // not touch them, so the career clears them itself with ClearOverrides). Inert when unset.

    /// Plays the other side's innings in place of AIInnings.Play (overs, target, level, rng), in
    /// both places: the target in a chase (Start) and the AI's chase of the player's total (End).
    public static System.Func<int, int, eBowlingLevel, System.Random, AIInnings.Result> AIInningsOverride;
    /// False: End keeps the match out of the Quick Match history and asks for no result screen at
    /// home (MatchHistory.Add and ResultPending), so the career's own result screen comes up.
    public static bool KeepHistory = true;
    /// Raised in End once the result is decided, before the card: the record (not added to the
    /// history when KeepHistory is false), the AI innings that decided it (its first innings in a
    /// chase, its chase otherwise; null if there was none), and the result line.
    public static event System.Action<MatchHistory.Record, AIInnings.Result, string> Ended;
    /// An extra line at the end of the result card's body, when not empty.
    public static string CardNote;
    /// What the other side and the player's side are called on the card and the status line (the two
    /// teams' short names in a Quick Match, "AI" and "You" without teams; the career's two sides by name).
    public static string OpponentName = "AI", YourName = "You";
    /// A career chase's target when rain revised it (0: the AI's runs + 1). Cleared by ClearOverrides.
    public static int TargetOverride;

    /// How many legal balls have been bowled on this pitch in this match, whoever batted (PitchWear).
    public static int BallsOnPitch
    {
        get
        {
            HUD hud = HUD.Instance;
            int live = hud != null ? hud.Overs * 6 + hud.Balls : 0;
            var local = CricketVR.LocalMatch.LocalMatchSession.Active ? CricketVR.LocalMatch.LocalMatchSession.Machine?.State : null;
            if (local != null)
                return live + (local.inningsNumber > 1 ? local.innings1.overs * 6 + local.innings1.balls : 0) +
                       (local.inningsNumber > 2 ? local.innings2.overs * 6 + local.innings2.balls : 0);
            if (instance != null && Test)
                return live + instance.matchBalls;
            return live + (AIFirst != null ? AIFirst.balls : 0);
        }
    }

    /// The status line again now (a career match's simulated balls change the score without a
    /// state change, so the line would wait for the next real ball). Does not check for the end.
    public static void RefreshStatus()
    {
        if (instance != null)
            instance.UpdateStatus();
    }

    /// Back to a normal match: no override, history kept, no listeners on Ended, no card note.
    public static void ClearOverrides()
    {
        AIInningsOverride = null;
        KeepHistory = true;
        Ended = null;
        CardNote = null;
        OpponentName = "AI";
        YourName = "You";
        TargetOverride = 0;
    }

    private static MatchFlow instance;
    private System.Random rng;

    private GameObject card;
    private TMP_Text heading, body;
    private Vector3 baseScale;
    private float overAt;
    private bool subscribed, leaving;

    // Per-scene static state, reset as each scene loads. The system itself is a component under the
    // scene's Systems object (SceneSystem).
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnLoaded;
        SceneManager.sceneLoaded += OnLoaded;
        OnLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    private static void OnLoaded(Scene scene, LoadSceneMode mode)
    {
        Over = false;
        Status = null;
        Target = 0;
        Lead = null;
        AIFirst = null;
        Test = false;
    }

    private void Start()
    {
        instance = this;
        rng = new System.Random(System.Environment.TickCount);
        if (CricketVR.LocalMatch.LocalMatchSession.Active)
        {
            // Local Pass-and-Play (VR Batter vs WebGL Bowler): LocalMatchVRBridge drives both innings,
            // target display, role swaps, and optional Super Over instead of an AI innings.
            var st = CricketVR.LocalMatch.LocalMatchSession.Machine?.State;
            Target = st != null ? st.target : 0;
            UpdateStatus();
            return;
        }
        if (!CareerMatchSession.Active)
        {
            bool real = MatchSides.Now(out SquadTeam yours, out SquadTeam theirs);
            YourName = real ? yours.code : "You";
            OpponentName = real ? theirs.code : "AI";
        }
        if (IsTestMatch())
            TestStart();   // two innings a side (MatchFlowTest)
        else if (MatchFormat.IsLastOver && !CareerMatchSession.Active)
            Target = LastOver.Target(MatchSetup.Bowling, rng);   // no innings behind it, just the over
        else if (MatchSetup.Type == eMatchType.Chase)
        {
            AIFirst = PlayAI(GameSettings.Overs, 0, MatchSetup.Bowling, rng);
            Target = TargetOverride > 0 ? TargetOverride : AIFirst.runs + 1;
        }
        else
            Target = 0;
        if (Main.Instance != null)
        {
            Main.Instance.onGameStateChanged += OnGameState;
            subscribed = true;
        }
        UpdateStatus();
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
        if (subscribed && Main.Instance != null)
            Main.Instance.onGameStateChanged -= OnGameState;
    }

    /// The other side's innings: the career's (AIInningsOverride) when it has one.
    private static AIInnings.Result PlayAI(int overs, int target, eBowlingLevel level, System.Random random) =>
        AIInningsOverride != null ? AIInningsOverride(overs, target, level, random) : AIInnings.Play(overs, target, level, random);

    private void OnGameState()
    {
        eGameState s = Main.Instance.gameState;
        if (s == eGameState.InGame_ResetToReady || s == eGameState.InGame_Ready)
            Check();
    }

    /// End the match now if it is over - for balls scored without a change of state (a career
    /// match's simulated balls, HUD.ScoreSimulatedBall), which OnGameState never sees.
    public static void CheckFinished()
    {
        if (instance != null)
            instance.Check();
    }

    private void Check()
    {
        if (Over || CricketVR.LocalMatch.LocalMatchSession.Active)
            return;
        if (Test)
        {
            if (HUD.Instance != null)
                TestCheck(HUD.Instance);
            return;
        }
        UpdateStatus();
        HUD hud = HUD.Instance;
        if (hud != null && Finished(hud, out string result))
            End(hud, result);
    }

    /// The match is over, and how it ended.
    private bool Finished(HUD hud, out string result)
    {
        int balls = hud.Overs * 6 + hud.Balls, total = hud.TotalOvers * 6;
        bool chase = Target > 0;
        if (chase && hud.Runs >= Target)
        {
            int left = 10 - hud.Wickets;
            result = $"Won by {left} wicket{(left == 1 ? "" : "s")} ({total - balls} ball{(total - balls == 1 ? "" : "s")} left)";
            return true;
        }
        bool allOut = hud.Wickets >= 10, oversDone = total > 0 && balls >= total;
        if (!allOut && !oversDone)
        {
            result = null;
            return false;
        }
        if (chase)
        {
            int short_ = Target - 1 - hud.Runs;
            result = short_ == 0 ? "Match tied" : $"Lost by {short_} run{(short_ == 1 ? "" : "s")}";
        }
        else
            result = allOut ? "All out" : "Innings complete";
        return true;
    }

    private void UpdateStatus()
    {
        HUD hud = HUD.Instance;
        if (hud == null)
            return;
        if (Test)
        {
            UpdateTestStatus(hud);
            return;
        }
        int balls = hud.Overs * 6 + hud.Balls, total = hud.TotalOvers * 6;
        if (Target > 0)
        {
            int need = Mathf.Max(0, Target - hud.Runs), left = Mathf.Max(0, total - balls);
            Status = $"Need {need} off {left}" + (left > 0 ? $" · RRR {need * 6f / left:0.0}" : "");
        }
        else
            Status = total > 0 ? $"Over {Mathf.Min(hud.Overs + 1, hud.TotalOvers)} of {hud.TotalOvers} · {OpponentName} chases" : null;
        hud.UpdateUI();
    }

    private void End(HUD hud, string result)
    {
        Over = true;
        overAt = Time.time;
        AIInnings.Result aiChase = null;
        if (Target == 0)
        {
            // Batted first: now the AI chases it.
            aiChase = PlayAI(hud.TotalOvers, hud.Runs + 1, MatchSetup.Bowling, rng);
            result = AIInnings.ChaseResult(aiChase, out _, out _, OpponentName, YourName);
        }
        MatchHistory.Record r = Record(hud, result);
        AddAI(r, aiChase ?? AIFirst, aiChase != null);
        if (KeepHistory)
            MatchHistory.Add(r);
        Status = result;
        hud.UpdateUI();
        Debug.Log($"[MatchFlow] {r.Score} in {r.OversText} overs: {result}");
        // The card below names the other side; a listener on Ended may clear the overrides.
        string opponent = OpponentName;
        Ended?.Invoke(r, aiChase ?? AIFirst, result);
        if (!BuildCard())
            return;
        string text;
        if (aiChase != null)
        {
            // The chase is shown at home, over by over: here, only what the AI needs.
            CardText.Set(heading, "Innings over");
            text = $"{CardText.Title(r.Score)}  {CardText.Caption($"({r.OversText} overs)")}\n" +
                   $"{(opponent == "AI" ? "The AI needs" : opponent + " need")} {r.runs + 1} to win\n" +
                   CardText.Caption($"Fours {r.fours}   Sixes {r.sixes}   Run rate {r.RunRate:0.00}{(KeepHistory ? "   · watch the chase at home" : "")}");
        }
        else
        {
            CardText.Set(heading, r.Won ? $"<color={CardText.Win}>You won</color>"
                                : !r.tied ? "<color=#FF6B4A>Match lost</color>"
                                : "Match tied");
            text = $"{CardText.Title(r.Score)}  {CardText.Caption($"({r.OversText} overs)")}\n" +
                   $"{result}\n" +
                   CardText.Caption($"Target {Target}   Fours {r.fours}   Sixes {r.sixes}   Run rate {r.RunRate:0.00}");
        }
        if (!string.IsNullOrEmpty(CardNote))
            text += "\n" + CardNote;
        CardText.Set(body, text);
        Place();
        card.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)card.transform);
    }

    /// The AI's innings onto the record, and who won.
    private static void AddAI(MatchHistory.Record r, AIInnings.Result ai, bool chased)
    {
        if (ai == null)
            return;
        r.hasAI = true;
        r.aiChased = chased;
        r.aiRuns = ai.runs; r.aiWickets = ai.wickets; r.aiBalls = ai.balls; r.aiTarget = ai.target;
        r.aiOverRuns.AddRange(ai.overRuns);
        r.aiOverWickets.AddRange(ai.overWickets);
        if (chased)
        {
            AIInnings.ChaseResult(ai, out r.won, out r.tied);
        }
        else
        {
            r.won = r.runs >= r.target;
            r.tied = r.runs == r.target - 1 && r.result == "Match tied";
        }
    }

    private static MatchHistory.Record Record(HUD hud, string result)
    {
        var r = new MatchHistory.Record
        {
            runs = hud.Runs, wickets = hud.Wickets, balls = hud.Overs * 6 + hud.Balls, overs = hud.TotalOvers,
            target = Target, bowling = (int)MatchSetup.Bowling, pitch = (int)MatchSetup.Pitch,
            result = result, when = System.DateTime.Now.ToString("d MMM, HH:mm"),
        };
        if (hud.BowledBalls != null)
            foreach (string b in hud.BowledBalls)
            {
                if (b == "4") r.fours++;
                else if (b == "6") r.sixes++;
                else if (b == "*") r.dots++;
                else if (b.TrimEnd('W').EndsWith("wd")) r.wides++;
            }
        return r;
    }

    private void Update()
    {
        if (betweenInnings)
        {
            // Between a Test's innings: A (or the card's button) goes on to the next.
            if (Main.Instance != null && Main.Instance.GetButton(XRButton.A) && Time.time - overAt > 1f)
                ContinueTest();
            return;
        }
        if (!Over || leaving)
            return;
        // Home on Home (A or the button) only: it went on its own after 12 s (2026-11-09: "I should
        // not be waiting for anything. Everything should be driven by clicks").
        bool pressed = Main.Instance != null && Main.Instance.GetButton(XRButton.A) && Time.time - overAt > 1f;
        if (pressed)
            GoHome();
    }

    private void GoHome()
    {
        leaving = true;
        if (card != null)
            card.SetActive(false);
        SceneFader.Load(HomeScene);
    }

    private void Place()
    {
        if (!MenuLayout.TryGetEye(out Vector3 eye, out Vector3 forward))
        {
            Transform head = Camera.main.transform;
            eye = head.position;
            forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            forward = forward.sqrMagnitude > 1e-4f ? forward.normalized : Vector3.left;
        }
        card.transform.SetPositionAndRotation(eye + forward * Ahead + Vector3.down * Below, Quaternion.LookRotation(forward, Vector3.up));
        card.transform.localScale = baseScale * Bigger;
    }

    /// The result card prefab (CardPrefabBuilder), made the first time it is needed: a heading, the
    /// result lines and one button, Home.
    private bool BuildCard()
    {
        if (card != null)
            return true;
        CardView view = CardView.Create(CardResource, transform);
        if (view == null)
            return false;
        card = view.gameObject;
        baseScale = card.transform.localScale;
        heading = view.Heading;
        body = view.Body;
        cardButtonLabel = view.ButtonLabel;
        view.Clicked += OnCardButton;
        OpenXRMenuInputModule.RegisterPanel(card);
        return true;
    }

    private TMP_Text cardButtonLabel;

    private void SetCardButton(string text)
    {
        if (cardButtonLabel != null)
            cardButtonLabel.text = text;
    }

    /// The card's one button: on to a Test's next innings, or home.
    private void OnCardButton()
    {
        if (betweenInnings)
            ContinueTest();
        else
            GoHome();
    }
}
