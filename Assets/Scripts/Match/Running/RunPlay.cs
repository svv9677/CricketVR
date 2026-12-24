using UnityEngine;

/// <summary>
/// A hit ball (or byes) with the batters running, in every mode. The player calls the runs: the right
/// trigger for a run, and again for another; the left sends them to their nearest ends. The ball stays live after it is picked
/// up: the fielder throws at the end where he is more likely to get someone, at the stumps or to the
/// keeper or bowler who has come up to them, and a batter short of his ground when they are broken is
/// run out. HUD scores the runs finished (Completed) and the run out (Out) once the ball is dead.
///
/// RunningRules has the batters and the law; this has the fielders and the ball. RunView draws the
/// batters and pulls the camera back. On the "Running" object in CricketVR.unity (RunningBuilder).
/// </summary>
public class RunPlay : MonoBehaviour
{
    public static RunPlay Instance { get; private set; }

    /// Runs finished off this ball; who was run out, and at which end. Kept until the next ball.
    public static int Completed => Instance != null ? Instance.rules.Completed : 0;
    public static eRunOut Out { get; private set; }
    public static bool OutAtStrikersEnd { get; private set; }

    /// A throw has been at the stumps this ball: they cannot bowl anyone now (BallHitStump).
    public static bool Thrown => Instance != null && Instance.thrown;
    /// It got past everyone and is loose again.
    public bool Overthrow => Live && phase == Phase.Loose && thrown;

    /// It has just gone past this man, waiting at those stumps for it: he cannot turn and take it yet.
    public static bool JustBeat(bool isKeeper) =>
        Instance != null && Instance.Overthrow && Instance.strikersEnd == isKeeper && Time.time - Instance.since < BeatenFor;
    private const float BeatenFor = 1.5f;
    public static bool JustBeat(AnimatedFielder f) =>
        (f.IsBowler && JustBeat(false)) ||
        (Instance != null && ((Instance.cover[0] == f && JustBeat(false)) || (Instance.cover[1] == f && JustBeat(true))));

    /// How fast the fielders are moving, against their usual (RunOutRules.Legs).
    public static float Legs => Instance != null && Instance.Live && Time.time - Instance.hitAt > Seen
        ? RunOutRules.Legs(Instance.rules.Running, Instance.main.theBallScript.bounced,
                           Instance.main.theBallRigidBody.isKinematic ? 0f : Instance.main.theBallRigidBody.linearVelocity.magnitude)
        : 1f;

    /// The ball is in play and the batters may be running.
    public bool Live { get; private set; }
    public RunningRules Rules => rules;
    /// A run may be called now.
    public bool CanCall => Live && phase <= Phase.Flying && Time.timeScale > 0f;
    /// Called, and there looks to be one in it (the prompt).
    public bool RunLooksOn => CanCall && Time.time - hitAt > Seen && !meetIsCatch &&
                              RunOutRules.Safe(BallBack(), RunningRules.TimeFor(0f, 0f), PromptMargin);

    private enum Phase { Loose, Held, Throwing, Flying, AtStumps, Broken, Decision }

    /// The hands tighten on the bat as it meets the ball, triggers and all: no call that soon (s).
    private const float SqueezeTime = 0.3f;
    /// Everyone has seen the shot by now (s after it).
    private const float Seen = 0.35f;
    /// The prompt shows for a tight one; automatic running wants more in hand.
    private const float PromptMargin = -0.4f, AutoMargin = 0.4f;
    /// With nobody running: a ball picked up this near the stumps is dead at once, and one further out
    /// after he has had it this long (time to call a late one).
    private const float InfieldDead = 25f, DeepDead = 0.6f;
    /// The flight time a hurried throw aims for (s).
    private const float QuickAim = 0.5f;
    /// The man at the stumps is there within this (m) of his spot.
    private const float AtSpot = 1.4f;
    /// The man backing up stands this far behind the stumps (m), if he starts within reach of it.
    private const float BackUpBehind = 19f, BackUpReach = 40f;
    /// Nothing goes on longer than this.
    private const float GiveUp = 45f, MaxWinding = 3f;
    private const float BailHeight = 0.6f;

