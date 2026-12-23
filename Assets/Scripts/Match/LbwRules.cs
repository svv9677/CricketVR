using UnityEngine;

/// <summary>
/// Leg before wicket (Law 36), without a scene. Lines are metres from middle stump in the batter's
/// frame, off side positive (BallLedgerMath.LineInBatterFrame).
/// </summary>
public static class LbwRules
{
    public enum Verdict { Out, PitchedOutsideLeg, OutsideOffPlayingAShot, OutsideLeg, MissingStumps, GoingOver }

    /// pitchLine is NaN for a ball that did not pitch. lineAtStumps and heightAtStumps are where the
    /// ball's centre would have passed them.
    ///
    /// The batter gets the benefit of the doubt, as from an umpire: at least half the ball must be
    /// hitting. A clip of the stumps is not out, though the same ball bowls him if it misses his legs.
    public static Verdict Judge(float pitchLine, float impactLine, float lineAtStumps, float heightAtStumps, bool playedAShot)
    {
        const float half = BallLedgerMath.StumpHalfWidth;
        if (!float.IsNaN(pitchLine) && pitchLine < -half)
            return Verdict.PitchedOutsideLeg;
        if (impactLine < -half)
            return Verdict.OutsideLeg;
        if (impactLine > half && playedAShot)
            return Verdict.OutsideOffPlayingAShot;
        if (Mathf.Abs(lineAtStumps) > half)
            return Verdict.MissingStumps;
        return heightAtStumps > BallLedgerMath.StumpHeight ? Verdict.GoingOver : Verdict.Out;
    }
}

/// <summary>
/// Whether the fielders go up for one, and what the umpire says to it. They cannot see where it was
/// going, so they appeal for the near misses as well; a ball well wide of it, nobody shouts for.
/// </summary>
public static class AppealRules
{
    /// They shout when it was this near to being out (m).
    public const float NearLine = 0.14f, NearHeight = 0.18f;
    /// A run out this close is asked about; anything clearer, everyone can see (m).
    public const float CloseRunOut = 3f;
    /// Out or in by less than this, the umpire asks the third umpire (m).
    public const float TooClose = 1f;

    public static bool ForLbw(LbwRules.Verdict verdict, float pitchLine, float impactLine, float lineAtStumps, float heightAtStumps)
    {
        const float half = BallLedgerMath.StumpHalfWidth;
        switch (verdict)
        {
            case LbwRules.Verdict.Out:
                return true;
            case LbwRules.Verdict.PitchedOutsideLeg:
                return pitchLine > -half - NearLine && Hitting(lineAtStumps, heightAtStumps);
            case LbwRules.Verdict.OutsideLeg:
                return impactLine > -half - NearLine && Hitting(lineAtStumps, heightAtStumps);
            case LbwRules.Verdict.OutsideOffPlayingAShot:
                return impactLine < half + NearLine && Hitting(lineAtStumps, heightAtStumps);
            default:
                return Hitting(lineAtStumps, heightAtStumps);
        }
    }

    private static bool Hitting(float line, float height) =>
        Mathf.Abs(line) < BallLedgerMath.StumpHalfWidth + NearLine && height < BallLedgerMath.StumpHeight + NearHeight;

    /// Why it was not out, under the "NOT OUT".
    public static string Why(LbwRules.Verdict verdict)
    {
        switch (verdict)
        {
            case LbwRules.Verdict.PitchedOutsideLeg: return "Pitched outside leg";
            case LbwRules.Verdict.OutsideOffPlayingAShot: return "Hit outside off, playing a shot";
            case LbwRules.Verdict.OutsideLeg: return "Hit outside leg";
            case LbwRules.Verdict.MissingStumps: return "Missing the stumps";
            case LbwRules.Verdict.GoingOver: return "Going over the top";
            default: return "";
        }
    }
}

/// <summary>
/// Where the batter's legs are, worked out from his head, since a headset does not track them: two
/// upright pads, one behind the other down the pitch. He stands side-on with his eyes over his toes, so
/// his shins are a little to the leg side of his head.
/// </summary>
public static class LegGuard
{
    /// A pad's half-width, and how high the legs stop the ball (the top of the thigh, as a share of
    /// eye height).
    public const float PadRadius = 0.10f, LegShare = 0.52f;
    /// Each foot this far from the head along the pitch, and the shins this far to the leg side of it.
    public const float HalfStance = 0.2f, ToesToShins = 0.12f;
    /// Loses most of its pace into the pad, keeps more of it along the pad.
    private const float Rebound = 0.15f, Glance = 0.55f;

    /// The ball's path from `from` to `to` (centres, one frame) meets a leg: where its centre was, and
    /// the way out of the pad. The bowler is at -X. False when it starts inside one: he has stepped
    /// onto it, which is not the ball hitting him.
    public static bool Hit(Vector3 from, Vector3 to, Vector3 head, float groundY, bool leftHanded, float ballRadius,
                           out Vector3 at, out Vector3 normal)
    {
        at = normal = Vector3.zero;
        float top = groundY + (head.y - groundY) * LegShare;
        float shinZ = head.z + (leftHanded ? ToesToShins : -ToesToShins);
        float r = PadRadius + ballRadius;
        Vector2 a = new Vector2(from.x, from.z), d = new Vector2(to.x - from.x, to.z - from.z);
        float dd = Vector2.Dot(d, d), first = float.MaxValue;
        if (dd < 1e-10f)
            return false;
        for (int foot = -1; foot <= 1; foot += 2)
        {
            Vector2 leg = new Vector2(head.x + foot * HalfStance, shinZ);
            Vector2 rel = a - leg;
            float b = Vector2.Dot(rel, d), c = Vector2.Dot(rel, rel) - r * r;
            float disc = b * b - dd * c;
            if (c <= 0f || b >= 0f || disc < 0f)
                continue;
            float t = (-b - Mathf.Sqrt(disc)) / dd;
            if (t > 1f || t >= first || Mathf.Lerp(from.y, to.y, t) > top)
                continue;
            first = t;
            at = Vector3.Lerp(from, to, t);
            normal = new Vector3(at.x - leg.x, 0f, at.z - leg.y).normalized;
        }
        return first <= 1f;
    }

    /// How the ball comes off the pad.
    public static Vector3 Off(Vector3 velocity, Vector3 normal)
    {
        float into = Vector3.Dot(velocity, normal);
        return (velocity - into * normal) * Glance - into * Rebound * normal;
    }
}

/// <summary>Whether the batter is in his ground, for a stumping.</summary>
public static class CreaseRules
{
    /// The popping crease at the batter's end; behind it is toward +X.
    public const float PoppingX = BallDelivery.BatsmanStumpsX - BallDelivery.PoppingCreaseDistance;
    /// His back foot, this far behind his head in a stride, and the bat's toe counts as grounded this
    /// close to the turf.
    public const float BackFoot = 0.35f, BatGrounded = 0.06f;

    /// Some part of his foot or grounded bat is behind the crease (on the line is out, Law 30).
    public static bool InGround(float headX, Vector3 batToe, float groundY) =>
        headX + BackFoot > PoppingX || (batToe.y - groundY <= BatGrounded && batToe.x > PoppingX);
}
