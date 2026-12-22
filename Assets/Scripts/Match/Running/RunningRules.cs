using UnityEngine;

/// <summary>What the stumps being broken did.</summary>
public enum eRunOut { NotOut, Striker, NonStriker }

/// <summary>
/// The two batters between the wickets, without a scene. They cross together, so one number does for
/// both: how much of this run is done (0 at the ends they set off from, 1 at the other). Runs count as
/// they are finished. RunPlay steps it, and asks it who is out when stumps are broken.
/// </summary>
public class RunningRules
{
    /// Popping crease to popping crease, metres.
    public const float Length = BallDelivery.BatsmanStumpsX - BallDelivery.BowlerStumpsX - 2f * BallDelivery.PoppingCreaseDistance;
    /// A padded batter with a bat: top speed (m/s), and how fast he gets there and pulls up (m/s²).
    public const float TopSpeed = 6.8f, Acceleration = 6.5f, Braking = 11f;
    /// The bat run in ahead of him, or left behind him in the crease (m).
    public const float BatReach = 0.9f;

    public int Completed { get; private set; }
    /// Of the run being run, 0 to 1.
    public float Progress { get; private set; }
    public bool Running { get; private set; }
    /// Sent back: making for the ends they left.
    public bool GoingBack { get; private set; }
    /// Another run is on as soon as this one is done.
    public bool AnotherCalled { get; private set; }
    public float Speed { get; private set; }

    /// The most run off one ball: a sixth would read as a six over the rope.
    public const int Most = 5;
    private bool noMore, dead;

    public void Clear()
    {
        noMore = dead = false;
        Completed = 0;
        Progress = Speed = 0f;
        Running = GoingBack = AnotherCalled = false;
    }

    /// "Yes!": off they go; or, already running, another one after this.
    public void Call()
    {
        if (noMore || Completed + (Running && !GoingBack ? 1 : 0) >= Most)
            return;
        if (!Running)
        {
            Running = true;
            GoingBack = false;
            Speed = 0f;
        }
        else if (GoingBack)
            GoingBack = false;   // changed his mind again: they turn (Step brakes them first)
        else
            AnotherCalled = true;
    }

    /// "No!": no more after this one, and back if they are not yet halfway.
    public void Stop()
    {
        AnotherCalled = false;
        if (Running && !GoingBack && Progress < 0.5f)
            GoingBack = true;
    }

    /// The ball is back at the stumps: no more after this one, but this one goes on.
    public void NoMore()
    {
        noMore = true;
        AnotherCalled = false;
    }

    /// The throw got past everyone: they may run again.
    public void Overthrown() => noMore = dead;

    /// A wicket: the run they are on does not count, though they carry on to the end of it.
    public void BallDead()
    {
        NoMore();
        dead = true;
    }

    public void Step(float dt)
    {
        if (!Running)
            return;
        // Signed speed toward the far end; braking is quicker than getting going.
        float want = GoingBack ? -TopSpeed : TopSpeed;
        bool braking = Speed * want < 0f;
        Speed = Mathf.MoveTowards(Speed, want, (braking ? Braking : Acceleration) * dt);
        Progress += Speed * dt / Length;
        if (Progress >= 1f && dead)
        {
            Progress = 1f;
            Speed = 0f;
            Running = false;
        }
        else if (Progress >= 1f)
        {
            Completed++;
            Progress = 0f;
            Speed = 0f;   // the turn: from a standstill
            Running = AnotherCalled;
            AnotherCalled = false;
        }
        else if (Progress <= 0f)
        {
            Progress = 0f;
            if (GoingBack)
            {
                Speed = 0f;
                Running = GoingBack = AnotherCalled = false;
            }
        }
    }

    /// How far the striker is from his own crease, 0 to 1 (1: he is at the bowler's end).
    public float StrikerAlong => Completed % 2 == 0 ? Progress : 1f - Progress;

    /// Metres from the crease at that end to the batter nearer it.
    public float ShortOf(bool strikersEnd) => Mathf.Min(Progress, 1f - Progress) * Length;

    /// The stumps are broken at that end: who is out. The batter nearer it, if neither he nor his
    /// bat is in (Law 38: until they cross, the one who left it).
    public eRunOut StumpsBroken(bool strikersEnd)
    {
        if (!Running || ShortOf(strikersEnd) <= BatReach)
            return eRunOut.NotOut;
        bool strikerNearer = strikersEnd ? StrikerAlong < 0.5f : StrikerAlong >= 0.5f;
        return strikerNearer ? eRunOut.Striker : eRunOut.NonStriker;
    }

    /// Seconds for one run from a standstill, or from `progress` at `speed`.
    public static float TimeFor(float progress, float speed)
    {
        float left = (1f - progress) * Length;
        float toTop = (TopSpeed - speed) / Acceleration;
        float covered = (speed + TopSpeed) * 0.5f * toTop;
        if (covered >= left)
            return (-speed + Mathf.Sqrt(speed * speed + 2f * Acceleration * left)) / Acceleration;
        return toTop + (left - covered) / TopSpeed;
    }

    /// Seconds until this run is done as it is going now (a full run if they are standing).
    public float TimeLeft => TimeFor(Running ? Progress : 0f, Mathf.Max(0f, Speed));
}

/// <summary>The field's side of a run out: how long a throw takes and how likely it is to hit.</summary>
public static class RunOutRules
{
    /// Picked up and into the throw when a run is on; with nobody running he takes his time.
    public const float QuickHold = 0.25f;
    /// The throw's arm comes over this long after he starts it (AnimatedFielder's release).
    public const float WindUp = 0.82f;
    /// The keeper or bowler, from taking it to the bails coming off.
    public const float BreakTime = 0.25f;

    /// Chance a throw from this far hits the stumps, by the side's level (Easy .. Pro).
    public static float HitChance(float metres, int level) =>
        Mathf.Clamp(0.62f - 0.0125f * metres, 0.08f, 0.6f) * (0.7f + 0.1f * Mathf.Clamp(level, 0, 3));

    /// He goes for the stumps himself when nobody is there to take it, or when waiting for the man
    /// there to break them would be too late.
    public static bool GoForStumps(bool manThere, float batterHome, float throwTime) =>
        !manThere || (batterHome > throwTime - 0.15f && batterHome < throwTime + BreakTime + 0.1f);

    /// How fast a throw that beat the stumps runs on (m/s): slower for one that hit them on its way
    /// through, and never so fast that it would reach a rope `metres` away. Overthrows are run.
    public static float RunsOnAt(float throwSpeed, bool hitThem, float metres) =>
        Mathf.Min(throwSpeed * (hitThem ? 0.3f : 0.55f), BallFlight.OutfieldRollSpeedFor(Mathf.Max(1f, metres - 5f)));

    /// Is there a run in it: will they be home, with this much to spare, before the ball is back?
    public static bool Safe(float ballBack, float runTime, float margin) => runTime + margin <= ballBack;
}