    private readonly RunningRules rules = new RunningRules();
    private readonly ThrowFlight flight = new ThrowFlight();
    private Main main;
    private KeeperCatcher keeper;
    private AnimatedFielderManagement field;
    private Phase phase;
    private IThrowPlayer holder, receiver;
    private string holderName;
    private float hitAt, since;
    private bool strikersEnd, atStumps, meetIsCatch, thrown;
    private Vector3 flightTo, thrownFrom;
    /// The end a person has called for this ball's next throw.
    private bool called, calledStrikersEnd;
    /// Who has come in to an end its own man has left: [0] the bowler's, [1] the striker's.
    private readonly AnimatedFielder[] cover = new AnimatedFielder[2];
    /// The man on the way this throw is going to.
    private AnimatedFielder relay;

    private void Awake() => Instance = this;

    private System.Collections.IEnumerator Start()
    {
        while (Main.Instance == null)   // it names itself as it starts
            yield return null;
        main = Main.Instance;
        keeper = main.theKeeper != null ? main.theKeeper.GetComponentInChildren<KeeperCatcher>() : null;
        field = FindFirstObjectByType<AnimatedFielderManagement>();
        main.onGameStateChanged += OnState;
    }

    private void OnDestroy()
    {
        if (main != null)
            main.onGameStateChanged -= OnState;
        if (Instance == this)
            Instance = null;
    }

    private void OnState()
    {
        eGameState s = main.gameState;
        if (s == eGameState.InGame_SelectDelivery)
        {
            rules.Clear();
            Out = eRunOut.NotOut;
            thrown = false;   // the ball before's: left on, this one could not bowl him (Stump)
        }
        else if (s == eGameState.InGame_BallHit)
        {
            rules.Clear();
            Out = eRunOut.NotOut;
            phase = Phase.Loose;
            holder = receiver = null;
            hitAt = Time.time;
            meetIsCatch = thrown = called = false;
            relay = cover[0] = cover[1] = null;
            Live = true;
        }
        else if (s != eGameState.InGame_BallHitLoop)
            Live = false;
    }

    // ---- What the rest of the game asks -----------------------------------------------------------

    /// The left trigger: true when it was "No!" to the batters (Main).
    public static bool TookStop()
    {
        if (Instance == null || !Instance.Live || !Instance.rules.Running || Time.timeScale <= 0f)
            return false;
        Instance.rules.Stop();
        return true;
    }

    /// The laptop's bowler wants the throw at this end (E10): there it goes, at once if a man has it.
    public static void CallThrow(bool strikersEnd)
    {
        if (Instance == null || !Instance.Live || Instance.phase > Phase.Held)
            return;
        Instance.called = true;
        Instance.calledStrikersEnd = strikersEnd;
    }

    /// A ball off the ground is in this man's hands (null: the keeper's). True while it is still
    /// live, so it is not fielded yet; false when it is dead, as it was before there was running.
    public static bool StaysLive(AnimatedFielder fielder, string name)
    {
        RunPlay r = Instance;
        if (r == null || !r.Live || !r.main.theBallScript.bounced)
            return false;
        r.holder = fielder != null ? fielder : (IThrowPlayer)r.keeper;
        if (r.holder == null)
            return false;
        r.holderName = name;
        r.Go(Phase.Held);
        return r.rules.Running || ToStumps(r.holder.Position, out _) > InfieldDead;
    }

    /// The keeper and the bowler come up to their stumps while others chase. False: not one of them.
    public static bool SendToStumps(IFielder f)
    {
        if (Instance == null || !Instance.Live)
            return false;
        bool isKeeper = f.IsKeeper;
        bool covers = !isKeeper && (ReferenceEquals(f, Instance.cover[0]) || ReferenceEquals(f, Instance.cover[1]));
        if (!isKeeper && !covers && !(f is AnimatedFielder a && a.IsBowler))
            return false;
        Vector3 spot = covers ? CoverSpot(ReferenceEquals(f, Instance.cover[1])) : Spot(isKeeper);
        if (Flat(f.Position - spot).magnitude > (isKeeper ? 0.9f : 0.2f))
            f.SetTarget(spot);
        else
            f.Stop();
        return true;
    }

