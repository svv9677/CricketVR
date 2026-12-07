using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The field into and out of a MatchSnapshot (SavedField), so a continued match has exactly the
/// field that was left. Restore runs after HUD.Restore (it takes the score from it).
/// </summary>
public partial class FieldCaptain
{
    /// Put back from a save and no ball bowled since: the between-balls setting leaves it alone.
    private bool holdField;

    public static void Capture(MatchSnapshot m)
    {
        FieldCaptain captain = FindFirstObjectByType<FieldCaptain>();
        if (m != null && captain != null)
            m.field = captain.CaptureField(Fielders());
    }

    public static void Restore(MatchSnapshot m)
    {
        FieldCaptain captain = FindFirstObjectByType<FieldCaptain>();
        if (m?.field != null && captain != null)
            captain.RestoreField(m.field, Fielders(), HUD.Instance);
    }

    private SavedField CaptureField(List<AnimatedFielder> fielders)
    {
        var s = new SavedField
        {
            saved = fielders.Count > 0,
            plan = plan != null ? plan.name : "",
            label = Label ?? "",
            aggression = (int)aggression,
            setFor = (int)setFor,
            setForHand = (int)setForHand,
            boundariesInARow = boundariesInARow,
            places = new List<Vector3>(currentPlaces),
            names = new List<string>(currentNames),
            book = book.Save(),
        };
        foreach (AnimatedFielder f in fielders)
            s.fielders.Add(f.StartPosition);
        return s;
    }

    private void RestoreField(SavedField s, List<AnimatedFielder> fielders, HUD hud)
    {
        if (!s.saved)
            return;
        book.Load(s.book);
        eSwingType bowler = (eSwingType)s.setFor;
        plan = null;
        foreach (BowlingPlan p in BowlingPlans.For(bowler))
            if (p.name == s.plan)
                plan = p;
        aggression = (FieldSets.Plan)s.aggression;
        setFor = bowler;
        setForHand = (eBattingStyle)s.setForHand;
        boundariesInARow = s.boundariesInARow;
        BowlingPlans.Active = BowlingLevels.Current.plans ? plan : null;
        Label = string.IsNullOrEmpty(s.label) ? null : s.label;
        currentPlaces = new List<Vector3>(s.places);
        currentNames = new List<string>(s.names);
        Assign(fielders, s.fielders, true);
        // The score is the saved one, not a ball just bowled.
        if (hud != null)
        {
            haveScore = true;
            simulatedSince = partnerBall = false;
            Remember(hud);
        }
        holdField = true;
        if (hud != null)
            hud.UpdateUI();
    }
}
