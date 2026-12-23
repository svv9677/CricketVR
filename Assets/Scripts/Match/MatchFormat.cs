using UnityEngine;

/// Saved by number (the choice, and each Quick Play slot): new ones go on the end.
public enum eMatchFormat { Five, Ten, Twenty, Fifty, Test, One, Two, LastOver }

/// <summary>
/// The quick-play match length (2026-11-06: "for overs, i should only be able to select these
/// options: five overs, 10 overs, 20 overs, 50 overs, or test match"). The four limited-overs
/// lengths are GameSettings.Overs as before (HUD reads it); a Test is two innings a side with no
/// over limit (MatchFlowTest), played as innings of TestInningsOvers - a number nothing reaches, so
/// every "overs left" sum in the game keeps working - and FormatRules knows a Test by it.
///
/// The short ones (2026-12-23, family play): one over, two overs, and the last over of a chase - a
/// target off six balls (LastOver), always a chase whatever Match Setup says.
///
/// The choice is saved on its own; GameSettings.Overs is set to match whenever it changes (Sync),
/// only from the menus, so a career match's overs (CareerSettingsGuard) are never touched here.
/// </summary>
public static class MatchFormat
{
    public const string PrefKey = "match_format";
    /// A Test innings, in overs: five days of 90, which no innings reaches.
    public const int TestInningsOvers = 450;
    /// A Test's overs in all (five days): past them, a draw.
    public const int TestMatchOvers = 450, OversPerDay = 90;

    public static readonly eMatchFormat[] Order = { eMatchFormat.Five, eMatchFormat.Ten, eMatchFormat.Twenty, eMatchFormat.Fifty, eMatchFormat.Test };
    /// The short ones, in one tile of the Quick Play screen.
    public static readonly eMatchFormat[] Short = { eMatchFormat.LastOver, eMatchFormat.One, eMatchFormat.Two };

    public static eMatchFormat Current
    {
        get => PlayerPrefs.HasKey(PrefKey) ? (eMatchFormat)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey), 0, (int)eMatchFormat.LastOver)
                                           : Nearest(GameSettings.Overs);
        set
        {
            PlayerPrefs.SetInt(PrefKey, (int)value);
            PlayerPrefs.Save();
            Sync();
        }
    }

    public static bool IsTest => Current == eMatchFormat.Test;

    public static bool IsLastOver => Current == eMatchFormat.LastOver;

    /// The match about to be played is a chase: Match Setup's choice, or the last over.
    public static bool Chasing => IsLastOver || MatchSetup.Type == eMatchType.Chase;

    /// GameSettings.Overs to the format's (a Test leaves it: its innings are set by MatchFlowTest).
    public static void Sync()
    {
        eMatchFormat f = Current;
        if (f != eMatchFormat.Test && GameSettings.Overs != OversOf(f))
            GameSettings.Overs = OversOf(f);
    }

    public static void Next() => Current = Order[Mathf.Min(Order.Length - 1, System.Array.IndexOf(Order, Current) + 1)];
    public static void Previous() => Current = Order[Mathf.Max(0, System.Array.IndexOf(Order, Current) - 1)];

    public static int OversOf(eMatchFormat f) => f switch
    {
        eMatchFormat.One => 1,
        eMatchFormat.LastOver => 1,
        eMatchFormat.Two => 2,
        eMatchFormat.Five => 5,
        eMatchFormat.Ten => 10,
        eMatchFormat.Twenty => 20,
        eMatchFormat.Fifty => 50,
        _ => TestInningsOvers,
    };

    /// The listed length nearest a number of overs (a save from before the formats).
    public static eMatchFormat Nearest(int overs) =>
        overs <= 7 ? eMatchFormat.Five : overs <= 14 ? eMatchFormat.Ten : overs <= 35 ? eMatchFormat.Twenty : eMatchFormat.Fifty;

    /// "5 overs", "20 overs", "Test match".
    public static string Label(eMatchFormat f) => f switch
    {
        eMatchFormat.Test => "Test match",
        eMatchFormat.LastOver => "Last over",
        eMatchFormat.One => "1 over",
        _ => $"{OversOf(f)} overs",
    };

    public static string Label() => Label(Current);

    /// "20-over match", "Test match" (New Game's steps).
    public static string MatchName(eMatchFormat f) => f switch
    {
        eMatchFormat.Test => "Test match",
        eMatchFormat.LastOver => "last-over chase",
        _ => $"{OversOf(f)}-over match",
    };
}

/// <summary>
/// The last over of a chase: what is needed off the six balls. More against better bowling, and
/// different every time, within a range a couple of good hits can reach.
/// </summary>
public static class LastOver
{
    public static void Range(eBowlingLevel level, out int least, out int most)
    {
        int step = Mathf.Clamp((int)level, 0, 3);
        least = 7 + 2 * step;    // Easy 7-11, Medium 9-13, Hard 11-15, Pro 13-17
        most = least + 4;
    }

    public static int Target(eBowlingLevel level, System.Random rng)
    {
        Range(level, out int least, out int most);
        return rng.Next(least, most + 1);
    }
}
