using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fielding. Once the ball is hit it predicts the ball's whole path - flight, bounces, roll - with
/// the same model the ball itself uses (BallFlight), and sends one fielder - the keeper included -
/// to where he can meet it. It re-plans every ReplanInterval so a prediction that drifts is
/// corrected.
///
/// "Can get to it" is: reaction time + distance / run speed, not later than the ball gets there,
/// with the ball low enough to reach - CatchHeight in the air, which makes it a catch if it has
/// not bounced, anything on the ground otherwise.
///
/// One man goes. He calls for it ("Mine!", "Keeper's!") only if it is a catch or a team-mate close
/// by is going for it too, once a ball, as loud as the ball asks (CallDecision), and keeps it
/// unless someone else could get there SwitchMargin sooner - re-picking the earliest every 0.1 s
/// swapped the runner back and forth, and the old plan also sent the second-earliest to the very
/// same point, so two or three converged on every catch. A backup now only goes to back up: to the
/// path BackupBehind beyond the caller's point, where a fumble or a ball past him will run to.
///
/// Nobody takes the ball by being near it any more (that was a 1.2 m snap). The fielder reaches
/// for it with the whole body (HumanoidReach) at the point PredictPass gives, and the ball is his
/// only when it actually meets his hands (AnimatedFielder -> Gather). A ball that beats the hands
/// carries on, and the next re-plan sends the backup after it.
///
/// Seeing it late. A fielder sees the ball as it was SeeingDelay ago - a human's reaction time,
/// the keeper's (KeeperCatcher.ReactionTime) - never as it is: every plan, every reach and every
/// dive is predicted from where the ball was then (the samples kept in `seen`). So nobody moves
/// until that long after the hit, and a ball that changes course - off a fielder's hands, off the
/// stumps - is still read on its old line for that long. Before, a man at short leg or slip had
/// the ball's whole path the instant it left the bat and his hands were waiting for it: a 30 m/s
/// edge 5 m away was caught, every time, in under a fifth of a second.
///
/// Class name kept from the old intercept-time sorter so the scene component stays wired.
/// </summary>
public class AnimatedFielderManagement : MonoBehaviour
{
    public const float ReactionTime = 0.15f;
    /// How old the ball a fielder sees is, s: human visual reaction time (0.2-0.25 s), the same
    /// as the keeper's reaction to a deflection.
    public const float SeeingDelay = 0.22f;
    /// How far from his feet a fielder can get his hands to the ball (a squat and a lean), used
    /// for planning only - the take itself needs the hands on the ball.
    public const float CatchRadius = 1.2f;
    /// Highest the hands get: a 1.8 m fielder's reach straight up.
    public const float CatchHeight = 2.2f;
    /// A fielder stops this far short of the ball's line so it arrives in front of him, where
    /// the hands work, not under his feet.
    public const float StopShort = 0.45f;
    public const float ReplanInterval = 0.1f;
    private const float PredictStep = 0.02f;
    private const float PredictTime = 12f;

    /// Someone else takes over the call only if he gets there this much sooner.
    private const float SwitchMargin = 0.35f;
    /// ...and once he has shouted for it, it is his unless someone is much sooner.
    private const float CalledMargin = 1.5f;
    /// The backup goes this far down the path beyond the caller, and not at all if that is closer
    /// than BackupMinGap to the caller's point (he would only be in the way).
    private const float BackupBehind = 8f, BackupMinGap = 6f;

    private readonly List<IFielder> team = new List<IFielder>();
    private readonly List<BallFlight.Sample> path = new List<BallFlight.Sample>(1024);
    private float nextPlan;
    private bool tracking;
    private float boundaryRadius = 56f;
    /// The rope's distance from the middle of the pitch (from the boundary collider).
    public float BoundaryRadius => boundaryRadius;
    /// When the current path was simulated: path sample times count from here.
    private float planTime;
    /// Whoever is going for this ball.
    private IFielder caller;
    /// Someone has shouted for it: nobody calls again, whoever ends up going.
    private bool called;
    /// The ball's recent states, oldest first, for seeing it SeeingDelay late; and when it was hit.
    private readonly List<BallFlight.Sample> seen = new List<BallFlight.Sample>(64);
    private float hitAt;

