/// <summary>
/// Whether the fielder who is going to take a ball calls for it, and how loud (2026-12-07: only a
/// high catch is shouted, so it carries and the others stay out; a flatter catch is called moderately;
/// a ground ball only when a team-mate close to him is going for it too, and softly). Pure, so it
/// can be tested. Once a ball, by the taker only: AnimatedFielderManagement sees to that.
/// </summary>
public static class CallDecision
{
    /// A catch off the ground by at least this (m), with at least this long to wait for it (s): a
    /// reflex catch at slip is taken, not called.
    public const float CatchMinHeight = 0.3f, CatchMinSeconds = 0.7f;
    /// Two are converging on a ground ball if the other would be there no more than this later (s),
    /// within this of the taker's spot (m), and both have at least this far to run (m).
    public const float RivalSeconds = 0.6f, RivalGap = 6f, MinRun = 3f;
    /// ...and they are this close to each other as they set off (m).
    public const float CloseBy = 15f;
    /// A catch whose ball goes at least this high (m) is a skier.
    public const float HighApex = 8f;

    public enum Shout { None, Soft, Moderate, Loud }

    public struct Ball
    {
        /// Not yet bounced where it would be taken.
        public bool airborne;
        public float meetHeight, secondsToTake, takerRun;
        /// The highest the ball gets before it is taken (m over the ground).
        public float apex;
    }

    public struct Rival
    {
        public float secondsBehind, meetGap, run;
        /// How far he is from the taker now.
        public float apart;
    }

    public static bool IsCatch(Ball b) => b.airborne && b.meetHeight >= CatchMinHeight && b.secondsToTake >= CatchMinSeconds;

    public static bool Converging(Ball b, Rival r) =>
        r.secondsBehind <= RivalSeconds && r.meetGap <= RivalGap && r.run >= MinRun && b.takerRun >= MinRun &&
        r.apart <= CloseBy;

    public static Shout Decide(Ball b, bool converging) =>
        IsCatch(b) ? (b.apex >= HighApex ? Shout.Loud : Shout.Moderate)
        : !b.airborne && converging ? Shout.Soft : Shout.None;
}
