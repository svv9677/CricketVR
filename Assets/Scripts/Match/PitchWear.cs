using UnityEngine;

/// The weather for a match (MatchSetup.Weather). Saved by number: new ones go on the end.
public enum eWeather { Sunny, Overcast, Drizzle }

/// <summary>
/// The weather and the wear of the pitch, as pure rules (2026-12-25, roadmap I7: "Weather, and a pitch
/// that wears through a match"). StadiumConditions puts the result on the ground before every ball.
///
/// Weather. Overcast: the ball swings and seams more. Drizzle: it swings, skids on low, and the spinners
/// cannot grip a wet ball. Both take the sun off the pitch, so it wears slower.
///
/// Wear, 0 (new) to 1 (the last day of a Test), from the balls bowled on the strip in this match, both
/// sides' innings. It goes quickly at first and then slower: a chase in a twenty-over match starts at
/// about 0.17, in a fifty-over one at 0.28, a Test's third day at 0.6. A dusty strip wears half as fast
/// again, a green one slower. What it does:
///   * keeps lower and slows up;
///   * turns more, seams less (the grass goes: a green pitch flattens out first, then turns);
///   * stops being true: each ball comes off a little higher or lower than the last (Uneven).
/// </summary>
public static class PitchWear
{
    /// The whole of a Test's overs, in balls.
    public const int FullWear = MatchFormat.TestMatchOvers * 6;

    public struct Weather { public float swing, seam, turn, restitution, grip, wear; }

    public static Weather For(eWeather w)
    {
        switch (w)
        {
            case eWeather.Overcast: return new Weather { swing = 1.4f, seam = 1.25f, turn = 0.95f, restitution = 0f, grip = 0f, wear = 0.8f };
            case eWeather.Drizzle: return new Weather { swing = 1.25f, seam = 1.35f, turn = 0.65f, restitution = -0.02f, grip = 0.03f, wear = 0.6f };
            default: return new Weather { swing = 1f, seam = 1f, turn = 1f, wear = 1f };
        }
    }

    public static float Wear(int balls, ePitch pitch, eWeather weather)
    {
        float rate = (pitch == ePitch.Dusty ? 1.5f : pitch == ePitch.Green ? 0.8f : 1f) * For(weather).wear;
        return Mathf.Clamp01(Mathf.Pow(Mathf.Max(0, balls) * rate / FullWear, 0.57f));
    }

    /// The strip `fresh`, as worn as `wear`, under `weather`.
    public static StadiumConditions.Pitch Worn(StadiumConditions.Pitch fresh, float wear, eWeather weather)
    {
        Weather w = For(weather);
        StadiumConditions.Pitch p = fresh;
        p.restitution = Mathf.Max(LeastRestitution, fresh.restitution - 0.07f * wear + w.restitution);
        p.grip = Mathf.Min(0.93f, fresh.grip - 0.05f * wear + w.grip);
        p.turnScale = fresh.turnScale * (1f + 0.7f * wear) * w.turn;
        // The seam a new pitch has beyond a flat one's is its grass, and that goes first.
        float grass = Mathf.Max(0f, fresh.seamScale - 1f) * (1f - Mathf.Clamp01(wear * 1.6f));
        p.seamScale = (Mathf.Min(1f, fresh.seamScale) * (1f - 0.3f * wear) + grass) * w.seam;
        p.tint = Color.Lerp(fresh.tint, fresh.tint * new Color(0.90f, 0.80f, 0.66f), wear);
        p.tint.a = fresh.tint.a;
        return p;
    }

    /// No strip keeps lower than this.
    public const float LeastRestitution = 0.48f;

    /// How far this ball's bounce is off the strip's own, for a draw of -1 to 1: none on a new pitch,
    /// up to +/-0.06 on a fully worn one. Most balls are near true; the draw is squared.
    public static float Uneven(float wear, float draw) => 0.06f * wear * draw * Mathf.Abs(draw);

    public static string Name(eWeather w) => w == eWeather.Sunny ? "Sunny" : w == eWeather.Overcast ? "Overcast" : "Drizzle";

    public static string Hint(eWeather w) =>
        w == eWeather.Overcast ? "Low cloud: the ball swings and seams more."
      : w == eWeather.Drizzle ? "Light rain: it swings and skids on, and spinners lose their grip."
      : "Dry and bright: the pitch wears fastest.";

    /// The strip in a few words, for the next-over card.
    public static string Describe(float wear) =>
        wear < 0.12f ? "fresh" : wear < 0.3f ? "starting to wear" : wear < 0.55f ? "worn" : wear < 0.8f ? "breaking up" : "crumbling";
}