    /// Where he stands: the keeper stops short of the stumps by himself, behind them; the bowler
    /// beside his, on the side the batters are not running.
    private static Vector3 Spot(bool isKeeper) => isKeeper
        ? new Vector3(BallDelivery.BatsmanStumpsX, 0f, 0f)
        : new Vector3(BallDelivery.BowlerStumpsX - 0.15f, 0f, -0.65f * EndPose.NonStrikerSide);

    /// Beside the stumps, on the side the batters are not running.
    private static Vector3 CoverSpot(bool strikers) =>
        strikers ? new Vector3(BallDelivery.BatsmanStumpsX + 0.15f, 0f, -0.65f * EndPose.NonStrikerSide) : Spot(false);

    /// Whoever is after the ball may be the keeper or the bowler: the nearest man free takes his stumps.
    public static void CoverTheEnds(IFielder chasing, IFielder backing)
    {
        if (Instance == null || !Instance.Live || Time.time - Instance.hitAt < CoverAfter)
            return;
        Instance.Cover(true, Instance.keeper, chasing, backing);
        Instance.Cover(false, Bowler(), chasing, backing);
    }

    /// The bowler is a fielder by this long after the hit (s); and the furthest a man comes in from (m).
    private const float CoverAfter = 0.8f, CoverFrom = 45f;

    private void Cover(bool end, IFielder own, IFielder chasing, IFielder backing)
    {
        ref AnimatedFielder now = ref cover[end ? 1 : 0];
        Vector3 spot = CoverSpot(end);
        bool HasIt(IFielder f) => ReferenceEquals(f, chasing) || ReferenceEquals(f, backing);
        // His own man is there or free to be, or whoever has gone for the ball is at these stumps himself.
        if ((own as Object != null && own.Available && !HasIt(own)) ||
            (chasing as Object != null && Flat(chasing.Position - spot).magnitude < 2f * AtSpot && phase != Phase.Loose))
        {
            now = null;
            return;
        }
        if (now != null && (now.Available || ReferenceEquals(now, receiver)) && !HasIt(now))
            return;
        now = null;
        float nearest = CoverFrom;
        foreach (AnimatedFielder f in AnimatedFielder.All)
        {
            if (f == null || f.IsBowler || !f.Available || HasIt(f) || f == cover[end ? 0 : 1] || f == relay)
                continue;
            float d = Flat(f.Position - spot).magnitude;
            if (d < nearest) { now = f; nearest = d; }
        }
    }

    // ---- Each frame -------------------------------------------------------------------------------

    private void Update()
    {
        if (!Live)
            return;
        if (CanCall && Time.time - hitAt > SqueezeTime && main.GetButton(XRButton.RightTrigger))
            rules.Call();
        if (GameSettings.AutoRun)
            RunForHim();
        ReachForIt();
        rules.Step(Time.deltaTime);
    }

    // ---- Sliding in -------------------------------------------------------------------------------

    /// The throw is at the end the player is making for, and it may be close: he should push the bat in.
    public bool SlideOn => ThrowIsAt(PlayersEnd) && rules.ToGo < SlideSoon &&
                           !(PlayerEnd.NonStriker ? rules.NonStrikerSliding : rules.StrikerSliding);
    private const float SlideSoon = 7f;
    /// A batter who slides for himself does so this far out (m).
    private const float SlidesAt = 2.6f;
    private readonly BatPush push = new BatPush();

    private bool PlayersEnd => rules.StrikerMakingFor(true) != PlayerEnd.NonStriker;
    private bool ThrowIsAt(bool end) => Live && rules.Running && !Appeal.Deciding && strikersEnd == end && relay == null &&
                                        (phase == Phase.Throwing || phase == Phase.Flying || phase == Phase.AtStumps);

    /// The player's own bat goes in when he pushes a hand out; his partner's, and his own if he leaves
    /// the running to the game, when the ball is coming to that end.
    private void ReachForIt()
    {
        bool pushed = push.Pushed(Time.time);
        if (!rules.Running)
            return;
        bool striker = !PlayerEnd.NonStriker;
        if (pushed || (GameSettings.AutoRun && ThrowIsAt(PlayersEnd) && rules.ToGo < SlidesAt))
        {
            if (rules.Slide(striker))
            {
                XRInput.SendHaptics(true, 0.6f, 0.15f);
                XRInput.SendHaptics(false, 0.6f, 0.15f);
            }
        }
        if (ThrowIsAt(!PlayersEnd) && rules.ToGo < SlidesAt)
            rules.Slide(!striker);
    }

