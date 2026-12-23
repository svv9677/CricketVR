using UnityEngine;

/// <summary>
/// A way of getting out that the ball's end state cannot tell on its own. Bowled and caught are read
/// from the state the ball died in (InGame_Bowled, InGame_BallFielded); LBW, stumped and hit wicket all
/// end as a missed ball, so whoever judges them (BodyContact, KeeperCatcher, HitWicket) says so here first and then ends
/// the ball. HUD scores the wicket and names it, and BallLedger records it. Cleared for each new ball.
/// </summary>
public static class Dismissals
{
    /// How this ball's batter is out, or None: LBW, Stumped, RunOut or HitWicket only.
    public static eHowOut Pending { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Clear() => Pending = eHowOut.None;

    /// Give him out. False when he cannot be (a no-ball or a free hit).
    public static bool Give(eHowOut how)
    {
        if (NoBalls.Protected)
            return false;
        Pending = how;
        return true;
    }

    /// A run out (RunPlay): off a no-ball or a free hit too.
    public static void GiveRunOut() => Pending = eHowOut.RunOut;

    /// The words over the stumps for one of these; null for any other.
    public static string Label(eHowOut how) =>
        how == eHowOut.Lbw ? "LBW" : how == eHowOut.Stumped ? "STUMPED" : how == eHowOut.RunOut ? "RUN OUT" :
        how == eHowOut.HitWicket ? "HIT WICKET" : null;

    /// As the scorecard writes it ("lbw b Khan", "st wk b Khan"); null for any other.
    public static string HowOut(eHowOut how, string bowler) =>
        how == eHowOut.Lbw ? $"lbw b {bowler}" : how == eHowOut.Stumped ? $"st wk b {bowler}" :
        how == eHowOut.HitWicket ? $"hit wkt b {bowler}" : null;

    /// A run out as the scorecard writes it: "run out (Point)", with who fielded it if that is known.
    public static string RunOutBy(string fielder) =>
        string.IsNullOrEmpty(fielder) ? "run out" : $"run out ({fielder})";
}
