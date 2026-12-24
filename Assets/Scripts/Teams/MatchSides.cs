using CricketVR.LocalMatch;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// The two real sides in the match being played (TeamBook): quick play's, as picked in the menu
/// (MatchSetup.YourTeam and TheirTeam), or a Local Match's, one for each player. None in a career, the
/// nets or the replay theatre, nor in a match saved before there were teams: those keep their own names
/// and colours.
/// </summary>
public static class MatchSides
{
    /// Both sides, or false.
    public static bool Now(out SquadTeam batting, out SquadTeam bowling)
    {
        batting = bowling = null;
        if (CareerMatchSession.Active || ReplayTheatre.Active || SceneManager.GetActiveScene().name != CareerMatchSession.MatchScene)
            return false;
        if (LocalMatchSession.Active)
            return Of(LocalMatchSession.Config, LocalMatchSession.Machine?.State, out batting, out bowling);
        batting = TeamBook.Find(MatchSetup.YourTeam);
        bowling = TeamBook.Find(MatchSetup.TheirTeam);
        return batting != null && bowling != null;
    }

    /// A Local Match's: whose turn it is to bat says which is which.
    public static bool Of(LocalMatchConfig config, LocalMatchState state, out SquadTeam batting, out SquadTeam bowling)
    {
        batting = bowling = null;
        if (config == null)
            return false;
        SquadTeam one = TeamBook.Find(config.team1), two = TeamBook.Find(config.team2);
        if (one == null || two == null)
            return false;
        bool first = (state != null ? state.battingPlayer : config.FirstBatter) == config.player1;
        batting = first ? one : two;
        bowling = first ? two : one;
        return true;
    }

    /// Shirts nearer than this look alike across the ground (0 the same, 1.7 black and white).
    public const float Alike = 0.36f;

    public static float Apart(Color a, Color b) =>
        new Vector3(a.r - b.r, a.g - b.g, a.b - b.b).magnitude;

    /// The fielding side is in its change kit when its own would look like the batters', and the other less so.
    public static bool Changes(SquadTeam batting, SquadTeam fielding)
    {
        float own = Apart(batting.shirt, fielding.shirt);
        return own < Alike && Apart(batting.shirt, fielding.trim) > own;
    }
}