    /// After the hands and the animations, like ThrowBack.
    private void LateUpdate()
    {
        if (!Live || main.gameState != eGameState.InGame_BallHitLoop)
            return;
        if (Time.time - hitAt > GiveUp && phase != Phase.Loose && phase != Phase.Decision)
        {
            Dead();
            return;
        }
        if (phase != Phase.Loose)
            KeepMenAtStumps();
        switch (phase)
        {
            case Phase.Held: Holding(); break;
            case Phase.Throwing: Winding(); break;
            case Phase.Flying: Fly(); break;
            case Phase.AtStumps: BreakThem(); break;
            case Phase.Broken: if (!rules.Running && !Appeal.Deciding) Dead(); break;
        }
    }

    private void Go(Phase next)
    {
        phase = next;
        since = Time.time;
    }

    private void KeepMenAtStumps()
    {
        if (keeper != null && keeper.Available && !ReferenceEquals(keeper, holder) && !ReferenceEquals(keeper, receiver))
            SendToStumps(keeper);
        AnimatedFielder bowler = Bowler();
        if (bowler != null && bowler.Available && !ReferenceEquals(bowler, holder) && !ReferenceEquals(bowler, receiver))
            SendToStumps(bowler);
        CoverTheEnds(holder as IFielder, null);
        foreach (AnimatedFielder f in cover)
            if (f != null && f.Available && !ReferenceEquals(f, holder) && !ReferenceEquals(f, receiver))
                SendToStumps(f);
    }

    private static AnimatedFielder Bowler()
    {
        foreach (AnimatedFielder f in AnimatedFielder.All)
            if (f.IsBowler)
                return f;
        return null;
    }

    // ---- The throw --------------------------------------------------------------------------------

    private void Holding()
    {
        if (!rules.Running)
        {
            if (holder.HeldFor >= DeepDead)
                Dead();
            return;
        }
        // Already at the stumps with it: he breaks them himself.
        if (ToStumps(holder.Position, out bool nearStrikers) < AtSpot)
        {
            strikersEnd = nearStrikers;
            Go(Phase.AtStumps);
            return;
        }
        if (holder.HeldFor < RunOutRules.QuickHold && !called)
            return;
        bool told = called;
        PickEnd(holder.Position);
        relay = told ? null : OnTheWay();
        if (relay != null)
            relay.Stop();
        holder.BeginThrow(relay != null ? relay.CatchPointFrom(holder.Position) : new Vector3(StumpsX(strikersEnd), 1f, 0f), RunOutRules.HurriedThrow);
        Go(Phase.Throwing);
    }

    /// From the deep with nobody to run out: the man to throw it in through, or null.
    private AnimatedFielder OnTheWay()
    {
        Vector3 stumps = new Vector3(StumpsX(strikersEnd), 0f, 0f);
        if (!RunOutRules.RelayIt(Flat(holder.Position - stumps).magnitude, rules.TimeLeft, ThrowTime(holder.Position, strikersEnd)))
            return null;
        AnimatedFielder best = null;
        float least = float.PositiveInfinity;
        foreach (AnimatedFielder f in AnimatedFielder.All)
        {
            if (f == null || f.IsBowler || !f.Available || ReferenceEquals(f, holder) || f == cover[0] || f == cover[1])
                continue;
            float d = RunOutRules.OnTheWay(holder.Position, stumps, f.Position);
            if (d < least) { best = f; least = d; }
        }
        return best;
    }

    /// The batters get home at both ends together, so it is the end the ball can be at first; one
    /// with a man at it is worth waiting a little longer for.
    private void PickEnd(Vector3 from)
    {
        if (called)
        {
            strikersEnd = calledStrikersEnd;
            called = false;
            return;
        }
        float Cost(bool end)
        {
            float t = ThrowTime(from, end);
            IThrowPlayer man = ManAt(end, RunOutRules.WindUp + t);
            return man != null ? t : t + 0.5f;
        }
        strikersEnd = Cost(true) <= Cost(false);
    }

