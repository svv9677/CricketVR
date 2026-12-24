using System;
using UnityEngine;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// What the bowler is told about the ball just bowled (G1): where he aimed and where it went, where it
    /// would have passed the stumps, and what the batter made of it. The headset measures it (BallRecord)
    /// and sends it on its own, after the result.
    /// </summary>
    [Serializable]
    public class LocalBallReport
    {
        /// Metres; lines are the batter's (off side positive), as WebPitchMap's.
        public float aimX, aimLine;
        public float pitchX, pitchLine;
        public bool fullToss;
        public float stumpLine, stumpHeight;
        public bool wouldHit;
        public int rating;              // (int)eBallRating
        public string title = "", where = "", stumps = "", batter = "", tip = "";
    }

    public enum eBallRating { Loose, Fair, Good }

    /// <summary>Puts the report in words. Pure, so the words can be tested.</summary>
    public static class BallReports
    {
        private const float Half = BallLedgerMath.StumpHalfWidth;
        /// Off stump to here is the line good bowlers live on.
        private const float Channel = 0.38f;
        /// Further than this from where he aimed, and the timing is to blame.
        private const float Astray = 0.35f;

        public static LocalBallReport Make(BallRecord r, LocalDeliveryCommand aim, float pitchX, float pitchLine)
        {
            var p = new LocalBallReport
            {
                aimX = aim != null ? aim.pitchX : pitchX,
                aimLine = aim != null ? aim.lineZ : r.lineAtStumps,
                fullToss = float.IsNaN(pitchX),
                stumpLine = r.lineAtStumps,
                stumpHeight = Mathf.Clamp(r.heightAtStumps, 0f, 3f),
                wouldHit = r.wouldHitStumps,
            };
            p.pitchX = p.fullToss ? BallDelivery.BatsmanStumpsX : pitchX;
            p.pitchLine = p.fullToss || float.IsNaN(pitchLine) ? r.lineAtStumps : pitchLine;

            string length = p.fullToss ? "Full toss" : WebPitchMap.DescribeLength(p.pitchX);
            p.where = $"{length}, {WebPitchMap.DescribeLine(r.lineAtStumps).ToLowerInvariant()}";
            if (r.speedKph > 10f)
                p.where += $" · {r.speedKph:0} km/h";
            p.stumps = Stumps(r);
            p.batter = Batter(r);
            int score = Score(r, length);
            p.rating = (int)(r.Out && r.howOut != eHowOut.RunOut || score >= 65 ? eBallRating.Good : score >= 40 ? eBallRating.Fair : eBallRating.Loose);
            p.title = r.Out ? "WICKET" : r.wide ? "WIDE" : r.noBall ? "NO-BALL"
                    : p.rating == (int)eBallRating.Good ? "GOOD BALL" : p.rating == (int)eBallRating.Fair ? "FAIR BALL" : "LOOSE BALL";
            p.tip = Tip(r, aim, p, length);
            return p;
        }

        /// Where it was going, had nobody been there.
        public static string Stumps(BallRecord r)
        {
            if (r.wouldHitStumps)
                return r.howOut == eHowOut.Bowled ? "Hit the stumps" : "Would have hit the stumps";
            float over = r.heightAtStumps - BallLedgerMath.StumpHeight, wide = Mathf.Abs(r.lineAtStumps) - Half;
            string side = r.lineAtStumps > 0f ? "off" : "leg";
            if (wide <= 0f)
                return $"Going over the stumps by {Cm(over)}";
            return over > 0f ? $"Missing {side} stump by {Cm(wide)}, and over the top" : $"Missing {side} stump by {Cm(wide)}";
        }

        private static string Batter(BallRecord r)
        {
            if (r.wide)
                return "Too wide to reach";
            if (!r.Touched)
                return r.action == eBallAction.Left ? "Left alone"
                     : r.closestApproach < 1f ? $"Beat the bat by {Cm(r.closestApproach)}" : "Played and missed";
            if (r.realContact == eRealContact.Edge)
                return "Found the edge";
            string hit = r.realQuality >= 0.75f ? "Middled" : r.realQuality >= 0.4f ? "Hit well enough" : "Mistimed";
            return r.carry > 25f && r.launchDeg > 12f ? $"{hit}, in the air for {r.carry:0} m" : hit;
        }

        /// Half the ball itself, half what came of it.
        private static int Score(BallRecord r, string length)
        {
            if (r.wide || r.noBall)
                return 10;
            int s = 50;
            switch (length)
            {
                case "Good": s += 15; break;
                case "Yorker": s += 18; break;
                case "Full toss": s -= 25; break;
                case "Short": s -= 4; break;
            }
            float line = r.lineAtStumps;
            s += line < -Half - 0.08f ? -18 : line <= Channel ? 10 : line > 0.65f ? -12 : 0;
            if (!r.Touched)
                s += r.action == eBallAction.Missed ? 25 : 0;
            else if (r.realContact == eRealContact.Edge)
                s += 20;
            else if (r.realQuality >= 0.75f)
                s -= 8;
            s -= r.runs >= 6 ? 40 : r.runs >= 4 ? 30 : r.runs >= 2 ? 10 : 0;
            return s;
        }

        /// One thing to do about it. His own timing first: where he meant to bowl it is no use if it went elsewhere.
        private static string Tip(BallRecord r, LocalDeliveryCommand aim, LocalBallReport p, string length)
        {
            if (r.noBall)
                return "Overstepped: stop the marker nearer the green";
            if (aim != null)
            {
                float astray = new Vector2(aim.scatterPitch, aim.scatterLine * 2f).magnitude;
                if (astray > Astray)
                    return $"Landed {Cm(new Vector2(aim.scatterPitch, aim.scatterLine).magnitude)} off your mark: the timing was {(aim.timingGrade == (int)eTimingGrade.Red ? "well out" : "a little out")}";
            }
            if (r.wide)
                return r.lineAtStumps < 0f ? "Down leg is called wide early: aim at the stumps" : "Aim nearer off stump";
            if (r.Out)
                return "";
            if (length == "Full toss")
                return "It never bounced: pitch it shorter";
            if (r.Touched && r.runs >= 4)
                return r.lineAtStumps < -Half ? "Too straight: he hit it to leg. Try outside off"
                     : r.lineAtStumps > 0.65f ? "Room to swing: bowl closer to off stump"
                     : length == "Short" || length == "Bouncer" ? "Short and hit: try fuller"
                     : length == "Full" ? "In his swing: a little shorter, or a yorker" : "Good ball, better shot: change the pace";
            if (!r.Touched && r.action == eBallAction.Missed && !r.wouldHitStumps && r.lineAtStumps > Half && r.lineAtStumps <= Channel)
                return "Same again, a touch straighter, hits the stumps";
            return "";
        }

        private static string Cm(float metres) => $"{Mathf.Max(1f, Mathf.Round(Mathf.Abs(metres) * 100f)):0} cm";
    }
}
