using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What the commentator says (2026-12-25, roadmap I5), as pure rules: a ball's facts in, the kind of
/// line out, and which of that kind, never the one just used. Commentator watches the match and speaks.
///
/// The words are in Resources/Commentary/lines.json, read here and by Tools/voices/build_commentary.py,
/// so a clip and its caption cannot drift apart: line 2 of "four" is the clip "four_2". A line with no
/// clip is shown as a caption and not heard.
///
/// One line a ball, the biggest thing that happened. Boundaries, wickets, milestones and the winning
/// runs always get one; an ordinary dot or a couple of runs only now and then.
/// </summary>
public static class Commentary
{
    public const string LinesResource = "Commentary/lines", ClipFolder = "Sounds/Commentary/";
    /// A six that carries this far (m) is "enormous".
    public const float BigSix = 95f;
    /// How often an ordinary ball gets a line.
    public const float DotChance = 0.12f, RunsChance = 0.3f, WideChance = 0.4f, OverChance = 0.6f;

    /// One ball, as scored.
    public struct Facts
    {
        public UmpireSignal signal;
        /// 4 or 6 over the rope off the bat (BallOutcome.Boundary), a no-ball too.
        public int boundary;
        /// Off the bat, when it is not a boundary.
        public int runs;
        public eHowOut howOut;
        public bool edged, duck, fifty, hundred, won;
        public float carry;
        /// The end of an over: a maiden; a chase that is close; a strip that has worn since the last look.
        public bool overDone, maiden, tight, worn;
    }

    /// The kind of line for this ball, or null for silence. `roll` is 0 to 1.
    public static string For(in Facts f, float roll)
    {
        if (f.won) return "won";
        if (f.signal == UmpireSignal.Out) return f.duck && roll < 0.35f ? "duck" : Wicket(f.howOut);
        if (f.hundred) return "hundred";
        if (f.fifty) return "fifty";
        if (f.boundary > 0 && f.signal == UmpireSignal.NoBall) return "noball_boundary";
        if (f.boundary == 6) return f.carry >= BigSix ? "six_big" : "six";
        if (f.boundary == 4) return f.edged ? "four_edge" : "four";
        if (f.signal == UmpireSignal.NoBall) return "noball";
        if (f.overDone)
        {
            if (f.maiden) return "maiden";
            if (f.tight) return "tight";
            if (f.worn) return "pitch_worn";
            if (roll > OverChance) return null;
        }
        if (f.signal == UmpireSignal.Wide) return roll < WideChance ? "wide" : null;
        if (f.signal != UmpireSignal.None) return null;
        if (f.runs == 0) return roll < DotChance ? "dot" : null;
        return f.runs >= 2 && roll < RunsChance ? "runs" : null;
    }

    public static string Wicket(eHowOut how) => how switch
    {
        eHowOut.Bowled => "bowled",
        eHowOut.CaughtBehind => "caughtbehind",
        eHowOut.CaughtAndBowled => "caughtbowled",
        eHowOut.Lbw => "lbw",
        eHowOut.Stumped => "stumped",
        eHowOut.RunOut => "runout",
        eHowOut.HitWicket => "hitwicket",
        _ => "caught",
    };

    /// Before the first ball.
    public static string Opening(eWeather weather, bool chasing) =>
        weather == eWeather.Overcast ? "start_overcast" : weather == eWeather.Drizzle ? "start_drizzle" : chasing ? "start_chase" : "start";

    /// Two overs or fewer left in a chase, and still in it: no more than two a ball, and not a stroll.
    public static bool Tight(int target, int runs, int ballsLeft)
    {
        int need = target - runs;
        return target > 0 && need > 0 && ballsLeft > 0 && ballsLeft <= 12 && need <= ballsLeft * 2 && need * 2 >= ballsLeft;
    }

    // ---- The lines -------------------------------------------------------------------------------

    [Serializable] private class Book { public Group[] groups; }
    [Serializable] private class Group { public string name; public string[] lines; }

    private static Dictionary<string, string[]> book;
    private static readonly Dictionary<string, int> last = new Dictionary<string, int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { book = null; last.Clear(); }

    public static IReadOnlyDictionary<string, string[]> Lines
    {
        get
        {
            if (book != null) return book;
            book = new Dictionary<string, string[]>();
            var file = Resources.Load<TextAsset>(LinesResource);
            if (file == null)
            {
                Debug.LogError($"[Commentary] No {LinesResource}.json in Resources: the commentator has nothing to say.");
                return book;
            }
            foreach (Group g in JsonUtility.FromJson<Book>(file.text).groups)
                book[g.name] = g.lines;
            return book;
        }
    }

    /// One of a kind's lines by its clip's name ("four_2"), not the one said last time; null if there are none.
    public static string Pick(string kind, float roll)
    {
        if (kind == null || !Lines.TryGetValue(kind, out string[] lines) || lines.Length == 0)
            return null;
        int i = Mathf.Min(lines.Length - 1, (int)(Mathf.Clamp01(roll) * lines.Length));
        if (lines.Length > 1 && last.TryGetValue(kind, out int before) && before == i)
            i = (i + 1) % lines.Length;
        last[kind] = i;
        return $"{kind}_{i + 1}";
    }

    /// The words of a line by its clip's name; null for one this build does not have (a newer headset's).
    public static string Text(string line)
    {
        int u = string.IsNullOrEmpty(line) ? -1 : line.LastIndexOf('_');
        if (u <= 0 || !int.TryParse(line.Substring(u + 1), out int n) || !Lines.TryGetValue(line.Substring(0, u), out string[] lines))
            return null;
        return n >= 1 && n <= lines.Length ? lines[n - 1] : null;
    }

    public static AudioClip Clip(string line) => string.IsNullOrEmpty(line) ? null : Resources.Load<AudioClip>(ClipFolder + line);

    /// How long a caption stays: the clip and a moment, or time to read it.
    public static float Seconds(string text, AudioClip clip) =>
        clip != null ? clip.length + 0.6f : Mathf.Clamp(1.2f + (text != null ? text.Length : 0) * 0.055f, 2.2f, 5f);
}
