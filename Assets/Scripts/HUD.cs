using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public partial class HUD : MonoBehaviour
{
    [SerializeField]
    protected TMPro.TextMeshProUGUI txtScore;
    [SerializeField]
    protected TMPro.TextMeshProUGUI txtRunRate;
    [SerializeField]
    protected TMPro.TextMeshProUGUI txtBatsman1;
    [SerializeField]
    protected TMPro.TextMeshProUGUI txtBatsman2;
    [SerializeField]
    protected TMPro.TextMeshProUGUI txtBatsman1Score;
    [SerializeField]
    protected TMPro.TextMeshProUGUI txtBatsman2Score;

    [SerializeField]
    protected TMPro.TextMeshProUGUI txtOvers;
    [SerializeField]
    protected TMPro.TextMeshProUGUI txtBowler;
    [SerializeField]
    protected TMPro.TextMeshProUGUI txtBowlerStyle;
    [SerializeField]
    protected TMPro.TextMeshProUGUI txtBalls;
    [SerializeField]
    public TMPro.TextMeshProUGUI txtVersion;


    public static HUD Instance = null;

    [Tooltip("The quick-play sides' names (Resources/Data/QuickPlayTeams).")]
    [SerializeField] private TeamSheet teams;

    public int Runs;
    public int Wickets;
    public int Overs;
    public int Balls;

    public int TotalOvers;

    public List<string> BowledBalls;

    public List<Batsman> Batsmen;
    public Batsman CurrentBatsman;
    public Batsman CurrentRunner;
    public int NextBatsmanIndex;

    public List<Bowler> Bowlers;
    public Bowler CurrentBowler;
    public int NextBowlerIndex;

    public float RunRate { get
                            {
                                if (Overs == 0 && Balls == 0) return 0f;
                                else return (float)Runs / ((float)Overs + ((float)Balls / 6.0f));
                            }
                           set {}
                         }

    /// When the shot (or the byes) started, in game time: pausing mid-chase must not add runs.
    private float StartOfShot;


    // Start is called before the first frame update
    void Start()
    {
        if (HUD.Instance == null)
            HUD.Instance = this;

        Main.Instance.onGameStateChanged += HandleGameState;
        Main.Instance.onGameStateChanged += AnnounceBall;   // after HandleGameState has scored it
        Bat.ShotStruck += ShowShot;
        KeepInside();

        Reset();
    }

    /// Overs come from GameSettings, which the Splash main menu sets on the Quick Match row.
    /// The explicit parameter is kept for callers that want to override it.
    public void Reset(int totalOvers = -1)
    {
        if (totalOvers < 0)
            totalOvers = GameSettings.Overs;

        Runs = 0;
        Wickets = 0;
        Overs = 0;
        Balls = 0;

        TotalOvers = totalOvers;
        BowledBalls = new List<string>();

        Batsmen = new List<Batsman>();
        foreach (string name in teams.batters)
            Batsmen.Add(new Batsman(name));
        CurrentBatsman = Batsmen[0];
        CurrentRunner = Batsmen[1];
        NextBatsmanIndex = 2;

        List<Bowler> before = Bowlers;
        Bowlers = new List<Bowler>();
        // Who bowls when is the captain's (BowlingAttack.PickNextBowler), not the order of the list.
        foreach (TeamSheet.BowlerEntry entry in teams.bowlers)
        {
            Bowler bo = new Bowler(entry.name, entry.kind);
            Bowlers.Add(bo);
            AnimatedBowler.Instance.myBowlers.data.Add(AnimatedBowler.Instance.configs.data[((int)bo.Type) - 1]);
        }
        KeepActions(before, Bowlers);
        BowlingAttack.NewInnings();
        NoBalls.NewInnings();
        int opener = BowlingAttack.PickNextBowler(Bowlers, null, 0, TotalOvers, () => Random.value);
        CurrentBowler = Bowlers[Mathf.Max(0, opener)];
        //CurrentBowler = Bowlers[2];               // QWERTYUIOP
        Main.Instance.swingType = CurrentBowler.Type;
        UpdateKeeperPosition();
        AnimatedBowler.Instance.UpdateInfo(Bowlers.IndexOf(CurrentBowler));
        NextBowlerIndex = Bowlers.IndexOf(CurrentBowler);

        
        UpdateUI();
    }

    public void OnDestroy()
    {
        Bat.ShotStruck -= ShowShot;
        if (Main.Instance != null)
        {
            Main.Instance.onGameStateChanged -= HandleGameState;
            Main.Instance.onGameStateChanged -= AnnounceBall;
        }
    }

    // Update is called once per frame
    private bool keeperMovePending;

    void HandleGameState()
    {
        eGameState st = Main.Instance.gameState;
        if (st == eGameState.InGame_SelectDelivery && keeperMovePending)
        {
            keeperMovePending = false;
            UpdateKeeperPosition();
        }
        // A ball that beat the keeper, played on (Extras): byes, or runs added to a wide.
        if (Extras.InPlay && (st == eGameState.InGame_BallFielded || st == eGameState.InGame_BallPastBoundary))
        {
            AddExtras(st == eGameState.InGame_BallPastBoundary ? 4 : RunsForTime());
            UpdateUI();
            return;
        }
        if(st == eGameState.InGame_BallFielded)
        {
            // first check, if it bounced or not
            if(!Main.Instance.theBallScript.bounced)
            {
                // It if didnt bounce, it is a catch
                AddRuns(-1);
            }
            else
            {
                float seconds = Time.time - StartOfShot;
                //Debug.Log("SHOT TIMER: " + seconds.ToString());
                // A watched partner's ball scores as his drawn outcome (PartnerScore), like a simulated one.
                if (PartnerScore.Armed)
                    AddPinned(PartnerScore.Fielded(RunsForTime()));
                else if (seconds < 2f)
                    AddRuns(0);
                else if (seconds < 4.5f)
                    AddRuns(1);
                else if (seconds < 7.5f)
                    AddRuns(2);
                else if (seconds < 11f)
                    AddRuns(3);
                else
                    AddRuns(4);
            }

            UpdateUI();
        }
        if(st == eGameState.InGame_BallMissed)
        {
            // Ball was missed: possible outcomes - LBW or stumped, dot ball, wide(s) or bye(s)
            if (Dismissals.Pending != eHowOut.None)
            {
                AddRuns(-1);
            }
            else if (Main.Instance.theBallScript.wide)
            {
                AddRuns(10);
            }
            else if (PartnerScore.Armed)
            {
                AddPinned(PartnerScore.Missed());
            }
            else
            {
                AddRuns(0);
            }
            

            UpdateUI();
        }
        if(st == eGameState.InGame_BallPastBoundary)
        {
            // first check, if it bounced or not
            if (!Main.Instance.theBallScript.bounced)
            {
                // it if didn't bounce, it is a six
                AddRuns(6);
            }
            else
            {
                AddRuns(4);
            }

            UpdateUI();
        }
        if(st == eGameState.InGame_Bowled)
        {
            Dismissals.Clear();   // off his pads and onto the stumps is bowled, whatever the umpire thought
            AddRuns(-1);

            UpdateUI();
        }
        if(st == eGameState.InGame_BallHit)
        {
            //start track of time till ball gets fielded
            StartOfShot = Time.time;
        }
    }

    /// Runs the batters take while the ball is fielded, by how long that took (as for a shot).
    int RunsForTime()
    {
        float seconds = Time.time - StartOfShot;
        return seconds < 2f ? 0 : seconds < 4.5f ? 1 : seconds < 7.5f ? 2 : seconds < 11f ? 3 : 4;
    }

    /// Byes (a legal ball: it counts in the over, "2b" in the recent balls; "2lb" off his legs) or, off a wide, runs
    /// added to that wide ("3wd"). Extras go to the team, never to the batter.
    void AddExtras(int runs)
    {
        // Byes off a no-ball are no-ball extras: still not one of the six (NoBalls).
        if (NoBalls.Called)
        {
            ScoreNoBall(runs, true);
            return;
        }
        CreditExtras(runs);
        Runs += runs;
        if (runs % 2 == 1)
            SwitchBatsmen();
        if (Extras.OnWide)
        {
            int last = BowledBalls.Count - 1;
            if (last >= 0 && BowledBalls[last] == "wd" && runs > 0)
                BowledBalls[last] = $"{1 + runs}wd";
            return;
        }
        IncrementBalls();
        BowledBalls.Add(runs == 0 ? "*" : Extras.OffBody ? $"{runs}lb" : $"{runs}b");
    }

    /// A watched partner's ball as PartnerScore pinned it: a wicket it gave is a run out (not the
    /// bowler's) or a nick to the keeper, named as such on the scorecard line.
    void AddPinned(int code)
    {
        int wickets = Wickets;
        Bowler bowling = CurrentBowler;
        AddRuns(code);
        if (code != -1 || Wickets == wickets || string.IsNullOrEmpty(PartnerScore.LastHow) || pendingOut == null)
            return;
        bool runOut = PartnerScore.LastHow == "run out";
        if (runOut && bowling != null && bowling.Wickets > 0)
            bowling.Wickets--;
        string how = runOut ? "run out" : $"c wk b {(bowling != null ? bowling.Name : "")}";
        LastDismissal = $"{pendingOut.Name} {how}  {pendingOut.Runs} ({pendingOut.Balls})";
    }

    // Note: -1 runs is a wicket
    void AddRuns(int runs)
    {
        // Not out off a no-ball or a free hit (NoBalls): a catch is just the runs they ran, the
        // ball that hit the stumps a dot.
        if (runs == -1 && NoBalls.Protected)
            runs = Main.Instance != null && Main.Instance.gameState == eGameState.InGame_Bowled ? 0 : RunsForTime();
        if (NoBalls.Called)
        {
            ScoreNoBall(runs == 10 ? 0 : runs, false);
            return;
        }
        NoBalls.Scored(runs == 10);
        Credit(runs);
        switch(runs)
        {
            // Current batsman is out
            case -1:
                {
                    IncrementRuns(0);
                    LastDismissal = Dismissal(CurrentBatsman);
                    pendingOut = CurrentBatsman;   // HUD.BatterOut, once the ball is in the book (HUDCareer)
                    IncrementWickets();
                    IncrementBalls();

                    BowledBalls.Add("W");
                }
                break;
            // Dot ball 
            case 0:
                {
                    IncrementRuns(0);
                    IncrementBalls();

                    BowledBalls.Add("*");
                }
                break;
            // Runs scored, and batsmen switch
            case 1:
            case 3:
                {
                    IncrementRuns(runs);
                    SwitchBatsmen();
                    IncrementBalls();

                    BowledBalls.Add(runs.ToString());
                }
                break;
            // Runs scored, but no switch
            case 2:
            case 4:
            case 6:
                {
                    IncrementRuns(runs);
                    IncrementBalls();

                    BowledBalls.Add(runs.ToString());
                }
                break;
            case 10:
                {
                    // A wide is an extra: the team's run, not the batter's (it was credited to him).
                    Runs += 1;
                    BowledBalls.Add("wd");
                }
                break;
        }
    }

    void SwitchBatsmen()
    {
        Batsman tmp = CurrentBatsman;
        CurrentBatsman = CurrentRunner;
        CurrentRunner = tmp;
    }

    /// Bring the next bowler on now (the between-balls "Change Bowler" option).
    public void ChangeBowler()
    {
        // Mid-over: the captain's pick for this over, but the over is not done.
        int pick = BowlingAttack.PickNextBowler(Bowlers, CurrentBowler, Overs, TotalOvers, () => Random.value);
        NextBowlerIndex = pick >= 0 ? pick : (NextBowlerIndex + 1) % Bowlers.Count;
        SetBowler(NextBowlerIndex);
        UpdateUI();
    }

    /// Bring on a specific bowler by index (used by Local Pass-and-Play from the laptop bowler).
    public void SelectBowlerByIndex(int index)
    {
        if (Bowlers == null || Bowlers.Count == 0)
            return;
        index = Mathf.Clamp(index, 0, Bowlers.Count - 1);
        NextBowlerIndex = index;
        SetBowler(index);
        UpdateUI();
    }

    /// Bring on the first bowler of this type (the settings panel's bowler selector). The usual
    /// rotation carries on from them at the end of the over.
    public void SelectBowlerOfType(eSwingType type)
    {
        int index = Bowlers.FindIndex(b => b.Type == type);
        if (index < 0 || Bowlers[index] == CurrentBowler)
            return;
        NextBowlerIndex = index;
        SetBowler(index);
        UpdateUI();
    }

    /// A struck ball, for the last-shot card. Subscribe to Bat.ShotStruck with this.
    public void ShowShot(ShotInfo info)
    {
        if (ShotCard.Instance != null)
            ShotCard.Instance.ShowShot(info);
    }

    /// The captain's bowling change (BowlingAttack.PickNextBowler): it used to be the next in the
    /// list, so every innings bowled the same order of types.
    void SelectNextBowler()
    {
        BowlingAttack.OverDone(CurrentBowler);
        int pick = BowlingAttack.PickNextBowler(Bowlers, CurrentBowler, Overs, TotalOvers, () => Random.value);
        NextBowlerIndex = pick >= 0 ? pick : (NextBowlerIndex + 1) % Bowlers.Count;
        SetBowler(NextBowlerIndex);
    }

    void SetBowler(int index)
    {
        CurrentBowler = Bowlers[index];
        Main.Instance.swingType = CurrentBowler.Type;
        // The keeper moves up or back for the new bowler at the start of his first ball - not now,
        // when (end of an over) he may be holding the ball or throwing it on: moved now, he
        // teleported 5-12 m with it and a throw in his wind-up never came (review).
        keeperMovePending = true;
        AnimatedBowler.Instance.UpdateInfo(index);
    }

    void UpdateKeeperPosition()
    {
        switch (Main.Instance.swingType)
        {
            case eSwingType.Pace:
                {
                    Main.Instance.theKeeper.transform.position = Constants.KeeperPositionFast;
                }
                break;
            case eSwingType.InSwing:
                {
                    Main.Instance.theKeeper.transform.position = Constants.KeeperPositionMedium;
                }
                break;
            case eSwingType.OutSwing:
                {
                    Main.Instance.theKeeper.transform.position = Constants.KeeperPositionMedium;
                }
                break;
            case eSwingType.OffSpin:
                {
                    Main.Instance.theKeeper.transform.position = Constants.KeeperPositionSlow;
                }
                break;
            case eSwingType.LegSpin:
                {
                    Main.Instance.theKeeper.transform.position = Constants.KeeperPositionSlow;
                }
                break;
            default:
                {
                    Main.Instance.theKeeper.transform.position = Constants.KeeperPositionMedium;
                }
                break;
        }
    }

    void IncrementRuns(int runs)
    {
        CurrentBatsman.Runs += runs;
        Runs += runs;
    }

    void IncrementBalls()
    {
        Balls++;
        if (Balls >= 6)
        {
            Balls = 0;
            Overs++;

            // switch batsmen
            SwitchBatsmen();

            // switch bowlers
            SelectNextBowler();

            // If overs are done!
            if (Overs == TotalOvers)
            {
                Debug.LogWarning("MATCH DONE!!!!");
            }
        }
    }

    void IncrementWickets()
    {
        // Select next batsman
        CurrentBatsman = Batsmen[NextBatsmanIndex];

        // Update wickets count
        Wickets++;

        // Now set the index for future use
        NextBatsmanIndex++;

        if (NextBatsmanIndex > 10)
        {
            NextBatsmanIndex = 0;
            // All Out!!
            Debug.LogWarning("GAME OVER!! ALL OUT");
        }
    }

    public void UpdateUI()
    {
        // Every ball scored ends here: the wicket and the change of strike, if any (HUDCareer).
        RaiseScoreEvents();
        // The stadium scoreboard (Tools > CricketVR > Build Stadium Scoreboard lays it out): big
        // white figures on a dark board, labels in grey, so it reads from the crease, 95 m away
        // (2026-11-05: "the text is not visible at all" - it was black on white, small).
        txtBalls.text = ThisOver();
        txtScore.text = Runs.ToString() + "/" + Wickets.ToString();
        // Two decimals ("6.8571429" was far too long), then where the match is (MatchFlow):
        // "Need 23 off 14 · RRR 9.9", "Over 3 of 5".
        txtRunRate.text = $"<color=#98A2B3>RR</color> {RunRate:F2}" +
                          (string.IsNullOrEmpty(MatchFlow.Status) ? "" : $"   <color=#98A2B3>·</color>   {MatchFlow.Status}");
        txtBatsman1.text = CurrentBatsman.Name + "<color=#FFD34D> *</color>";
        txtBatsman1Score.text = RunsAndBalls(CurrentBatsman);
        txtBatsman2.text = CurrentRunner.Name;
        txtBatsman2Score.text = RunsAndBalls(CurrentRunner);

        // A Test innings has no limit to show (FormatRules).
        txtOvers.text = FormatRules.IsTest(TotalOvers) ? $"{Overs}.{Balls}<size=60%><color=#98A2B3> ov</color></size>"
                                                       : $"{Overs}.{Balls}<size=60%><color=#98A2B3> / {TotalOvers} ov</color></size>";
        txtBowler.text = CurrentBowler.Name;
        // How he bowls and his figures - the captain's plan was more than a scoreboard should say.
        bool leftArm = AnimatedBowler.Instance != null && AnimatedBowler.Instance.WillBowlLeftArm(CurrentBowler);
        txtBowlerStyle.text = $"<color=#98A2B3>{BowlerArm.KindName(CurrentBowler.Kind, leftArm)}</color>   {Figures(CurrentBowler)}";

        if (ShotCard.Instance != null)
            ShotCard.Instance.SetScore(Runs, Wickets, Overs, Balls, BowledBalls);
    }
}