    private void Winding()
    {
        if (holder.ReadyToRelease)
            Launch();
        else if (!holder.HoldingBall || Time.time - since > MaxWinding)
            Dead();   // put down or lost under him
    }

    private void Launch()
    {
        Vector3 from = holder.ReleasePoint;
        thrownFrom = holder.Position;
        float time = ThrowTime(from, strikersEnd);
        receiver = relay != null ? relay : ManAt(strikersEnd, time);
        atStumps = relay == null && rules.Running && RunOutRules.GoForStumps(receiver != null, rules.TimeLeft, time) || receiver == null;
        flightTo = atStumps ? new Vector3(StumpsX(strikersEnd), BailHeight, 0f) : receiver.CatchPointFrom(thrownFrom);
        flight.Plan(from, flightTo, ThrowFlight.FielderDirect, QuickAim);
        Debug.Log($"[RunPlay] {holder.Name} throws {Flat(flightTo - from).magnitude:F0} m to the {(strikersEnd ? "striker's" : "bowler's")} end, " +
                  $"{(atStumps ? "at the stumps" : "to " + receiver.Name)}, {flight.Time:F2} s; batters home in {(rules.Running ? rules.TimeLeft : 0f):F2} s");
        holder.Release();
        if (!atStumps)
            receiver.ExpectBall(flightTo, thrownFrom, Time.time + flight.Time);
        Rigidbody rb = main.theBallRigidBody;
        rb.isKinematic = true;
        rb.interpolation = RigidbodyInterpolation.None;
        Collider c = main.theBall.GetComponent<Collider>();
        if (c != null)
            c.enabled = false;   // Main switches it back on at the next release
        thrown |= relay == null;
        if (atStumps)
            BackUp();
        Go(Phase.Flying);
    }

    /// The nearest man free runs in behind the stumps, in line with the throw.
    private void BackUp()
    {
        Vector3 stumps = new Vector3(StumpsX(strikersEnd), 0f, 0f);
        Vector3 spot = stumps + Flat(stumps - thrownFrom).normalized * BackUpBehind;
        AnimatedFielder best = null;
        float nearest = BackUpReach;
        foreach (AnimatedFielder f in AnimatedFielder.All)
        {
            if (f == null || f.IsBowler || !f.Available || ReferenceEquals(f, holder))
                continue;
            float d = Flat(f.Position - spot).magnitude;
            if (d < nearest) { best = f; nearest = d; }
        }
        if (best != null)
            best.SetTarget(spot);
    }

    private void Fly()
    {
        float t = Time.time - since;
        Vector3 at = flight.Evaluate(Mathf.Min(t, flight.Time), out Vector3 velocity);
        if (!atStumps)
        {
            // Onto where his hands are now, more toward the end (ThrowBack.Fly).
            float along = Mathf.Clamp01(t / Mathf.Max(flight.Time, 1e-3f));
            at += (receiver.CatchPointFrom(thrownFrom) - flightTo) * (along * along * (3f - 2f * along));
        }
        PutBall(at);
        if (t < flight.Time)
            return;
        if (relay != null)
        {
            // Into the man on the way, who turns and throws it on.
            relay.TakeThrow(velocity);
            holder = relay;
            holderName = relay.Name;
            receiver = relay = null;
            Go(Phase.Held);
            return;
        }
        rules.NoMore();
        if (!atStumps)
        {
            receiver.TakeThrow(velocity);
            holder = receiver;
            receiver = null;
            Go(Phase.AtStumps);
            return;
        }
        float metres = Flat(flightTo - thrownFrom).magnitude;
        // A watched partner who was meant to get out here (PartnerScore): the throw is a good one.
        float chance = PartnerScore.MeantToBeOut ? 0.9f : RunOutRules.HitChance(metres, (int)MatchSetup.Bowling);
        if (Random.value < chance)
            Break(velocity);
        else
        {
            Debug.Log("[RunPlay] missed the stumps");
            GetsAway(velocity, false);
        }
    }

