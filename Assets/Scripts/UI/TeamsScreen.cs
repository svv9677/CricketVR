using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// The first step of Quick Play's New Game: your team and the other, each in a row of its own to slide
/// through (TeamCarousel), from the IPL or the Test-playing nations, with the squad of the one last
/// touched below. The two are never the same. Next goes to the match (MatchSetupScreen). Built by
/// Tools > CricketVR > Build Menu Prefabs.
/// </summary>
public class TeamsScreen : MenuScreen
{
    [SerializeField] private TextMeshProUGUI stepTitle;
    [SerializeField] private SegmentedControl set;
    [SerializeField] private TeamCarousel yours, theirs;
    [SerializeField] private TextMeshProUGUI squadTitle;
    [Tooltip("The squad, half in each.")]
    [SerializeField] private TextMeshProUGUI[] squadColumns = new TextMeshProUGUI[2];

    private bool listening;

    public override void OnShow()
    {
        if (!listening)
        {
            listening = true;
            yours.Changed += t => Picked(t, true);
            theirs.Changed += t => Picked(t, false);
        }
        MatchSetup.NeedTeams();
        if (stepTitle != null) stepTitle.text = $"New {MatchFormat.MatchName(MatchFormat.Current)}";
        // Both rows are of one set: a mixed pair can only be from an older save.
        Fill(TeamBook.Find(MatchSetup.YourTeam).set);
    }

    /// 0 the IPL, 1 the nations.
    public void OnSet(int i)
    {
        List<SquadTeam> teams = TeamBook.Of((eTeamSet)i);
        MatchSetup.YourTeam = teams[0].id;
        MatchSetup.TheirTeam = (eTeamSet)i == eTeamSet.IPL ? TeamBook.DefaultTheirs : teams[1].id;
        Fill((eTeamSet)i);
    }

    private void Fill(eTeamSet of)
    {
        List<SquadTeam> teams = TeamBook.Of(of);
        if (TeamBook.Find(MatchSetup.TheirTeam).set != of)
            MatchSetup.TheirTeam = teams.Find(t => t.id != MatchSetup.YourTeam).id;
        set.SetValueWithoutNotify((int)of);
        yours.Show(teams, MatchSetup.YourTeam);
        theirs.Show(teams, MatchSetup.TheirTeam);
        ShowSquad(yours.Selected);
    }

    private void Picked(SquadTeam t, bool mine)
    {
        string before = mine ? MatchSetup.YourTeam : MatchSetup.TheirTeam;
        if (mine) MatchSetup.YourTeam = t.id;
        else MatchSetup.TheirTeam = t.id;
        // The other side already: the two change places.
        if (MatchSetup.YourTeam == MatchSetup.TheirTeam)
        {
            if (mine) MatchSetup.TheirTeam = before;
            else MatchSetup.YourTeam = before;
            (mine ? theirs : yours).Show(TeamBook.Of(t.set), before);
        }
        ShowSquad(t);
    }

    private void ShowSquad(SquadTeam t)
    {
        squadTitle.text = $"{t.name}  ·  {t.kitName}";
        int half = (t.squad.Length + 1) / 2;
        List<string> lines = SquadLines(t);
        for (int c = 0; c < squadColumns.Length; c++)
        {
            var text = new StringBuilder();
            for (int i = c * half; i < Mathf.Min(lines.Count, (c + 1) * half); i++)
                text.Append(i > c * half ? "\n" : "").Append(lines[i]);
            squadColumns[c].text = text.ToString();
        }
    }

    /// The eleven in batting order with their places, then the bench: "1  Phil Salt  right-hand · keeper".
    public static List<string> SquadLines(SquadTeam t)
    {
        var lines = new List<string>();
        int place = 0;
        foreach (SidePlayer p in t.squad)
            if (p.plays) lines.Add($"<b>{++place}  {p.name}</b>{(p.captain ? " (c)" : "")}  <size=74%><color=#98A2B3>{p.Traits}</color></size>");
        foreach (SidePlayer p in t.squad)
            if (!p.plays) lines.Add($"<color=#98A2B3>–  {p.name}  <size=74%>{p.Traits}</size></color>");
        return lines;
    }

    public void OnNext()
    {
        if (Root != null)
            Root.Push("setup");
    }
}
