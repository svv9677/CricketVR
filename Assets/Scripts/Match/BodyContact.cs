using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The ball hitting the batter's legs (LegGuard), in a match: it comes off the pad, the umpire judges
/// LBW (LbwRules), and otherwise it is played on for leg byes or dies at his feet. Bat first is never
/// a pad: Bat checks the blade first and calls this only for a ball that missed it.
///
/// The delivery stays live after the pad (InGame_DeliverBallLoop), so a ball going on into the stumps
/// still bowls him and one going through to the keeper is still his. Tick ends it if neither happens.
/// </summary>
public static class BodyContact
{
    /// The ball hit his legs this delivery; he was playing a shot at it.
    public static bool Struck { get; private set; }
    public static bool PlayedAShot { get; private set; }
    public static LbwRules.Verdict Verdict { get; private set; }
    /// Where the ball would have passed the stumps (world z of its centre, and height).
    public static float LineAtStumps { get; private set; }
    public static float HeightAtStumps { get; private set; }

    /// The umpire's decision comes this long after the ball hits the pad; one still running past the
    /// batter then goes on for leg byes, a little later so the keeper can take it first.
    public const float Decision = 0.6f, RunOn = 1.4f;
    private const float RunningSpeed = 4f, StoppedSpeed = 1f;
    /// The bat moved this fast (m/s) within this long of the ball arriving: he was playing a shot.
    private const float ShotSpeed = 2.5f, ShotWindow = 0.35f;

    private static bool held;
    private static float struckAt, swungAt = -1f;
    private static readonly List<BallFlight.Sample> path = new List<BallFlight.Sample>(64);
    /// From the pad to the stumps, as it would have gone (ball tracking).
    public static readonly List<Vector3> Ahead = new List<Vector3>(64);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Clear()
    {
        Struck = PlayedAShot = held = false;
        swungAt = -1f;
        LineAtStumps = HeightAtStumps = float.NaN;
    }

    /// The keeper has a ball that came off the pads: true while the umpire is considering it, and the
    /// ball then ends with his decision (Tick) rather than with the take.
    public static bool HoldForUmpire()
    {
        held = Struck && Appeal.Deciding;
        return held;
    }

    /// Runs may be taken off his body only if he played at the ball (Law 23); otherwise it is dead.
    public static bool RunsAllowed => !Struck || (PlayedAShot && Dismissals.Pending == eHowOut.None);

    /// A live delivery's path this frame, as drawn, that the bat did not touch.
    public static void Check(Main inst, Rigidbody ball, Vector3 from, Vector3 to, float batSpeed)
    {
        if (batSpeed >= ShotSpeed)
            swungAt = Time.time;
        Camera eye = Camera.main;
        if (Struck || eye == null || inst.theBallScript.wide)
            return;
        bool left = inst.BattingStyle == eBattingStyle.LeftHanded;
        Vector3 head = eye.transform.position;
        if (!LegGuard.Hit(from, to, head, BallFlight.GroundY(head), left, BallFlight.Radius, out Vector3 at, out Vector3 normal) ||
            InNets)
            return;

        Struck = true;
        struckAt = Time.time;
        PlayedAShot = swungAt >= 0f && Time.time - swungAt <= ShotWindow;
        Vector3 incoming = ball.linearVelocity;
        Project(at, incoming);
        Vector3 pitch = inst.theBallScript.lastPitchPoint;
        float pitchLine = float.IsNaN(pitch.x) ? float.NaN : BallLedgerMath.LineInBatterFrame(pitch.z, left);
        var actual = new LbwCase
        {
            pitchLine = pitchLine, impactLine = BallLedgerMath.LineInBatterFrame(at.z, left),
            lineAtStumps = BallLedgerMath.LineInBatterFrame(LineAtStumps, left), heightAtStumps = HeightAtStumps,
            playedAShot = PlayedAShot, struckAt = Time.time,
        };
        Verdict = UmpireEyes.Judge(actual);
        if (!NoBalls.Protected && AppealRules.ForLbw(Verdict, pitchLine, actual.impactLine, actual.lineAtStumps, HeightAtStumps))
        {
            // What the umpire makes of it, seen once: a review may say otherwise (Appeal).
            LbwRules.Verdict seen = UmpireEyes.Judge(UmpireEyes.See(actual, () => Random.value));
            Appeal.UpForLbw(seen == LbwRules.Verdict.Out && Dismissals.Give(eHowOut.Lbw), AppealRules.Why(seen), actual);
        }

        ball.position = at;
        ball.transform.position = at;
        ball.linearVelocity = LegGuard.Off(incoming, normal);
        // The bat cannot meet it now, and it does not turn or kick off the pitch a first time.
        inst.theBatScript.hasHitBall = true;
        inst.theBallScript.fresh = false;
        Debug.Log($"[Pad] {Verdict}{(NoBalls.Protected ? " (no-ball or free hit)" : "")} pitch={pitchLine:F2} " +
                  $"impact={BallLedgerMath.LineInBatterFrame(at.z, left):F2} stumps={LineAtStumps:F2},{HeightAtStumps:F2} shot={PlayedAShot}");
    }

    /// Not in the nets: the drills there measure the ball past the bat, and there is no umpire.
    private static bool InNets => SceneManager.GetActiveScene().name == NetsSession.NetsScene;

    /// Where it was going: on as it was, with no more swing or turn.
    private static void Project(Vector3 at, Vector3 velocity)
    {
        float x = BallDelivery.BatsmanStumpsX;
        LineAtStumps = at.z;
        HeightAtStumps = at.y;
        Ahead.Clear();
        Ahead.Add(at);
        if (at.x >= x)
            return;
        BallFlight.Simulate(at, velocity, BallFlight.DeliveryEffects.None, 1.5f, path, s => s.position.x >= x);
        Vector3 before = at;
        foreach (BallFlight.Sample s in path)
        {
            if (s.position.x >= x)
            {
                Vector3 p = Vector3.Lerp(before, s.position, (x - before.x) / Mathf.Max(1e-5f, s.position.x - before.x));
                LineAtStumps = p.z;
                HeightAtStumps = p.y;
                Ahead.Add(p);
                return;
            }
            before = s.position;
            Ahead.Add(before);
        }
        // It would not have got there.
        HeightAtStumps = float.PositiveInfinity;
    }

    /// Each physics step while the delivery is live: end a ball that hit him, once it is decided.
    public static void Tick(Main inst, Rigidbody ball)
    {
        if (!Struck || inst.gameState != eGameState.InGame_DeliverBallLoop)
            return;
        // Off his legs for runs while the umpire is still thinking: they are off, and he says not out.
        // Otherwise nothing ends the ball until he has decided.
        float since = Time.time - struckAt;
        if (since < Decision || (Appeal.Deciding && (since < RunOn || !RunsAllowed || ball.isKinematic)))
            return;
        if (ball.isKinematic)
        {
            if (held)
                inst.gameState = eGameState.InGame_BallMissed;
            return;
        }
        Vector3 v = ball.linearVelocity;
        float speed = new Vector2(v.x, v.z).magnitude;
        if (!RunsAllowed || (speed < StoppedSpeed && !Appeal.Deciding))
            inst.gameState = eGameState.InGame_BallMissed;
        else if (since >= RunOn && !(Appeal.Deciding && speed < RunningSpeed))
        {
            if (speed >= RunningSpeed)
                Extras.Begin(false);
            else
                inst.gameState = eGameState.InGame_BallMissed;
        }
    }
}