    /// The man with it at the stumps: off come the bails if someone is short; dead once they are in.
    private void BreakThem()
    {
        if (!rules.Running)
        {
            Dead();
            return;
        }
        // Just in ahead of it: off they come anyway, and up they go. Just out of the crease at the
        // start of a run, he waits for them.
        if (Time.time - since < RunOutRules.BreakTime ||
            (rules.StumpsBroken(strikersEnd) == eRunOut.NotOut && (rules.Progress < 0.5f || rules.GoingBack)))
            return;
        Break(new Vector3(strikersEnd ? -2f : 2f, 0f, 0f));
    }

    private void Break(Vector3 velocity)
    {
        TakeBails(strikersEnd, velocity);
        eRunOut gone = rules.StumpsBroken(strikersEnd);
        Debug.Log($"[RunPlay] stumps broken at the {(strikersEnd ? "striker's" : "bowler's")} end: {gone}, " +
                  $"{(rules.Running ? rules.ShortOf(strikersEnd) : 0f):F1} m short, {rules.Completed} run");
        if (gone == eRunOut.NotOut)
        {
            if (phase == Phase.Flying)
                GetsAway(velocity, true);   // straight in off the throw, and on
            else
            {
                Go(Phase.Broken);
                float inBy = rules.ReachAt(strikersEnd) - (rules.Running ? rules.ShortOf(strikersEnd) : 0f);
                if (inBy < AppealRules.TooClose)
                    Appeal.UpToThird(false, "Just in", Look(), null);
                else
                    Appeal.Up(false, Appeal.StumpsPause, "Just in");
            }
            return;
        }
        Out = gone;
        OutAtStrikersEnd = strikersEnd;
        float shortBy = rules.ShortOf(strikersEnd), reach = rules.ReachAt(strikersEnd);
        rules.BallDead();
        Dismissals.GiveRunOut();
        if (shortBy > AppealRules.CloseRunOut)
        {
            Dead();
            return;
        }
        Go(Phase.Decision);
        if (shortBy - reach < AppealRules.TooClose)
            Appeal.UpToThird(true, "", Look(), Dead);
        else
            Appeal.Up(true, Appeal.StumpsPause, "", Dead);
    }

    /// The third umpire's camera, on the far side of the pitch from where the ball came in.
    private ReviewShot Look() => ReviewShot.AtCrease(strikersEnd, Time.time, thrownFrom.z > 0f ? -1f : 1f);

    /// Past the stumps, and nobody has it: a ball in the field again, for whoever is backing up to
    /// chase and for the batters to run on.
    private void GetsAway(Vector3 velocity, bool hitThem)
    {
        Vector3 along = Flat(velocity).normalized;
        Vector3 from = new Vector3(StumpsX(strikersEnd), 0f, 0f) + along * 0.8f;
        from.y = BallFlight.GroundY(from) + 0.3f;
        PutBall(from);
        Rigidbody rb = main.theBallRigidBody;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.angularVelocity = Vector3.zero;
        float room = (field != null ? field.BoundaryRadius : 50f) - Flat(from).magnitude;
        rb.linearVelocity = along * RunOutRules.RunsOnAt(Flat(velocity).magnitude, hitThem, room);
        Collider c = main.theBall.GetComponent<Collider>();
        if (c != null)
            c.enabled = true;
        rules.Overthrown();
        holder = receiver = null;
        if (field != null)
            field.LooseAgain();
        Debug.Log($"[RunPlay] past the stumps at {rb.linearVelocity.magnitude:F0} m/s: overthrows on");
        Go(Phase.Loose);
    }

    private static void TakeBails(bool strikers, Vector3 velocity)
    {
        Vector3 along = Flat(velocity).normalized;
        foreach (Bail bail in FindObjectsByType<Bail>(FindObjectsSortMode.None))
            if (bail.transform.position.x > 0f == strikers)
                bail.TakeOff(along * 0.35f + new Vector3(0f, 0.6f, Random.Range(-0.2f, 0.2f)));
    }

    private void PutBall(Vector3 at)
    {
        main.theBall.transform.position = at;
        main.theBallRigidBody.position = at;
    }

