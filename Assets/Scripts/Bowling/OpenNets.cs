using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Open practice in the nets: the home page's Nets (NetsSession.BeginFree), nothing measured, the
/// player choosing what he faces (2026-12-11: "change the bowler and practice with different actions
/// and different types of bowling and more customization, and just for open practice, not measured
/// practice"). On top of the Bowling page's bowler, arm, speed, swing, turn and line, three choices,
/// kept for the app session and read only in free nets (<see cref="Active"/>):
///
///   Action    the bowler's draw as in a match, his own action, or any clip in the Mocap folder by
///             name, whoever is bowling it (MocapDelivery.TryChoose). Spinners too since
///             2026-12-18, when their own full actions came in.
///   Delivery  the bowler's own mix, or one ball from his repertoire every time (BowlingAttack.Next).
///   Wicket    over, round, or either at random each ball (AnimatedBowler.ChooseArm).
/// </summary>
public static class OpenNets
{
    /// Free nets: the Nets scene with no career session in it.
    public static bool Active =>
        NetsSession.Mode == eNetsMode.Free && SceneManager.GetActiveScene().name == NetsSession.NetsScene;

    /// The bowler's own action, not a clip.
    public const string OwnAction = "own";

    /// "" (his draw, as in a match), OwnAction, or a clip's state name.
    public static string Action = "";
    /// Null: the bowler's own mix.
    public static eDelivery? Delivery;

    public enum eWicket { Over, Round, Either }
    public static eWicket Wicket = eWicket.Over;

    public static void Reset()
    {
        Action = "";
        Delivery = null;
        Wicket = eWicket.Over;
    }

    /// The action choices in order: his draw, his own, then every clip (MocapDelivery.Captured).
    public static List<string> Actions()
    {
        var list = new List<string> { "", OwnAction };
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
            if (!list.Contains(d.state))
                list.Add(d.state);
        return list;
    }

    public static string ActionLabel(string a) =>
        string.IsNullOrEmpty(a) ? "As in a match" : a == OwnAction ? "His own" : ClipLabel(a);

    /// A clip's name as a player reads it: MocapMalinga -> Malinga, HandAnderson -> Anderson (hand-made),
    /// so it stays apart from the captured MocapAnderson in the picker.
    public static string ClipLabel(string state)
    {
        if (state.StartsWith("Mocap") && state.Length > "Mocap".Length)
            return state.Substring("Mocap".Length);
        if (state.StartsWith("Hand") && state.Length > "Hand".Length)
            return state.Substring("Hand".Length) + " (hand-made)";
        return state;
    }

    /// The deliveries a kind of bowler bowls: his stock ball (none for the mystery spinner) and his
    /// variations, as BowlerRepertoire has them.
    public static List<eDelivery> Repertoire(eBowlerKind k)
    {
        var list = new List<eDelivery>();
        if (k != eBowlerKind.Mystery)
            list.Add(BowlerRepertoire.StockBall(k));
        foreach (BowlerRepertoire.Weighted w in BowlerRepertoire.VariationWeights(k))
            if (!list.Contains(w.delivery))
                list.Add(w.delivery);
        return list;
    }

    /// The chosen delivery for this bowler: null when none is chosen or it is not his to bowl
    /// (a spinner's ball chosen while a quick is on), so he bowls his own mix.
    public static eDelivery? DeliveryFor(eBowlerKind k) =>
        Delivery.HasValue && Repertoire(k).Contains(Delivery.Value) ? Delivery : null;

    /// Round the wicket for the next ball.
    public static bool RoundNext(System.Func<float> rand01) =>
        Wicket == eWicket.Round || (Wicket == eWicket.Either && rand01() < 0.5f);

    /// One step through a list of choices, wrapping at either end.
    public static int Step(int index, int step, int count) =>
        count <= 0 ? 0 : ((index + step) % count + count) % count;

    public static string WicketLabel(eWicket w) =>
        w == eWicket.Over ? "Over the wicket" : w == eWicket.Round ? "Round the wicket" : "Either, ball to ball";

    /// For the Bowling page: the delivery choices for the bowler on (null first: his own mix).
    public static List<eDelivery?> DeliveryChoices(eBowlerKind k)
    {
        var list = new List<eDelivery?> { null };
        foreach (eDelivery d in Repertoire(k))
            list.Add(d);
        return list;
    }

    public static string DeliveryLabel(eDelivery? d, eBowlerKind k) =>
        d.HasValue ? BowlerRepertoire.Name(d.Value, k) : "His own mix";

    /// Debug name of what is set, for logs.
    public static string Describe() =>
        $"action '{ActionLabel(Action)}', delivery {(Delivery.HasValue ? Delivery.Value.ToString() : "own mix")}, {Wicket}";

    internal static void Log() => Debug.Log("[OpenNets] " + Describe());
}
