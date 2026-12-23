using System;
using UnityEngine;

/// <summary>
/// Dropped catches and misfields, at about the rate a real side makes them (2026-12-23): most of a hard
/// flat one still sticks, a sitter hardly ever goes down, and a weaker side makes more of them. A dive has
/// its own chance of holding (AnimatedFielder.DiveTakeSticks), and is not counted here.
/// </summary>
public static class FieldingErrors
{
    /// Somebody has put one down on his feet, by name.
    public static event Action<string> Dropped;

    /// One a ball is enough: the man who picks up the pieces gets it right.
    private static bool made;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear()
    {
        made = false;
        Dropped = null;
    }

    public static void NewBall() => made = false;

    /// By the side's level, Easy .. Pro.
    public static float Level(int level) => Mathf.Lerp(1.4f, 0.8f, Mathf.Clamp(level, 0, 3) / 3f);

    /// A catch arriving at this speed (m/s): 3 in 100 of the gentle ones, 28 of a flat drive.
    public static float DropChance(float speed, int level) =>
        (0.03f + 0.25f * Mathf.InverseLerp(14f, 34f, speed)) * Level(level);

    /// A ball along the ground: rare, more for a hard one and with a run to save.
    public static float MisfieldChance(float speed, bool batterRunning, int level) =>
        (0.006f + 0.045f * Mathf.InverseLerp(6f, 28f, speed) + (batterRunning ? 0.015f : 0f)) * Level(level);

    /// The keeper in his gloves drops about half as many.
    public const float Gloves = 0.5f;

    /// The ball is in this man's hands: does it stay there? A watched partner's ball is settled already
    /// (PartnerScore), so nobody spoils that.
    public static bool Happens(string who, bool isCatch, float speed, bool gloves = false)
    {
        if (made || Striker.IsPartner)
            return false;
        int level = (int)MatchSetup.Bowling;
        bool running = RunPlay.Instance != null && RunPlay.Instance.Rules.Running;
        float chance = isCatch ? DropChance(speed, level) : MisfieldChance(speed, running, level);
        if (UnityEngine.Random.value >= chance * (gloves ? Gloves : 1f))
            return false;
        made = true;
        Debug.Log($"[Fielding] {who} {(isCatch ? "drops it" : "misfields")} at {speed:F0} m/s");
        if (isCatch)
            Dropped?.Invoke(who);
        return true;
    }
}