    void Start()
    {
        foreach (AnimatedFielder f in GetComponentsInChildren<AnimatedFielder>())
            team.Add(f);
        KeeperCatcher keeper = Main.Instance.theKeeper != null ? Main.Instance.theKeeper.GetComponentInChildren<KeeperCatcher>() : null;
        if (keeper != null)
            team.Add(keeper);
        Main.Instance.onGameStateChanged += HandleGameState;
        // ThrowBack (once the ball is dead it goes back to the bowler via the keeper), CatchJudge
        // (takes near the rope count only once the fielder is settled inside it) and FieldCaptain
        // (the field is set for the batter between balls) are components on the Fielders in
        // Main.prefab. (Until 2026-11-15 this added them when it started.)
        if (Main.Instance.theBoundaryCollider != null)
        {
            var capsule = Main.Instance.theBoundaryCollider.GetComponent<CapsuleCollider>();
            if (capsule != null)
                boundaryRadius = capsule.radius * Main.Instance.theBoundaryCollider.transform.lossyScale.x;
        }
        CatchJudge.Boundary = boundaryRadius;
    }

    private void OnDestroy()
    {
        if (Main.Instance != null)
            Main.Instance.onGameStateChanged -= HandleGameState;
    }

    /// A player joining the field for this ball - the bowler once he has delivered it
    /// (BowlerFielding) - and leaving it again.
    public void Join(IFielder f)
    {
        if (!team.Contains(f))
            team.Add(f);
    }

    public void Leave(IFielder f)
    {
        team.Remove(f);
        if (caller == f)
            caller = null;
    }

    private void HandleGameState()
    {
        eGameState state = Main.Instance.gameState;
        if (state == eGameState.InGame_BallHit)
        {
            tracking = true;
            FieldingErrors.NewBall();
            path.Clear();
            seen.Clear();
            hitAt = Time.time;
            meetAt = -1f;
            nextPlan = 0f;
            caller = null;
            called = false;
        }
        else if (state != eGameState.InGame_BallHitLoop)
        {
            // It is taken, over the rope, or the play is over: call everyone else off. The man
            // backing up the chase kept running on behind the one who had caught it.
            if (tracking)
                foreach (AnimatedFielder f in AnimatedFielder.All)
                    if (!f.HoldingBall)
                        f.CallOff();
            tracking = false;
            path.Clear();
        }
    }

    /// A throw that beat everyone (RunPlay): chased as the ball off the bat was, from where it is now.
    public void LooseAgain()
    {
        path.Clear();
        seen.Clear();
        hitAt = Time.time;
        meetAt = -1f;
        nextPlan = 0f;
        caller = null;
        called = true;   // nobody shouts "mine" for a ball running away
        tracking = true;
    }

    private void FixedUpdate()
    {
        if (!tracking)
            return;
        Main inst = Main.Instance;
        Rigidbody ball = inst.theBallRigidBody;
        if (ball.isKinematic)
            return;
        Remember(ball);

        if (Time.time >= nextPlan && Seen(out BallFlight.Sample then))
        {
            nextPlan = Time.time + ReplanInterval;
            Plan(then.position, then.velocity, then.time);
        }
    }

    /// Keep this step's ball, and drop what is too old to be the one seen.
    private void Remember(Rigidbody ball)
    {
        seen.Add(new BallFlight.Sample { position = ball.position, velocity = ball.linearVelocity, time = Time.time });
        while (seen.Count > 2 && seen[1].time <= Time.time - SeeingDelay)
            seen.RemoveAt(0);
    }

    /// The ball as the fielders see it now: as it was SeeingDelay ago. Nothing until that long
    /// after the hit - before then, what they see is still the delivery.
    private bool Seen(out BallFlight.Sample then)
    {
        then = default;
        float at = Time.time - SeeingDelay;
        if (at < hitAt || seen.Count == 0)
            return false;
        then = seen[0];
        for (int i = 1; i < seen.Count && seen[i].time <= at; i++)
            then = seen[i];
        return true;
    }

    /// True while the fielders have seen the ball come off the bat at all.
    public bool HasSeenBall => tracking && Time.time - hitAt >= SeeingDelay;

