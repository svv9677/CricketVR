using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Hits real balls into the field in Play mode in CricketVR with the batters called through or sent
/// back, and checks what each one is scored as, that it ends, and that the view comes home.
///
/// Once Play mode is running:  RunningPlayTest.Run();  ...  RunningPlayTest.Done / .Log
/// </summary>
public static class RunningPlayTest
{
    private struct Case
    {
        public string name;
        public float angle, pace, up;       // degrees from straight down the ground, m/s
        public int call;                    // runs called, one after another
        public float stopAt;                // sent back once this far through the first (0: never)
        public int atLeast, atMost;         // runs scored
        public bool mayBeOut, mustBeOut;
    }

    private static readonly Case[] cases =
    {
        new Case { name = "no call", angle = 70f, pace = 16f, up = 1f },
        new Case { name = "one into the deep", angle = 75f, pace = 19f, up = 2f, call = 1, atLeast = 1, atMost = 1 },
        new Case { name = "two into the deep", angle = 20f, pace = 19f, up = 3f, call = 2, atLeast = 1, atMost = 2, mayBeOut = true },
        new Case { name = "sent back", angle = -75f, pace = 19f, up = 2f, call = 1, stopAt = 0.25f },
        new Case { name = "greedy", angle = -70f, pace = 18f, up = 1f, call = 5, atMost = 5, mayBeOut = true },
        new Case { name = "behind square", angle = 140f, pace = 20f, up = 2f, call = 1, atMost = 1, mayBeOut = true },
        new Case { name = "back to the bowler", angle = 2f, pace = 14f, up = 1f, call = 1, atMost = 1, mayBeOut = true },
    };

    private const float Timeout = 45f;
    private static readonly StringBuilder log = new StringBuilder();
    private static int at, failures, called, phase, runsBefore, wicketsBefore;
    private static float since, hitTime;
    private static bool wentOut;
    private static Vector3 rigHome;
    private static string got;

    public static bool Done { get; private set; } = true;
    public static string Log => log.ToString();
    /// Set to hold the game still once the view is out on this case (to look at it); -1 never.
    public static int FreezeOn = -1;

    /// Set to a folder to save what the player sees every second while the view is out.
    public static string PictureFolder;
    private static float pictured;
    private static int pictures;

    private static void Picture()
    {
        if (PictureFolder == null || !RunView.Away || Time.time - pictured < 1f)
            return;
        pictured = Time.time;
        Camera eye = Camera.main;
        var go = new GameObject("Picture Camera");
        var c = go.AddComponent<Camera>();
        c.CopyFrom(eye);
        c.fieldOfView = 75f;
        go.transform.SetPositionAndRotation(eye.transform.position, eye.transform.rotation);
        var rt = new RenderTexture(960, 640, 24);
        // As he would be looking: after the ball.
        Vector3 toBall = Main.Instance.theBall.transform.position - eye.transform.position;
        toBall.y = Mathf.Min(toBall.y, -0.15f * toBall.magnitude);
        go.transform.rotation = Quaternion.LookRotation(toBall);
        c.targetTexture = rt;
        c.Render();
        RenderTexture.active = rt;
        var t = new Texture2D(960, 640);
        t.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
        t.Apply();
        RenderTexture.active = null;
        System.IO.File.WriteAllBytes($"{PictureFolder}/run{pictures:00}-{at}.png", t.EncodeToPNG());
        // And the striker close to, from beside him.
        Transform him = Object.FindFirstObjectByType<RunnerFigure>().transform;
        c.fieldOfView = 40f;
        go.transform.position = him.position + new Vector3(0f, 1.1f, him.position.z > 0f ? 3.2f : -3.2f);
        go.transform.LookAt(him.position + Vector3.up * 0.95f);
        c.targetTexture = rt;
        c.Render();
        RenderTexture.active = rt;
        t.ReadPixels(new Rect(0, 0, 960, 640), 0, 0);
        t.Apply();
        RenderTexture.active = null;
        System.IO.File.WriteAllBytes($"{PictureFolder}/near{pictures++:00}-{at}.png", t.EncodeToPNG());
        Object.Destroy(go);
        Object.Destroy(rt);
        Object.Destroy(t);
    }

