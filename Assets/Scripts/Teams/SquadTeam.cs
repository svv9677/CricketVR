using System.Collections.Generic;
using UnityEngine;

public enum eTeamSet { IPL, International }
public enum ePlayerRole { Batter, Keeper, AllRounder, Pace, Spin }

/// <summary>One player of a real side: how he bats, what he is, and what he bowls (TeamBook).</summary>
public sealed class SidePlayer
{
    public string name;
    public bool leftHanded, captain;
    public ePlayerRole role;
    /// What he bowls; null for one who does not.
    public eBowlerKind? bowls;
    public bool leftArm;
    /// In the eleven; the rest are the bench.
    public bool plays;
    /// From abroad, for an IPL side (four at most play).
    public bool overseas;
    /// Something about him no source confirmed (Docs/TeamSources.md).
    public bool unsure;

    public bool Specialist => role == ePlayerRole.Pace || role == ePlayerRole.Spin;

    public static string RoleName(ePlayerRole r)
    {
        switch (r)
        {
            case ePlayerRole.Keeper: return "keeper";
            case ePlayerRole.AllRounder: return "all-rounder";
            case ePlayerRole.Pace:
            case ePlayerRole.Spin: return "bowler";
            default: return "batter";
        }
    }

    /// "left-hand · all-rounder · left-arm orthodox".
    public string Traits => (leftHanded ? "left-hand" : "right-hand") + " · " + RoleName(role) +
                            (bowls.HasValue ? " · " + BowlerArm.KindName(bowls.Value, leftArm).ToLowerInvariant() : "");
}

/// <summary>
/// A real side: its squad of sixteen in batting order, the eleven who play, and the colours of its kit.
/// </summary>
public sealed class SquadTeam
{
    /// What is saved and sent ("csk"): never changed once used.
    public string id, name, code, kitName;
    public eTeamSet set;
    public Color shirt, trousers;
    /// The second colour: the helmet, the stripe on the menu's card, and the shirt of the change kit.
    public Color trim;
    public SidePlayer[] squad;

    /// How many bowl at least and at most. The most is what the laptop has buttons for.
    public const int LeastBowlers = 6, MostBowlers = 8;

    public List<SidePlayer> Eleven()
    {
        var eleven = new List<SidePlayer>();
        foreach (SidePlayer p in squad)
            if (p.plays) eleven.Add(p);
        return eleven;
    }

    /// Who bowls: the bowlers, then the all-rounders, then as many part-timers as make up the least.
    public List<SidePlayer> Attack()
    {
        List<SidePlayer> eleven = Eleven(), attack = new List<SidePlayer>();
        foreach (SidePlayer p in eleven)
            if (p.Specialist) attack.Add(p);
        foreach (SidePlayer p in eleven)
            if (p.role == ePlayerRole.AllRounder && p.bowls.HasValue && attack.Count < MostBowlers) attack.Add(p);
        foreach (SidePlayer p in eleven)
            if (!attack.Contains(p) && p.bowls.HasValue && attack.Count < LeastBowlers) attack.Add(p);
        return attack;
    }

    /// One who bowls only when he must (BowlingAttack.PickNextBowler).
    public static bool PartTime(SidePlayer p) => !p.Specialist && p.role != ePlayerRole.AllRounder;
}