    /// Plan who goes where, from the ball as it was seen (at time `seenAt`): path times count from
    /// then, so a plan is already SeeingDelay old when it is made.
    private void Plan(Vector3 position, Vector3 velocity, float seenAt)
    {
        float edge = boundaryRadius + 1f;
        BallFlight.Simulate(position, velocity, BallFlight.DeliveryEffects.None, PredictTime, path,
            s => new Vector2(s.position.x, s.position.z).magnitude > edge, PredictStep);
        planTime = seenAt;
        if (path.Count == 0)
            return;

        // Who gets there first - and does the man who has called it still get there in time?
        IFielder first = null;
        float firstTime = float.MaxValue;
        int firstIndex = -1;
        foreach (IFielder f in team)
        {
            if (f.Available && EarliestMeet(f, out float t, out int i) && t < firstTime)
            {
                first = f; firstTime = t; firstIndex = i;
            }
        }
        if (caller != null && caller != first && caller.Available &&
            EarliestMeet(caller, out float callerTime, out int callerIndex) &&
            callerTime <= firstTime + (called ? CalledMargin : SwitchMargin))
        {
            first = caller; firstIndex = callerIndex;
        }

        Vector3 firstPoint;
        if (first != null)
            firstPoint = path[firstIndex].position;
        else
            first = LeastLate(out firstPoint, out firstIndex);   // nobody beats the rope: cut it off
        if (first == null)
            return;
        meetPoint = firstPoint;
        meetAt = firstIndex >= 0 ? seenAt + path[firstIndex].time : -1f;
        meetOnTheFull = firstIndex >= 0 && !path[firstIndex].bounced && !Main.Instance.theBallScript.bounced;
        bool reaches = first == caller ? EarliestMeet(first, out _, out _) : firstTime < float.MaxValue;
        caller = first;
        if (!called && reaches)
        {
            CallDecision.Shout shout = ShoutFor(first, firstIndex);
            if (shout != CallDecision.Shout.None)
            {
                called = true;
                FieldingCalls.Call(first, shout);
            }
        }

        IFielder backup = Backup(first, firstIndex, out Vector3 backupPoint);
        RunPlay.CoverTheEnds(first, backup);
        foreach (IFielder f in team)
        {
            if (f == first) f.SetTarget(InLine(f, firstPoint, firstIndex >= 0 ? path[firstIndex].velocity : Vector3.zero));
            else if (f == backup) f.SetTarget(ShortOf(f, backupPoint));
            else if (!RunPlay.SendToStumps(f)) f.Stop();
        }
    }

    private Vector3 meetPoint;
    private float meetAt = -1f;
    private bool meetOnTheFull;

    /// Where and how soon the plan has the ball fielded, and whether that is a catch. False: nobody
    /// gets to it before the rope (or nothing is planned yet).
    public bool FieldedIn(out float seconds, out Vector3 at, out bool caught)
    {
        seconds = Mathf.Max(0f, meetAt - Time.time);
        at = meetPoint;
        caught = meetOnTheFull;
        return tracking && meetAt >= 0f;
    }

    /// Is this one to call for, and how loud? What the decision (CallDecision) needs to know about
    /// the ball, the taker and whoever else could get there.
    private CallDecision.Shout ShoutFor(IFielder taker, int index)
    {
        BallFlight.Sample meet = path[index];
        var ball = new CallDecision.Ball
        {
            airborne = !meet.bounced,
            meetHeight = meet.position.y - BallFlight.GroundY(meet.position),
            secondsToTake = meet.time - (Time.time - planTime),
            takerRun = Flat(meet.position - taker.Position),
            apex = Apex(index),
        };
        foreach (IFielder f in team)
        {
            if (f == taker || !f.Available || !EarliestMeet(f, out float t, out int i))
                continue;
            var rival = new CallDecision.Rival
            {
                secondsBehind = t - meet.time,
                meetGap = Flat(path[i].position - meet.position),
                run = Flat(path[i].position - f.Position),
                apart = Flat(f.Position - taker.Position),
            };
            if (CallDecision.Converging(ball, rival))
                return CallDecision.Decide(ball, true);
        }
        return CallDecision.Decide(ball, false);
    }

    /// The highest the ball is, over the ground, from now until it is met.
    private float Apex(int index)
    {
        float apex = 0f;
        for (int i = 0; i <= index; i++)
            apex = Mathf.Max(apex, path[i].position.y - BallFlight.GroundY(path[i].position));
        return apex;
    }

