using System.Text;
using UnityEngine;

/// <summary>
/// What the career player still needs for the next level, in plain words, for the hub's rating
/// panel: the same four things Scouting.Interested asks, each as it stands against what is wanted.
/// Pure; reads the thresholds, never sets them.
/// </summary>
public static class CareerNextLevel
{
    private const string Muted = "#98A2B3", Good = "#22C55E", Short = "#FFD34D";

    public static string Text(CareerProfile p)
    {
        if (p == null)
            return "";
        float overall = p.ratings != null ? p.ratings.Overall : RatingSet.Unknown;
        if (Ladder.Top(p.rung))
            return "<b>You are at the top level.</b>\n" +
                   $"<color={Muted}>You keep your place while your overall is {Whole(Ladder.RelegationRating(p.rung))} " +
                   $"or more, or your season's form is {Whole(Selection.PoorSeasonForm)} or more.</color>";
        if (CareerProgress.PendingOffer(p) != null)
            return $"<color={Good}><b>You have an offer.</b></color>\nAnswer it to move up or stay.";

        var sb = new StringBuilder();
        sb.Append("<b>To get a ").Append(Ladder.Name(Ladder.Above(p.rung))).Append(" offer</b>");
        Line(sb, "Overall", overall, Ladder.PromotionRating(p.rung));
        Line(sb, "Form", CareerProgress.Form(p), Scouting.MinForm);
        int reports = p.scoutReports?.Count ?? 0;
        Line(sb, "Scout reports", reports, Scouting.MinReports);
        Line(sb, "Scouts' opinion", reports > 0 ? Scouting.AverageReport(p.scoutReports) * 100f : RatingSet.Unknown,
             Scouting.MinImpression * 100f);
        sb.Append("\n<color=").Append(Muted).Append(">Checked when the season ends.</color>");
        return sb.ToString();
    }

    /// "Form: 38  need 45" or "Form: 51  done". Rounded as the big number is, but a number just
    /// short never reads as the number needed.
    private static void Line(StringBuilder sb, string what, float now, float need)
    {
        bool known = RatingSet.Known(now);
        bool met = known && now >= need;
        int shown = Mathf.RoundToInt(now);
        if (!met && shown >= need)
            shown = Mathf.FloorToInt(now);
        sb.Append('\n').Append(what).Append(": <b>").Append(known ? shown.ToString() : "none yet").Append("</b>  ");
        sb.Append("<color=").Append(met ? Good : Short).Append('>').Append(met ? "done" : "need " + Whole(need)).Append("</color>");
    }

    private static string Whole(float v) => Mathf.CeilToInt(v).ToString();
}
