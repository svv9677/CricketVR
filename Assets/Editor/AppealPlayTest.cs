using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Appeals, stumpings and overthrows on real balls in Play mode in CricketVR: sends each ball where the
/// case needs it, then checks that the umpire was asked, that nothing was scored until he answered,
/// that the score is right and that the next ball comes.
///
/// Once Play mode is running:  AppealPlayTest.Run();  ...  AppealPlayTest.Done / .Log
/// </summary>
public static class AppealPlayTest
{
    private enum What { Stumped, JustOut, JustIn, Overthrow }
    private static readonly What[] cases = { What.Stumped, What.JustOut, What.JustIn, What.Overthrow };

    private const float Timeout = 40f;
    private const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly StringBuilder log = new StringBuilder();
    private static int called, at, phase, failures, runsBefore, wicketsBefore;
    private static float since, sentAt, askedAt, answeredAt, scoredAt;
    private static bool sent, answer, overthrown, again;
    private static string why, got;
    private static Vector3 rigHome;

    public static bool Done { get; private set; } = true;
    public static string Log => log.ToString();
    /// Set to a folder to save a picture of each appeal and overthrow.
    public static string PictureFolder;
    private static float pictureAt;

    public static void Run()
    {
        log.Clear();
        at = phase = failures = 0;
        Done = false;
        cameras = null;
        SetUpCameras();
        since = Time.time;
        HUD.BallScored -= Scored; HUD.BallScored += Scored;
        Appeal.Decided -= Decided; Appeal.Decided += Decided;
        EditorApplication.update -= Tick; EditorApplication.update += Tick;
    }

    private static void Scored(BallOutcome o) { got = o.Label; scoredAt = Time.time; }
    private static void Decided(bool isOut, string reason) { answeredAt = Time.time; answer = isOut; why = reason; }

    private static void Finish(string line)
    {
        log.AppendLine(line);
        HUD.BallScored -= Scored;
        Appeal.Decided -= Decided;
        EditorApplication.update -= Tick;
        Done = true;
    }

    private static void Tick()
    {
        if (!Application.isPlaying) { Finish("stopped: left Play mode"); return; }
        Main inst = Main.Instance;
        What c = cases[at];
        Transform rig = Object.FindFirstObjectByType<XRRigSetup>().transform;
        if (Time.time - since > Timeout)
        {
            Finish($"STUCK on {c}: state {inst.gameState}, asked {askedAt > 0f}, deciding {Appeal.Deciding}, kinematic {inst.theBallRigidBody.isKinematic}, holder '{inst.currentFielderName}'");
            return;
        }
        if (phase == 0)
        {
            if (inst.gameState != eGameState.InGame_Ready || RunView.Away)
                return;
            if (OverBreak.Showing)
                typeof(OverBreak).GetMethod("Close", Hidden)?.Invoke(Object.FindFirstObjectByType<OverBreak>(), null);
            if (OverBreak.Blocking || MatchGate.Blocking)
                return;
            NoBalls.NewInnings();
            runsBefore = HUD.Instance.Runs;
            wicketsBefore = HUD.Instance.Wickets;
            rigHome = rig.position;
            HUD.Instance.SelectBowlerOfKind(c == What.Stumped ? eBowlerKind.OffSpin : eBowlerKind.Fast);
            if (c == What.Stumped)
                rig.position += Vector3.left * 2.2f;   // down the pitch at it
            got = why = null;
            called = 0;
            sent = overthrown = again = false;
            askedAt = answeredAt = scoredAt = -1f;
            pictureAt = -1f;
            since = Time.time;
            inst.StartNextBall();
            phase = 1;
            return;
        }
        if (!sent && inst.gameState == eGameState.InGame_DeliverBallLoop)
            Send(inst, c);
        if (askedAt < 0f && Appeal.Deciding)
        {
            askedAt = Time.time;
            pictureAt = Time.time + 0.6f;
        }
        if (c != What.Stumped && sent)
            RunIt();
        if (pictureAt > 0f && Time.time > pictureAt)
        {
            pictureAt = -1f;
            Picture();
        }
        if (c == What.Stumped && got != null)
            rig.position = rigHome;
        if (got == null || inst.gameState != eGameState.InGame_Ready || RunView.Away)
            return;
        Judge(c);
        phase = 0;
        since = Time.time;
        if (++at >= cases.Length)
            Finish(failures == 0 ? "DONE: all as expected" : $"DONE: {failures} wrong");
    }

    /// Past him to the keeper, or hit into the field.
    private static void Send(Main inst, What c)
    {
        Rigidbody ball = inst.theBallRigidBody;
        Vector3 head = Camera.main.transform.position;
        if (ball.position.x < head.x - 2.2f)
            return;
        sent = true;
        sentAt = Time.time;
        NoBalls.NewInnings();
        if (c != What.Stumped)
        {
            float a = (at % 2 == 0 ? 60f : -65f) * Mathf.Deg2Rad;
            ball.linearVelocity = new Vector3(-Mathf.Cos(a), 0f, Mathf.Sin(a)) * 18f + Vector3.up;
            inst.theBallScript.bounced = false;
            inst.theBatScript.hasHitBall = true;
            inst.gameState = eGameState.InGame_BallHit;
            return;
        }
        inst.theBatScript.hasHitBall = true;   // the bat stays out of it
        ball.position = new Vector3(ball.position.x, 0.5f, head.z + 0.55f);
        ball.linearVelocity = new Vector3(19f, 1.2f, (0.25f - ball.position.z) / 8f * 19f);
    }

