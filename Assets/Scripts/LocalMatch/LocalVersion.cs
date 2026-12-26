namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Whether the headset and the laptop page speak the same language. They are updated separately - the
    /// headset by installing, the page by publishing - so either can be behind. Each tells the other its
    /// number as they meet: the laptop with the room's settings, the headset with "hello". A side that
    /// sends none is from before 2026-12-23.
    ///
    /// They still play when the numbers differ, since most of a match works across versions; the players
    /// are told what to update, and what needs the newer one is left out.
    /// </summary>
    public static class LocalVersion
    {
        /// One more whenever what is sent changes (LocalVersionTests notices).
        public const int Current = 5;
        /// The first with reviews and the choice of end to throw to.
        public const int Reviews = 2;
        /// The first with ball reports, the bowler's own appeal, and tiredness and form.
        public const int Spells = 3;
        /// The first with real teams: their bowlers, by place, are not the older one's.
        public const int Teams = 4;
        /// The first with weather, the commentator's lines and boundaries for the highlights.
        public const int Weather = 5;

        public static bool Same(int theirs) => theirs == Current;

        /// For the player at this device; empty when they match.
        public static string Message(int theirs, bool onHeadset)
        {
            if (Same(theirs))
                return "";
            bool theyAreOlder = theirs < Current;
            if (onHeadset)
                return theyAreOlder
                    ? "The laptop page is older than this headset. Reload the page; if this stays, the new page is not published yet. " +
                          (theirs < Reviews ? "Bowler reviews, throws, appeals and ball reports are off."
                              : theirs < Spells ? "Bowler appeals, ball reports and tiredness are off." : theirs < Teams ? "The teams are off." : "The weather, commentary and highlights are off.")
                    : "This headset is older than the laptop page. Install the latest build.";
            return theyAreOlder
                ? "The headset is older than this page. Install the latest build on it."
                : "This page is older than the headset. Reload it.";
        }
    }
}
