/// What a visit to the nets is for: free practice (nothing measured, the game as it always was),
/// the career player's 30-ball trial, or measured practice for the career player.
public enum eNetsMode { Free, Trial, Practice, Drill }

/// <summary>
/// The career's reason for being in the nets, set from the career hub before the Nets scene loads
/// and read there by NetsTrial (statics survive the scene load, like MatchSetup's). Free practice
/// from the main menu leaves Mode at Free and nothing career-related runs.
/// </summary>
public static class NetsSession
{
    public const string NetsScene = "Nets", SplashScene = "Splash";
    /// Deliveries in the trial (five overs: one of each kind of bowler, then a mix).
    public const int TrialBalls = 30;

    public static eNetsMode Mode { get; private set; } = eNetsMode.Free;

    /// A career session is running in the nets (a slot is active and the mode is not Free).
    public static bool Career => Mode != eNetsMode.Free && CareerSaves.Current != null;

    /// Counting deliveries faced so far in this trial (kept across a restart of the scene).
    public static int TrialIndex;

    /// Coming back to Splash, open the career hub (set when a career session ends, however it ends).
    public static bool ReturnToHub;
    /// The trial just finished (the hub shows its result once), or null.
    public static RatingSet TrialResult;

    /// The drill being run (Mode Drill), its attempt number, the ratings when it began, and its
    /// result once finished (kept for the hub after the session ends; DrillRecorded: in the career).
    public static eDrill Drill { get; private set; }
    public static int DrillAttempt { get; private set; }
    public static RatingSet DrillStartRatings;
    public static DrillResult LastDrill;
    public static bool DrillRecorded;

    public static void BeginDrill(eDrill d, int attempt, RatingSet before)
    {
        Mode = eNetsMode.Drill;
        Drill = d;
        DrillAttempt = attempt;
        TrialIndex = 0;
        DrillStartRatings = before?.Clone();
        LastDrill = null;
        DrillRecorded = false;
        SceneFader.Load(NetsScene);
    }

    public static void BeginTrial()
    {
        Drill = eDrill.None;
        Mode = eNetsMode.Trial;
        TrialIndex = 0;
        TrialResult = null;
        SceneFader.Load(NetsScene);
    }

    /// Open practice from the home page's Nets: no career session, nothing measured (OpenNets).
    public static void BeginFree()
    {
        Drill = eDrill.None;
        Mode = eNetsMode.Free;
        TrialIndex = 0;
        SceneFader.Load(NetsScene);
    }

    public static void BeginPractice()
    {
        Drill = eDrill.None;
        Mode = eNetsMode.Practice;
        SceneFader.Load(NetsScene);
    }

    /// The session is over (finished or left): back to free nets for next time, hub on return.
    public static void End(RatingSet trialResult = null)
    {
        leftPending = false;
        if (Mode != eNetsMode.Free)
            ReturnToHub = true;
        if (trialResult != null)
            TrialResult = trialResult;
        Mode = eNetsMode.Free;
        Drill = eDrill.None;
        TrialIndex = 0;
    }

    /// The nets scene is going away before the session ended. A restart of the nets (Settings >
    /// Restart reloads the scene) carries on with the session - the trial picks up at the same ball;
    /// any other scene ends it. Either way the hub is wanted on the way back to Splash, so that is
    /// set now (Splash's menu may read it before its sceneLoaded comes round).
    public static void Left(RatingSet trialResult = null)
    {
        if (Mode == eNetsMode.Free)
            return;
        ReturnToHub = true;
        if (trialResult != null)
            TrialResult = trialResult;
        leftPending = true;
    }

    private static bool leftPending;

    [UnityEngine.RuntimeInitializeOnLoadMethod(UnityEngine.RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -= OnSceneLoaded;
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += OnSceneLoaded;
        leftPending = false;
    }

    private static void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
    {
        if (!leftPending)
            return;
        leftPending = false;
        if (scene.name == NetsScene)
            ReturnToHub = false;          // the nets again: still in the session
        else
        {
            Mode = eNetsMode.Free;
            Drill = eDrill.None;
            TrialIndex = 0;
        }
    }

    /// Tests.
    public static void ResetForTests()
    {
        Mode = eNetsMode.Free;
        TrialIndex = 0;
        ReturnToHub = false;
        TrialResult = null;
        leftPending = false;
        Drill = eDrill.None;
        DrillAttempt = 0;
        DrillStartRatings = null;
        LastDrill = null;
        DrillRecorded = false;
    }
}