    /// One run on the throw, sure to be at the stumps and to miss; another off the overthrow.
    private static void RunIt()
    {
        RunPlay play = RunPlay.Instance;
        if (!play.Live)
            return;
        RunningRules rules = play.Rules;
        object phaseNow = typeof(RunPlay).GetField("phase", Hidden).GetValue(play);
        if (phaseNow.ToString() == "Throwing" && !rules.Running && !overthrown)
            rules.Call();   // one more, on the throw
        if (Time.time - sentAt > 1.2f && called < 2 && !rules.Running && !overthrown && play.CanCall)
        {
            called++;
            rules.Call();
        }
        if (cases[at] != What.Overthrow)
        {
            // To the man, and the batter a metre short of his ground, or just inside it, as he has it.
            FieldInfo atStumps = typeof(RunPlay).GetField("atStumps", Hidden);
            if (phaseNow.ToString() == "Flying" && typeof(RunPlay).GetField("receiver", Hidden).GetValue(play) != null)
                atStumps.SetValue(play, false);
            if (phaseNow.ToString() == "AtStumps" && rules.Running)
                typeof(RunningRules).GetProperty("Progress").SetValue(rules, 1f - (cases[at] == What.JustOut ? 1.8f : 0.7f) / RunningRules.Length);
            return;
        }
        if (phaseNow.ToString() == "Flying" && !overthrown)
        {
            typeof(RunPlay).GetField("atStumps", Hidden).SetValue(play, true);
            int seed = 0;
            do Random.InitState(++seed); while (Random.value < 0.95f);
            Random.InitState(seed);
        }
        if (play.Overthrow && !overthrown)
        {
            overthrown = true;
            pictureAt = Time.time + 0.8f;
        }
        if (overthrown && !again && !rules.Running && play.CanCall && (at % 2 == 1 || play.RunLooksOn))
        {
            again = true;
            rules.Call();
        }
    }

    private static void Judge(What c)
    {
        int runs = HUD.Instance.Runs - runsBefore, wickets = HUD.Instance.Wickets - wicketsBefore;
        bool asked = askedAt > 0f, waited = !asked || (answeredAt > askedAt + 1f && scoredAt >= answeredAt - 0.01f);
        string line;
        bool right;
        if (c == What.Overthrow)
        {
            right = overthrown && (wickets == 1 || runs >= 1);
            line = $"overthrow {overthrown}, ran again {again}, {runs} runs, {wickets} wkt";
        }
        else
        {
            right = waited && asked && answer == (c != What.JustIn) && wickets == (c == What.JustIn ? 0 : 1);
            line = $"asked {asked}, answered {(asked ? $"{(answer ? "out" : "not out: " + why)} after {answeredAt - askedAt:F1}s" : "-")}, " +
                   $"scored {got} {scoredAt - sentAt:F1}s after, {wickets} wkt, {runs} runs";
        }
        failures += right ? 0 : 1;
        line = $"{(right ? "ok  " : "FAIL")} {c}: {line}{(wickets > 0 ? $"  \"{HUD.Instance.LastDismissal}\"" : "")}, shouts {Shouts()}";
        log.AppendLine(line);
        Debug.Log("[AppealPlayTest] " + line);
    }

    private static int Shouts() => GameSfx.Played.TryGetValue(Appeal.Clips, out int n) ? n : 0;

    /// Cameras that stay on: bodies no camera is looking at are not redrawn.
    private static Camera[] cameras;
    private static readonly string[] views = { "keeper", "bowler", "field" };

    private static void SetUpCameras()
    {
        if (PictureFolder == null || (cameras != null && cameras[0] != null))
            return;
        Vector3 batter = new Vector3(BallDelivery.BatsmanStumpsX, 1f, 0f), bowler = new Vector3(BallDelivery.BowlerStumpsX, 1f, 0f);
        cameras = new[]
        {
            View(batter + new Vector3(-5f, 1.2f, 3.5f), batter + Vector3.right * 2f),
            View(batter + new Vector3(-3f, 0.8f, 0.3f), bowler + Vector3.up * 0.7f),
            View(new Vector3(0f, 16f, -24f), Vector3.zero),
        };
    }

    private static Camera View(Vector3 from, Vector3 to)
    {
        var c = new GameObject("Picture Camera").AddComponent<Camera>();
        c.CopyFrom(Camera.main);
        c.stereoTargetEye = StereoTargetEyeMask.None;
        c.targetTexture = new RenderTexture(960, 540, 24);
        c.fieldOfView = 60f;
        c.transform.position = from;
        c.transform.LookAt(to);
        return c;
    }

    private static void Picture()
    {
        if (cameras == null)
            return;
        for (int i = 0; i < cameras.Length; i++)
        {
            RenderTexture rt = cameras[i].targetTexture;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply();
            RenderTexture.active = null;
            System.IO.File.WriteAllBytes($"{PictureFolder}/{at}-{cases[at]}-{views[i]}.png", t.EncodeToPNG());
            Object.Destroy(t);
        }
    }
}
