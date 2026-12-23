using UnityEngine;

/// <summary>Who may ask for a review: the side given out, or the side turned down.</summary>
public enum eReviewSide { Batting, Fielding }

/// <summary>One line of the ball-tracking answer.</summary>
public enum eTracking { No, UmpiresCall, Yes }

/// <summary>
/// Reviews (DRS, 2026-12-23): how many each side has left this innings. A side keeps its review when the
/// decision is changed, or stands only on umpire's call; otherwise it is gone. LBWs only: run outs and
/// stumpings go to the third umpire by themselves, and the umpire never gets a catch wrong.
/// </summary>
public static class Reviews
{
    /// Two each; one each in a match of one or two overs.
    public const int Each = 2, ShortEach = 1, ShortOvers = 2;

    public static int Batting { get; private set; } = Each;
    public static int Fielding { get; private set; } = Each;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => NewInnings(0);

    /// totalOvers 0: no limit.
    public static void NewInnings(int totalOvers) => Batting = Fielding = For(totalOvers);

    public static int For(int totalOvers) => totalOvers > 0 && totalOvers <= ShortOvers ? ShortEach : Each;

    public static int Left(eReviewSide side) => side == eReviewSide.Batting ? Batting : Fielding;

    /// The review is over: `changed` the decision, or left it standing on umpire's call.
    public static void Used(eReviewSide side, bool changed, bool umpiresCall)
    {
        if (changed || umpiresCall)
            return;
        if (side == eReviewSide.Batting) Batting = Mathf.Max(0, Batting - 1);
        else Fielding = Mathf.Max(0, Fielding - 1);
    }

    /// "2 reviews left", "1 review left", "No reviews left".
    public static string LeftText(eReviewSide side)
    {
        int n = Left(side);
        return n == 0 ? "No reviews left" : n == 1 ? "1 review left" : $"{n} reviews left";
    }

    /// A computer captain asks: usually when it was out, now and then when it was near.
    public static bool CaptainAsks(bool wouldBeOut, bool near, float random01) =>
        random01 < (wouldBeOut ? 0.65f : near ? 0.12f : 0f);
}

/// <summary>What ball tracking has to go on, metres in the batter's frame (off side positive).</summary>
public struct LbwCase
{
    /// NaN: it did not pitch.
    public float pitchLine;
    public float impactLine, lineAtStumps, heightAtStumps;
    public bool playedAShot;
    /// Time.time the pad was hit.
    public float struckAt;
}

/// <summary>Ball tracking's three answers and what they come to. The centre of the ball decides; where only
/// part of it is in line with the stumps, or would hit them, it is umpire's call.</summary>
public struct BallTracking
{
    public eTracking pitching, impact, wickets;
    public string pitchingText, impactText, wicketsText;

    public static BallTracking Read(in LbwCase c)
    {
        const float half = BallLedgerMath.StumpHalfWidth, r = BallFlight.Radius;
        var t = new BallTracking();
        bool full = float.IsNaN(c.pitchLine);
        t.pitching = !full && c.pitchLine < -half ? eTracking.No : eTracking.Yes;
        t.pitchingText = full ? "Full toss" : c.pitchLine < -half ? "Outside leg" : c.pitchLine > half ? "Outside off" : "In line";

        float wide = Mathf.Abs(c.impactLine);
        bool off = c.impactLine > 0f;
        if (wide <= half || (off && !c.playedAShot))
        {
            t.impact = eTracking.Yes;
            t.impactText = wide <= half ? "In line" : "Outside off, no shot";
        }
        else
        {
            t.impact = wide <= half + r ? eTracking.UmpiresCall : eTracking.No;
            t.impactText = t.impact == eTracking.UmpiresCall ? "Umpire's call" : off ? "Outside off" : "Outside leg";
        }

        float past = Mathf.Max(Mathf.Abs(c.lineAtStumps) - half, c.heightAtStumps - BallLedgerMath.StumpHeight);
        t.wickets = past <= 0f ? eTracking.Yes : past <= r ? eTracking.UmpiresCall : eTracking.No;
        t.wicketsText = t.wickets == eTracking.Yes ? "Hitting" : t.wickets == eTracking.UmpiresCall ? "Umpire's call" : "Missing";
        return t;
    }

    /// Out? Any "no" and he is not; otherwise umpire's call leaves it as it was given.
    public bool Out(bool given)
    {
        if (pitching == eTracking.No || impact == eTracking.No || wickets == eTracking.No)
            return false;
        return !OnUmpiresCall || given;
    }

    public bool OnUmpiresCall => pitching != eTracking.No && impact != eTracking.No && wickets != eTracking.No &&
                                 (impact == eTracking.UmpiresCall || wickets == eTracking.UmpiresCall);

    /// The one thing that decided it, for under the decision.
    public string Because(bool isOut) =>
        isOut ? OnUmpiresCall ? "Umpire's call" : "Hitting"
        : pitching == eTracking.No ? "Pitched outside leg"
        : impact == eTracking.No ? "Hit " + impactText.ToLowerInvariant()
        : wickets == eTracking.No ? "Missing the stumps" : "Umpire's call";
}

/// <summary>
/// The umpire sees an LBW once, at full speed: right about the plain ones, and sometimes wrong about the
/// close ones, which is what reviews are for.
/// </summary>
public static class UmpireEyes
{
    /// The most he misreads by (m): where it pitched, where it hit, and where it was going.
    public const float Pitch = 0.04f, Impact = 0.04f, Line = 0.08f, Height = 0.1f;

    /// rand01 is asked four times; small errors are likelier than big ones.
    public static LbwCase See(LbwCase c, System.Func<float> rand01)
    {
        c.pitchLine += Slip(rand01) * Pitch;
        c.impactLine += Slip(rand01) * Impact;
        c.lineAtStumps += Slip(rand01) * Line;
        c.heightAtStumps += Slip(rand01) * Height;
        return c;
    }

    /// -1 to 1.
    private static float Slip(System.Func<float> rand01)
    {
        float s = rand01() * 2f - 1f;
        return s * Mathf.Abs(s);
    }

    public static LbwRules.Verdict Judge(in LbwCase c) =>
        LbwRules.Judge(c.pitchLine, c.impactLine, c.lineAtStumps, c.heightAtStumps, c.playedAShot);
}
