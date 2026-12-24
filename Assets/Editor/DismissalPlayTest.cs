using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Bowls exact balls at a batter who does not play them, in Play mode in CricketVR, and checks how each
/// one ends: LBW, bowled past the pads, too high, a free hit, stumped, and back in his ground in time.
/// The batter's head is put where each ball needs it (there is no headset in the Editor).
///
/// Once Play mode is running:  DismissalPlayTest.Run();  ...  DismissalPlayTest.Done / .Log
/// </summary>
public static class DismissalPlayTest
{
    private struct Case
    {
        public string name, want;          // the result shown over the stumps
        public eBowlerKind kind;
        public float pitchX, line, headX;
        public bool freeHit, stepsBack, swings;
    }

    private const float Guard = BallDelivery.BatsmanStumpsX - 0.95f, DownThePitch = 8.3f, Timeout = 25f;

    private static readonly Case[] cases =
    {
        new Case { name = "plumb in front", want = "LBW", kind = eBowlerKind.Fast, pitchX = 7f, line = -0.05f, headX = Guard },
        new Case { name = "free hit, in front", want = "0", kind = eBowlerKind.Fast, pitchX = 7f, line = -0.05f, headX = Guard, freeHit = true },
        new Case { name = "past the pads", want = "BOWLED", kind = eBowlerKind.Fast, pitchX = 7f, line = 0.1f, headX = Guard },
        new Case { name = "too high", want = "0", kind = eBowlerKind.Fast, pitchX = 3f, line = -0.05f, headX = Guard },
        new Case { name = "missing leg", want = "0", kind = eBowlerKind.Fast, pitchX = 7f, line = -0.2f, headX = Guard },
        new Case { name = "down the pitch", want = "STUMPED", kind = eBowlerKind.OffSpin, pitchX = 6.5f, line = 0.35f, headX = DownThePitch },
        new Case { name = "back in time", want = "0", kind = eBowlerKind.OffSpin, pitchX = 6.5f, line = 0.35f, headX = DownThePitch, stepsBack = true },
        new Case { name = "at home", want = "0", kind = eBowlerKind.OffSpin, pitchX = 6.5f, line = 0.35f, headX = Guard },
        new Case { name = "glanced off the pad", want = "LEG BYE", kind = eBowlerKind.Fast, pitchX = 7f, line = -0.27f, headX = Guard, swings = true },
    };

    private static readonly StringBuilder log = new StringBuilder();
    private static int at, failures;
    private static bool bowling;
    private static float since;
    private static string got;

    public static bool Done { get; private set; } = true;
    public static string Log => log.ToString();

    /// From `first` on (0 for them all).
    public static void Run(int first = 0)
    {
        log.Clear();
        at = first;
        failures = 0;
        bowling = Done = false;
        since = Time.time;
        HUD.BallScored -= Scored;
        HUD.BallScored += Scored;
        BowlingAttack.LocalDeliveryOverride = Bowl;
        EditorApplication.update -= Tick;
        EditorApplication.update += Tick;
    }

    private static void Finish(string line)
    {
        log.AppendLine(line);
        HUD.BallScored -= Scored;
        BowlingAttack.LocalDeliveryOverride = null;
        EditorApplication.update -= Tick;
        Done = true;
    }

    private static void Scored(BallOutcome o) => got = o.Label;

    private static BowlingParams Bowl(HUD hud, BowlingProfileManager profiles)
    {
        Case c = cases[at];
        BowlingParams p = BowlingAttack.MakeLocalDelivery(c.kind, eDelivery.Stock, c.pitchX, c.line, 0.5f, profiles);
        p.swing = 0f;
        p.pitchTurn = 0f;
        return p;
    }

    private static void Tick()
    {
        if (!Application.isPlaying)
        {
            Finish("stopped: left Play mode");
            return;
        }
        Main inst = Main.Instance;
        Case c = cases[at];
        if (Time.time - since > Timeout)
        {
            Finish($"STUCK on '{c.name}': state {inst.gameState}");
            return;
        }
        bool stepBack = c.stepsBack && inst.gameState == eGameState.InGame_DeliverBallLoop && inst.theBallRigidBody.isKinematic;
        Transform eye = Camera.main.transform;
        eye.position = new Vector3(bowling && !stepBack ? c.headX : Guard, 1.65f, 0f);
        // Playing at it, and missing: as if he had just swung (BodyContact.PlayedAShot).
        if (c.swings && bowling)
            typeof(BodyContact).GetField("swungAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, Time.time);
        // The hand holding the bat hangs in front of the stumps with no controller: well clear of the ball.
        if (inst.theBatScript.attachParent != null)
            inst.theBatScript.attachParent.position = new Vector3(Guard, 1.2f, 3f);
        // Leg byes are run like any others: one, once it is away.
        if (c.swings && RunPlay.Instance.CanCall && !RunPlay.Instance.Rules.Running && RunPlay.Completed == 0)
            RunPlay.Instance.Rules.Call();
        if (inst.gameState != eGameState.InGame_Ready)
            return;
        if (!bowling)
        {
            OverBreak card = Object.FindFirstObjectByType<OverBreak>();
            if (OverBreak.Showing)
                typeof(OverBreak).GetMethod("Close", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(card, null);
            if (OverBreak.Blocking || MatchGate.Blocking)
                return;
            HUD.Instance.SelectBowlerOfKind(c.kind);
            NoBalls.NewInnings();
            NoBalls.OweFreeHit(c.freeHit);
            got = null;
            bowling = true;
            since = Time.time;
            // As after a ball thrown in at the stumps: that must not keep this one from bowling him.
            typeof(RunPlay).GetField("thrown", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(RunPlay.Instance, true);
            inst.StartNextBall();
            return;
        }
        if (got == null)
            return;
        bool right = got == c.want || (c.swings && got.Contains(c.want));   // however many they ran
        failures += right ? 0 : 1;
        Debug.Log($"[DismissalPlayTest] {at + 1}/{cases.Length} {c.name}: {got}, want {c.want}");
        log.AppendLine($"{(right ? "ok  " : "FAIL")} {c.name}: {got}{(right ? "" : $" (want {c.want})")}  {Time.time - since:F1}s" +
                       (got == "LBW" || got == "STUMPED" || got == "BOWLED" ? $"  \"{HUD.Instance.LastDismissal}\"" : ""));
        bowling = false;
        since = Time.time;
        if (++at >= cases.Length)
            Finish(failures == 0 ? "DONE: all as expected" : $"DONE: {failures} wrong");
    }
}
