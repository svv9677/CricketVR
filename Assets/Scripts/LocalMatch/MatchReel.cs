using System.Collections.Generic;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Which balls make the match's highlights (2026-12-25, roadmap I6), and which stretch of each: pure
    /// rules over what the laptop already receives. Wickets, sixes, fours and the ball that ended it, at
    /// most `Most`: when it is full the least of them gives way (the older of two equals), and what is
    /// left stays in the order it was bowled.
    /// </summary>
    public sealed class MatchReel
    {
        public const int Most = 12;
        /// Shown from this long before the ball is let go, for no longer than this (seconds).
        public const float Before = 1.4f, Longest = 9f;

        public sealed class Clip
        {
            public string title = "", caption = "";
            public int weight;
            /// The match as it stood, for the sides' kits.
            public LocalMatchState state;
            /// The telemetry packets, as received.
            public List<byte[]> frames;
        }

        private readonly List<Clip> clips = new List<Clip>();
        public IReadOnlyList<Clip> Clips => clips;

        public void Clear() => clips.Clear();

        /// What a ball is worth: 0 is not a highlight.
        public static int Weight(LocalBallResult r)
        {
            if (r == null) return 0;
            int w = r.isWicket ? 100 : r.boundary == 6 ? 60 : r.boundary == 4 ? 30 : 0;
            if (r.state != null && r.state.phase == (int)eLocalPhase.MatchOver) w += 80;
            return w;
        }

        public bool Wants(int weight)
        {
            if (weight <= 0) return false;
            if (clips.Count < Most) return true;
            foreach (Clip c in clips)
                if (c.weight <= weight) return true;
            return false;
        }

        public void Add(Clip clip)
        {
            if (clip?.frames == null || clip.frames.Count < 2 || !Wants(clip.weight)) return;
            if (clips.Count >= Most)
            {
                int least = 0;
                for (int i = 1; i < clips.Count; i++)
                    if (clips[i].weight < clips[least].weight) least = i;
                clips.RemoveAt(least);
            }
            clips.Add(clip);
        }

        /// "SIX" over "Rohit off Bumrah · 45/1 (4.3 ov)"; a wicket's caption is the scorecard's line.
        public static void Describe(LocalBallResult r, string batter, string bowler, out string title, out string caption)
        {
            title = r.outcomeText ?? "";
            string score = r.state != null ? $"{r.state.runs}/{r.state.wickets} ({r.state.overs}.{r.state.balls} ov)" : "";
            string who = r.isWicket && !string.IsNullOrEmpty(r.howOut) ? r.howOut
                       : string.IsNullOrEmpty(batter) ? "" : string.IsNullOrEmpty(bowler) ? batter : $"{batter} off {bowler}";
            caption = who.Length > 0 && score.Length > 0 ? $"{who}  ·  {score}" : who + score;
        }

        /// The frames to show, from their times and states: [from, to). All of them when the release was not seen.
        public static void Trim(IReadOnlyList<float> times, IReadOnlyList<byte> states, out int from, out int to)
        {
            from = 0;
            to = times.Count;
            int release = -1;
            for (int i = 0; i < states.Count && release < 0; i++)
                if (states[i] >= (byte)eGameState.InGame_DeliverBall && states[i] < (byte)eGameState.InGame_ResetToReady)
                    release = i;
            if (release < 0) return;
            while (from < release && times[from] < times[release] - Before) from++;
            while (to > release + 1 && times[to - 1] > times[from] + Longest) to--;
        }
    }
}
