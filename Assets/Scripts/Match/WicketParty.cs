using UnityEngine;

/// <summary>
/// Who celebrates a wicket and how the ground takes it, for each way of getting out (2026-12-25,
/// roadmap I4: every wicket was the bowler's, arms up, and a run out or an lbw drew "Great catch!"
/// and no crowd). Pure rules, so EditMode tests hold them; WicketMoment poses the players,
/// TeamTalk says the words, CrowdController and MatchSounds move the stands.
///
///   bowled, c and b     the bowler, arms up, his side in to him; the full roar
///   caught              the catcher runs in to the bowler, arms up
///   caught behind       round the keeper; the bowler punches the air
///   lbw                 the bowler punches the air; the umpire's finger was the wait, so no gap
///   stumped             the keeper's, arms up; the bowler claps him
///   run out             the fielder's who threw it (or the keeper's), the bowler claps
///   hit wicket          a gasp first, then a cheer smaller than the others: nobody did much
/// </summary>
public static class WicketParty
{
    public enum Star { Bowler, Catcher, Keeper }

    public struct Plan
    {
        /// Whose wicket it is: the side runs in to him (a catcher in the deep comes in to the bowler).
        public Star star;
        public Celebration.Pose bowler, starPose;
        /// What the players nearest shout: a TeamTalk line group.
        public string line;
        /// The crowd's surge (CrowdController, 0..1) and the roar's volume against a bowled's.
        public float crowd, roar;
        /// Seconds before the stands and the side react; with a gasp, the crowd's "ooh" fills them.
        public float wait;
        public bool gasp;
    }

    public static Plan For(eHowOut how)
    {
        var p = new Plan
        {
            star = Star.Bowler, bowler = Celebration.Pose.ArmsUp, starPose = Celebration.Pose.ArmsUp,
            line = "wicket", crowd = 1f, roar = 1f, wait = 0f,
        };
        switch (how)
        {
            case eHowOut.Caught:
                p.star = Star.Catcher;
                p.line = "catch";
                break;
            case eHowOut.CaughtBehind:
                p.star = Star.Keeper;
                p.bowler = Celebration.Pose.FistPump;
                p.line = "catch";
                break;
            case eHowOut.CaughtAndBowled:
                p.line = "catch";
                break;
            case eHowOut.Lbw:
                p.bowler = Celebration.Pose.FistPump;
                p.roar = 0.9f;
                break;
            case eHowOut.Stumped:
                p.star = Star.Keeper;
                p.bowler = Celebration.Pose.Clap;
                p.line = "stumped";
                break;
            case eHowOut.RunOut:
                p.star = Star.Catcher;
                p.bowler = Celebration.Pose.Clap;
                p.line = "runout";
                break;
            case eHowOut.HitWicket:
                p.bowler = Celebration.Pose.Clap;
                p.crowd = 0.7f;
                p.roar = 0.7f;
                p.wait = 0.8f;
                p.gasp = true;
                break;
        }
        return p;
    }

    /// How this ball's batter is out, as the scorebook has it when it calls HUD.BallScored: what was
    /// given (Dismissals), else what the ball died as. A ball that ended as missed with nothing given
    /// is a partner's nick to the keeper (PartnerScore).
    public static eHowOut How(eHowOut given, eGameState state, string fielder)
    {
        if (given != eHowOut.None)
            return given;
        eHowOut how = BallLedgerMath.HowOut(state, fielder);
        return how != eHowOut.None ? how : eHowOut.CaughtBehind;
    }

    /// Now, from the match (null-safe in a scene without one).
    public static eHowOut HowNow()
    {
        Main inst = Main.Instance;
        return inst == null ? Dismissals.Pending : How(Dismissals.Pending, inst.gameState, inst.currentFielderName);
    }

    /// The words the voices have for a group: the clips for "stumped" and "runout" come with the next
    /// voice render (Tools/voices/build_voices.py), and until then "stop" ("Nice work!", "Well
    /// fielded!") says it rather than nothing.
    public static string Spoken(string line, System.Func<string, bool> has) =>
        has(line) ? line : line == "runout" || line == "stumped" ? "stop" : line;

    /// Would someone running from `from` to `to` go within `clear` m of `who` (on the ground)? Nobody
    /// runs through the player at the crease to reach the keeper.
    public static bool PassesNear(Vector3 from, Vector3 to, Vector3 who, float clear)
    {
        from.y = to.y = who.y = 0f;
        Vector3 along = to - from;
        float t = along.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(who - from, along) / along.sqrMagnitude) : 0f;
        return (from + along * t - who).sqrMagnitude < clear * clear;
    }
}