    private void Dead()
    {
        Live = false;
        main.currentFielderName = holderName;
        main.gameState = eGameState.InGame_BallFielded;
    }

    // ---- Judging a run ------------------------------------------------------------------------------

    /// Seconds until the ball could be at one end or the other, as things stand.
    private float BallBack()
    {
        float windUp = RunOutRules.QuickHold + RunOutRules.WindUp;
        switch (phase)
        {
            case Phase.Loose:
                if (field == null || !field.FieldedIn(out float meet, out Vector3 at, out meetIsCatch))
                    return float.MaxValue;   // nobody gets there before the rope
                return meet * Legs / RunOutRules.HurriedLegs + windUp + Nearest(at);   // they hurry once a run is called
            case Phase.Held:
                return Mathf.Max(0f, windUp - holder.HeldFor) + Nearest(holder.Position);
            case Phase.Throwing when relay != null:
                return Mathf.Max(0f, RunOutRules.WindUp - (Time.time - since)) + Between(holder.Position, relay.Position) + windUp + Nearest(relay.Position);
            case Phase.Flying when relay != null:
                return Mathf.Max(0f, flight.Time - (Time.time - since)) + windUp + Nearest(relay.Position);
            case Phase.Throwing:
                return Mathf.Max(0f, RunOutRules.WindUp - (Time.time - since)) + ThrowTime(holder.Position, strikersEnd);
            case Phase.Flying:
                return Mathf.Max(0f, flight.Time - (Time.time - since));
            default:
                return 0f;
        }
    }

    private static float Nearest(Vector3 from) => Mathf.Min(ThrowTime(from, true), ThrowTime(from, false));

    /// Automatic running (a setting): only what is safely there, and back if it stops being.
    private void RunForHim()
    {
        if (!CanCall || Time.time - hitAt < Seen)
            return;
        float back = BallBack(), one = RunningRules.TimeFor(0f, 0f);
        if (!rules.Running)
        {
            if (!meetIsCatch && RunOutRules.Safe(back, one, AutoMargin))
                rules.Call();
        }
        else if (!rules.GoingBack && rules.Progress < 0.35f && !RunOutRules.Safe(back, rules.TimeLeft, 0f))
            rules.Stop();
        else if (!rules.GoingBack && !rules.AnotherCalled && rules.Progress > 0.7f && RunOutRules.Safe(back, rules.TimeLeft + one, AutoMargin))
            rules.Call();
    }

    // ---- Where ----------------------------------------------------------------------------------------

    private static float StumpsX(bool strikers) => strikers ? BallDelivery.BatsmanStumpsX : BallDelivery.BowlerStumpsX;

    private static float ToStumps(Vector3 from, out bool strikers)
    {
        float a = Flat(from - new Vector3(StumpsX(true), 0f, 0f)).magnitude, b = Flat(from - new Vector3(StumpsX(false), 0f, 0f)).magnitude;
        strikers = a <= b;
        return Mathf.Min(a, b);
    }

    private static float ThrowTime(Vector3 from, bool strikers) =>
        ThrowFlight.TimeFor(Flat(from - new Vector3(StumpsX(strikers), 0f, 0f)).magnitude, ThrowFlight.FielderDirect, QuickAim);

    private static float Between(Vector3 a, Vector3 b) => ThrowFlight.TimeFor(Flat(a - b).magnitude, ThrowFlight.FielderDirect, QuickAim);

    /// The keeper (or the bowler), or the man covering for him, if he will be at those stumps `within` seconds from now.
    private IThrowPlayer ManAt(bool strikers, float within)
    {
        AnimatedFielder bowler = strikers ? null : Bowler();
        IFielder own = strikers ? keeper : bowler;
        AnimatedFielder other = cover[strikers ? 1 : 0];
        return WillBeAt(own, Spot(strikers), within) ? (IThrowPlayer)own : WillBeAt(other, CoverSpot(strikers), within) ? other : null;
    }

    private bool WillBeAt(IFielder man, Vector3 spot, float within) =>
        man as Object != null && !ReferenceEquals(man, holder) && man.Available &&
        Flat(man.Position - spot).magnitude - AtSpot <= within * man.RunSpeed;

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