    /// Someone to back up the caller: whoever gets soonest to the path BackupBehind beyond the
    /// caller's point, if that is far enough from him to be worth it. Never to the same ball.
    private IFielder Backup(IFielder caller, int callerIndex, out Vector3 point)
    {
        point = Vector3.zero;
        int i = Mathf.Clamp(callerIndex, 0, path.Count - 1);
        Vector3 from = path[i].position;
        while (i < path.Count - 1 && Flat(path[i].position - from) < BackupBehind)
            i++;
        if (Flat(path[i].position - from) < BackupMinGap)
            return null;
        point = path[i].position;
        IFielder best = null;
        float bestTime = float.MaxValue;
        foreach (IFielder f in team)
        {
            if (f == caller || !f.Available)
                continue;
            float t = Flat(point - f.Position) / f.RunSpeed;
            if (t < bestTime) { best = f; bestTime = t; }
        }
        return best;
    }

    private static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    /// The first point of the predicted path this fielder can be at in time: its index in `path`,
    /// and the time (from the plan) it gets there.
    private bool EarliestMeet(IFielder f, out float time, out int index)
    {
        Vector3 at = f.Position;
        float speed = f.RunSpeed;
        // Path times are from the plan, which is SeeingDelay old: that much has already gone.
        float head = (f.HasTarget ? 0f : ReactionTime) + (Time.time - planTime);
        for (int i = 0; i < path.Count; i++)
        {
            BallFlight.Sample s = path[i];
            if (s.position.y > CatchHeight)
                continue;
            if (new Vector2(s.position.x, s.position.z).magnitude > boundaryRadius)
                break;
            float run = Mathf.Max(0f, Flat(s.position - at) - CatchRadius * 0.5f);
            if (head + run / speed <= s.time)
            {
                index = ComfortableCatch(i, at, speed, head);
                time = path[index].time;
                return true;
            }
        }
        time = 0f;
        index = -1;
        return false;
    }

    /// Catching height a fielder settles for when he has the time: about the chest.
    private const float ComfortHeight = 1.4f;

    /// A ball still in the air at the first point he can reach (anywhere under CatchHeight - a full
    /// stretch overhead): if he can also be where it has come down to ComfortHeight, take it there.
    /// Measured before this: a skier's first reachable point was 2.2 m up, he stopped there, and it
    /// dropped on over his head (1.98 m up, 9 cm behind his feet) out of his hands.
    private int ComfortableCatch(int first, Vector3 at, float speed, float head)
    {
        if (path[first].bounced || path[first].position.y <= ComfortHeight)
            return first;
        for (int i = first + 1; i < path.Count; i++)
        {
            BallFlight.Sample s = path[i];
            if (s.bounced)
                break;
            if (s.position.y > ComfortHeight)
                continue;
            float run = Mathf.Max(0f, Flat(s.position - at) - CatchRadius * 0.5f);
            return head + run / speed <= s.time ? i : first;
        }
        return first;
    }

    private IFielder LeastLate(out Vector3 point, out int index)
    {
        IFielder best = null;
        float bestLate = float.MaxValue;
        point = Vector3.zero;
        index = -1;
        foreach (IFielder f in team)
        {
            if (!f.Available)
                continue;
            Vector3 at = f.Position;
            for (int i = 0; i < path.Count; i++)
            {
                BallFlight.Sample s = path[i];
                if (new Vector2(s.position.x, s.position.z).magnitude > boundaryRadius)
                    break;
                float late = ReactionTime + (Time.time - planTime) + new Vector2(s.position.x - at.x, s.position.z - at.z).magnitude / f.RunSpeed - s.time;
                if (late < bestLate)
                {
                    bestLate = late;
                    best = f;
                    point = s.position;
                    index = i;
                }
            }
        }
        return best;
    }

    /// Does the segment a->b pass within `radius` (horizontally) of the vertical line through
    /// `centre`, at a height between the ground and `height`?
    public static bool WithinReach(Vector3 a, Vector3 b, Vector3 centre, float radius, float height)
    {
        Vector2 a2 = new Vector2(a.x - centre.x, a.z - centre.z);
        Vector2 b2 = new Vector2(b.x - centre.x, b.z - centre.z);
        Vector2 d = b2 - a2;
        float len2 = d.sqrMagnitude;
        float t = len2 > 1e-8f ? Mathf.Clamp01(-Vector2.Dot(a2, d) / len2) : 0f;
        Vector2 closest = a2 + d * t;
        float y = Mathf.Lerp(a.y, b.y, t) - centre.y;
        return closest.sqrMagnitude <= radius * radius && y <= height && y >= -0.5f;
    }

