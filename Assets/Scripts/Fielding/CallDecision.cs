/// <summary>
/// Whether the fielder who is going to take a ball shouts for it (2026-12-07: "only if it's in the
/// air (a catch), or if two fielders are both running at it"). Pure, so it can be tested. Once a
/// ball, by the taker only: AnimatedFielderManagement sees to that.
/// </summary>
public static class CallDecision
{
    /// A catch off the ground by at least this (m), with at least this long to wait for it (s): a
    /// reflex catch at slip is taken, not called.
    public const float CatchMinHeight = 0.3f, CatchMinSeconds = 0.7f;
    /// Two are converging on a ground ball if the other would be there no more than this later (s),
    /// within this of the taker's spot (m), and both have at least this far to run (m).
    public const float RivalSeconds = 0.6f, RivalGap = 6f, MinRun = 3f;

    public struct Ball
    {
        /// Not yet bounced where it would be taken.
        public bool airborne;
        public float meetHeight, secondsToTake, takerRun;
    }

    public struct Rival
    {
        public float secondsBehind, meetGap, run;
    }

    public static bool IsCatch(Ball b) => b.airborne && b.meetHeight >= CatchMinHeight && b.secondsToTake >= CatchMinSeconds;

    public static bool Converging(Ball b, Rival r) =>
        r.secondsBehind <= RivalSeconds && r.meetGap <= RivalGap && r.run >= MinRun && b.takerRun >= MinRun;

    public static bool ShouldCall(Ball b, bool converging) => IsCatch(b) || (!b.airborne && converging);
}
