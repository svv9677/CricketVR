using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The two sets of real sides: the ten IPL teams (TeamBookIPL) and the twelve Test-playing nations
/// (TeamBookNations), read from a few lines of text each. The squads are as published in December 2026;
/// where each came from, and what could not be confirmed, is in Docs/TeamSources.md. Names and colours
/// only: no badges.
///
/// A line for a player, in batting order:
///     +^Dewald Brevis | R B LB
///   +  in the eleven          ^  from abroad (IPL)          ?  not confirmed by a source
///   hand: R L     role: B batter, W keeper, A all-rounder, P pace, S spin     c after the role: captain
///   bowling: RF RFM RMF RM LF LFM LMF LM   OB off-break   LB leg-break   SLA left-arm orthodox
///            LW left-arm wrist spin   MO MR mystery (off-break or leg-break action)   - none
/// </summary>
public static partial class TeamBook
{
    public const int SquadSize = 16;
    public const string DefaultYours = "csk", DefaultTheirs = "mi";

    private static SquadTeam[] all;

    /// The IPL first, then the nations.
    public static IReadOnlyList<SquadTeam> All => all ?? (all = Read());

    public static List<SquadTeam> Of(eTeamSet set)
    {
        var teams = new List<SquadTeam>();
        foreach (SquadTeam t in All)
            if (t.set == set) teams.Add(t);
        return teams;
    }

    /// Null for an unknown one, or none.
    public static SquadTeam Find(string id)
    {
        int i = IndexOf(id);
        return i < 0 ? null : All[i];
    }

    public static int IndexOf(string id)
    {
        for (int i = 0; i < All.Count && !string.IsNullOrEmpty(id); i++)
            if (All[i].id == id) return i;
        return -1;
    }

    private static SquadTeam[] Read()
    {
        var teams = new List<SquadTeam>();
        ReadSet(IPL, eTeamSet.IPL, teams);
        ReadSet(Nations, eTeamSet.International, teams);
        return teams.ToArray();
    }

    /// A side: "# id | name | code | kit | shirt | trousers | trim", then its players.
    private static void ReadSet(string text, eTeamSet set, List<SquadTeam> into)
    {
        SquadTeam team = null;
        var players = new List<SidePlayer>();
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0) continue;
            if (line[0] != '#')
            {
                players.Add(ReadPlayer(line));
                continue;
            }
            if (team != null) team.squad = players.ToArray();
            players.Clear();
            string[] f = line.Substring(1).Split('|');
            for (int i = 0; i < f.Length; i++) f[i] = f[i].Trim();
            team = new SquadTeam
            {
                set = set, id = f[0], name = f[1], code = f[2], kitName = f[3],
                shirt = Hex(f[4]), trousers = Hex(f[5]), trim = Hex(f[6]),
            };
            into.Add(team);
        }
        if (team != null) team.squad = players.ToArray();
    }

    private static SidePlayer ReadPlayer(string line)
    {
        string[] halves = line.Split('|');
        string name = halves[0].Trim();
        string marks = name.Substring(0, name.Length - name.TrimStart('+', '^', '?').Length);
        string[] is_ = halves[1].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        var p = new SidePlayer
        {
            name = name.Substring(marks.Length),
            plays = marks.IndexOf('+') >= 0, overseas = marks.IndexOf('^') >= 0, unsure = marks.IndexOf('?') >= 0,
            leftHanded = is_[0] == "L", captain = is_[1].EndsWith("c"), role = Role(is_[1][0]),
        };
        Bowling(is_[2], p);
        return p;
    }

    private static ePlayerRole Role(char c)
    {
        switch (c)
        {
            case 'B': return ePlayerRole.Batter;
            case 'W': return ePlayerRole.Keeper;
            case 'A': return ePlayerRole.AllRounder;
            case 'P': return ePlayerRole.Pace;
            case 'S': return ePlayerRole.Spin;
            default: throw new FormatException("role " + c);
        }
    }

    private static void Bowling(string style, SidePlayer p)
    {
        switch (style)
        {
            case "-": return;
            case "OB": p.bowls = eBowlerKind.OffSpin; return;
            case "LB": p.bowls = eBowlerKind.LegSpin; return;
            case "SLA": p.bowls = eBowlerKind.OffSpin; p.leftArm = true; return;
            case "LW": p.bowls = eBowlerKind.LegSpin; p.leftArm = true; return;
            case "MO":
            case "MR": p.bowls = eBowlerKind.Mystery; return;
            // Fast and fast-medium are the game's Fast; medium-fast and medium its Medium.
            case "RF":
            case "RFM": p.bowls = eBowlerKind.Fast; return;
            case "RMF":
            case "RM": p.bowls = eBowlerKind.Medium; return;
            case "LF":
            case "LFM": p.bowls = eBowlerKind.Fast; p.leftArm = true; return;
            case "LMF":
            case "LM": p.bowls = eBowlerKind.Medium; p.leftArm = true; return;
            default: throw new FormatException("bowling " + style);
        }
    }

    private static Color Hex(string rgb)
    {
        int v = Convert.ToInt32(rgb, 16);
        return new Color32((byte)(v >> 16), (byte)(v >> 8), (byte)v, 0xFF);
    }
}