    /// Where to stand for a meeting point: StopShort before it on the way in, so the ball arrives
    /// in front of the body, where the hands work. Closer than that - the ball at his feet or
    /// beside him - he steps back off it to the same distance: standing on it, the body could not
    /// bend down far enough to get the hands under it.
    /// Where the caller stands: in the ball's line, StopShort past the meeting point along its
    /// travel, so it comes straight to him and arrives in front - body behind the ball, as a fielder
    /// is taught. Stopping short along his own run (ShortOf) left a ground ball passing beside him,
    /// and he chased it with his hands on the grass. A ball barely moving: ShortOf.
    private static Vector3 InLine(IFielder f, Vector3 point, Vector3 ballVelocity)
    {
        Vector3 along = new Vector3(ballVelocity.x, 0f, ballVelocity.z);
        if (along.sqrMagnitude < 1f)
            return ShortOf(f, point);
        return point + along.normalized * StopShort;
    }

    private static Vector3 ShortOf(IFielder f, Vector3 point)
    {
        Vector3 at = f.Position;
        Vector3 to = new Vector3(point.x - at.x, 0f, point.z - at.z);
        float d = to.magnitude;
        if (d < 1e-3f)
            return at;   // exactly on it: no direction to step back along; the reach copes
        return point - to / d * StopShort;
    }

    /// <summary>
    /// Where the ball will come closest to a fielder's hands, from the latest prediction: the
    /// first pass of the path within `radius` of `spot` (horizontally, at or below CatchHeight),
    /// taking the sample nearest `spot` in 3D. `timeFromNow` is when it gets there.
    /// </summary>
    public bool PredictPass(Vector3 spot, float radius, out Vector3 point, out float timeFromNow)
    {
        point = Vector3.zero;
        timeFromNow = 0f;
        if (!tracking || path.Count == 0)
            return false;
        float elapsed = Time.time - planTime;
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0; i < path.Count; i++)
        {
            BallFlight.Sample s = path[i];
            if (s.time < elapsed)
                continue;
            float flat = new Vector2(s.position.x - spot.x, s.position.z - spot.z).magnitude;
            bool near = flat <= radius && s.position.y <= CatchHeight;
            if (!near)
            {
                if (inside) break;   // the ball has been through the reach and is leaving it
                continue;
            }
            inside = true;
            float d = (s.position - spot).sqrMagnitude;
            if (d < best)
            {
                best = d;
                point = s.position;
                timeFromNow = s.time - elapsed;
            }
        }
        return inside;
    }

    /// The ball has reached this fielder's hands. False if it is no longer his to take.
    public bool Gather(AnimatedFielder fielder)
    {
        Main inst = Main.Instance;
        if (!tracking || inst.theBallRigidBody.isKinematic || inst.gameState != eGameState.InGame_BallHitLoop)
            return false;
        // A throw that has this moment beaten him at the stumps.
        if (RunPlay.JustBeat(fielder))
            return false;
        // Over the rope it is a boundary, whoever touches it (BoundaryCollider calls it).
        if (BoundaryCollider.Beyond(inst.theBallRigidBody.position))
            return false;
        tracking = false;
        Take(fielder, fielder.name);
        return true;
    }

    /// Stop the ball dead and give it to this fielder (or the keeper, fielder null). Only called
    /// once the ball is actually in the hands - the holder carries it from where it was met.
    public static void Take(AnimatedFielder fielder, string name)
    {
        Main inst = Main.Instance;
        Rigidbody rb = inst.theBallRigidBody;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = true;
        // A kinematic body with interpolation overwrites the transform writes that carry the ball.
        rb.interpolation = RigidbodyInterpolation.None;
        inst.theBallScript.myParticles.Clear();
        inst.theBallScript.myParticles.enabled = false;
        if (fielder != null)
            fielder.TakeBall();
        // Everyone else stops chasing: it is in someone's hands.
        foreach (AnimatedFielder other in AnimatedFielder.All)
            if (other != fielder)
                other.CallOff();
        // Near the rope it is not fielded until he is settled wholly inside it (CatchJudge).
        if (CatchJudge.Begin(fielder, name))
            return;
        // Picked up off the ground with runs in it: live until it is back at the stumps (RunPlay).
        if (RunPlay.StaysLive(fielder, name))
            return;
        inst.currentFielderName = name;
        inst.gameState = eGameState.InGame_BallFielded;
    }
}