    public static void Run(int first = 0)
    {
        log.Clear();
        at = first;
        failures = phase = 0;
        Done = false;
        since = Time.time;
        HUD.BallScored -= Scored;
        HUD.BallScored += Scored;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    private static void Scored(BallOutcome o) => got = o.Label;

    private static void Finish(string line)
    {
        log.AppendLine(line);
        HUD.BallScored -= Scored;
        EditorApplication.update -= Tick;
        Done = true;
    }

    private static void Tick()
    {
        if (!Application.isPlaying)
        {
            Finish("stopped: left Play mode");
            return;
        }
        Picture();
        Main inst = Main.Instance;
        Case c = cases[at];
        if (Time.time - since > Timeout)
        {
            Finish($"STUCK on '{c.name}': state {inst.gameState}, holder '{inst.currentFielderName}', live {RunPlay.Instance.Live}, away {RunView.Away}");
            return;
        }
        RunningRules rules = RunPlay.Instance.Rules;
        Transform rig = Object.FindFirstObjectByType<XRRigSetup>().transform;
        switch (phase)
        {
            case 0:
                if (inst.gameState != eGameState.InGame_Ready || RunView.Away)
                    return;
                if (OverBreak.Showing)
                    typeof(OverBreak).GetMethod("Close", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                        ?.Invoke(Object.FindFirstObjectByType<OverBreak>(), null);
                if (OverBreak.Blocking || MatchGate.Blocking)
                    return;
                runsBefore = HUD.Instance.Runs;
                wicketsBefore = HUD.Instance.Wickets;
                rigHome = rig.position;
                got = null;
                called = 0;
                wentOut = false;
                since = Time.time;
                inst.StartNextBall();
                phase = 1;
                break;
            case 1:
                if (inst.gameState == eGameState.InGame_Ready && Time.time - since > 2f)
                {
                    phase = 0;   // through to the keeper before it could be hit: bowl another
                    return;
                }
                if (inst.gameState != eGameState.InGame_DeliverBallLoop || inst.theBall.transform.position.x < BallDelivery.BatsmanStumpsX - 1.6f)
                    return;
                float a = c.angle * Mathf.Deg2Rad;
                inst.theBallRigidBody.linearVelocity = new Vector3(-Mathf.Cos(a), 0f, Mathf.Sin(a)) * c.pace + Vector3.up * c.up;
                inst.theBallScript.bounced = false;
                NoBalls.NewInnings();   // an overstep would add its own run
                inst.theBatScript.hasHitBall = true;
                inst.gameState = eGameState.InGame_BallHit;
                hitTime = Time.time;
                phase = 2;
                break;
            case 2:
                wentOut |= RunView.Away;
                if (FreezeOn == at && RunView.Away && Time.time - hitTime > 2.2f)
                {
                    FreezeOn = -1;
                    EditorApplication.isPaused = true;
                }
                if (RunPlay.Instance.Live && called < c.call && Time.time - hitTime > 0.5f && !rules.AnotherCalled && !rules.GoingBack &&
                    (called == 0 || rules.Running))
                {
                    rules.Call();
                    called++;
                }
                if (c.stopAt > 0f && rules.Running && !rules.GoingBack && rules.Completed == 0 && rules.Progress > c.stopAt)
                    RunPlay.TookStop();
                if (inst.gameState != eGameState.InGame_Ready || RunView.Away || got == null)
                    return;
                Judge(c, rig);
                phase = 0;
                since = Time.time;
                if (++at >= cases.Length)
                    Finish(failures == 0 ? "DONE: all as expected" : $"DONE: {failures} wrong");
                break;
        }
    }

    // ---- A career match, watched ------------------------------------------------------------------------

    private static int toPlay;
    private static bool saw, live, hitThis, called1;
    private static bool atFarEnd;

    /// A career match of a throwaway career (its own folder), in Play mode from the match scene.
    /// Then, once the scene is up: Watch(balls).
    public static void BeginCareer(int slot, string folder)
    {
        CareerSaves.UseDirectoryForTests(folder);
        CareerSaves.Create(0, new CareerProfile());
        CareerSaves.Activate(0);
        var plan = new MatchPlan
        {
            yourTeam = "t1", opponent = "t2", yourTeamName = "Harbour CC", opponentName = "Rivertown",
            overs = 6, slot = slot, batFirst = true, seed = 7,
        };
        for (int i = 0; i < 11; i++)
        {
            plan.order.Add(i == slot ? "You" : "Bat" + (i + 1));
            plan.orderRatings.Add(60f);
        }
        plan.bowlers.AddRange(new[] { "Lee", "Khan", "Moss", "Dale", "Pike", "Rudd", "Vane", "Cole" });
        CareerMatchSession.Begin(plan);
    }

    /// Plays on from either end: every run that looks on is called once (or, with the batters running
    /// for themselves, none), and each ball's score and the view are written down.
    public static void Watch(int count)
    {
        log.Clear();
        toPlay = count;
        failures = 0;
        phase = 0;
        Done = false;
        since = Time.time;
        HUD.BallScored -= Scored;
        HUD.BallScored += Scored;
        EditorApplication.update -= WatchTick;
        EditorApplication.update += WatchTick;
    }

    private static void EndWatch(string line)
    {
        EditorApplication.update -= WatchTick;
        Finish(line);
    }

    private static void WatchTick()
    {
        if (!Application.isPlaying)
        {
            EndWatch("stopped: left Play mode");
            return;
        }
        if (Main.Instance == null || RunPlay.Instance == null || HUD.Instance == null)
            return;   // the scene is loading
        Picture();
        Main inst = Main.Instance;
        if (Time.time - since > Timeout)
        {
            EndWatch($"STUCK: state {inst.gameState}, holder '{inst.currentFielderName}', live {RunPlay.Instance.Live}, away {RunView.Away}, gate {MatchGate.Blocking}");
            return;
        }
        RunningRules rules = RunPlay.Instance.Rules;
        if (phase == 0)
        {
            // Every card waits for its Next button.
            foreach (UnityEngine.UI.Button b in Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsSortMode.None))
                if (b.isActiveAndEnabled && b.GetComponentInChildren<TMPro.TMP_Text>() is TMPro.TMP_Text t && t.text.Contains("(A)"))
                    b.onClick.Invoke();
            if (inst.gameState != eGameState.InGame_Ready || RunView.Away || OverBreak.Blocking || MatchGate.Blocking)
                return;
            runsBefore = HUD.Instance.Runs;
            wicketsBefore = HUD.Instance.Wickets;
            rigHome = Object.FindFirstObjectByType<XRRigSetup>().transform.position;
            atFarEnd = PlayerEnd.NonStriker;
            got = null;
            wentOut = live = called1 = hitThis = false;
            since = Time.time;
            inst.StartNextBall();
            phase = 1;
            return;
        }
        if (!atFarEnd && !hitThis && inst.gameState == eGameState.InGame_DeliverBallLoop && inst.theBall.transform.position.x > BallDelivery.BatsmanStumpsX - 1.6f)
        {
            hitThis = true;
            float a = 70f * Mathf.Deg2Rad;
            inst.theBallRigidBody.linearVelocity = new Vector3(-Mathf.Cos(a), 0f, Mathf.Sin(a)) * 18f + Vector3.up;
            inst.theBallScript.bounced = false;
            inst.theBatScript.hasHitBall = true;
            inst.gameState = eGameState.InGame_BallHit;
        }
        wentOut |= RunView.Away;
        live |= RunPlay.Instance.Live;
        if (!GameSettings.AutoRun && !called1 && RunPlay.Instance.Live && RunPlay.Instance.RunLooksOn)
        {
            called1 = true;
            rules.Call();
        }
        if (got == null || RunView.Away || (inst.gameState != eGameState.InGame_Ready && !MatchGate.Blocking && !OverBreak.Blocking))
            return;
        HUD h = HUD.Instance;
        // Between a single and the next ball NonStrikerView may have moved him: home is then the other end.
        bool moved = atFarEnd != PlayerEnd.NonStriker;
        bool home = moved || (Object.FindFirstObjectByType<XRRigSetup>().transform.position - rigHome).magnitude < 0.01f;
        failures += home ? 0 : 1;
        string line = $"{(home ? "ok  " : "FAIL")} {(atFarEnd ? "at the far end" : "on strike")}: {got}, {h.Runs - runsBefore} runs, {h.Wickets - wicketsBefore} wkt, " +
                      $"{(called1 ? "called, " : "")}view {(wentOut ? "went out" : "stayed")}{(moved ? ", changed ends" : "")}  {h.Runs}/{h.Wickets} ({h.Overs}.{h.Balls})";
        log.AppendLine(line);
        Debug.Log("[RunningPlayTest] " + line);
        phase = 0;
        since = Time.time;
        if (--toPlay <= 0)
            EndWatch(failures == 0 ? "DONE: all as expected" : $"DONE: {failures} wrong");
    }

    private static void Judge(Case c, Transform rig)
    {
        int runs = HUD.Instance.Runs - runsBefore, wickets = HUD.Instance.Wickets - wicketsBefore;
        bool home = (rig.position - rigHome).magnitude < 0.01f;
        bool right = runs >= (wickets > 0 ? 0 : c.atLeast) && runs <= c.atMost && home && wentOut == c.call > 0 &&
                     (wickets == 0 ? !c.mustBeOut : (c.mayBeOut || c.mustBeOut) && got == "RUN OUT");
        failures += right ? 0 : 1;
        string line = $"{(right ? "ok  " : "FAIL")} {c.name}: {got}, {runs} runs, {wickets} wkt, view {(wentOut ? "went out" : "stayed")} {(home ? "home" : "NOT HOME")}, " +
                      $"{Time.time - hitTime:F1}s{(wickets > 0 ? $"  \"{HUD.Instance.LastDismissal}\"" : "")}  over {HUD.Instance.Overs}.{HUD.Instance.Balls}";
        log.AppendLine(line);
        Debug.Log("[RunningPlayTest] " + line);
    }
}
