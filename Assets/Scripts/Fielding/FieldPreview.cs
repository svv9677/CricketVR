using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The field preview's rules (FieldPreviewPanel), pure: where a place on the ground goes on the
/// round map seen the batter's way, and whether the field has been changed.
///
/// The map is the batter's view from above: the bowler's end at the top (-x on the pitch), the
/// batter's right at the right (+z). So the off side (+z for a right-hander, FieldSets) is on the
/// right for a right-hander and on the left for a left-hander.
/// </summary>
public static class FieldPreview
{
    /// A mark this far from every mark of the old field is a move worth announcing (metres).
    public const float Moved = 3f;

    /// A world place in map units: the rope is a circle of radius 1 about the middle of the pitch.
    public static Vector2 ToMap(Vector3 world, float boundary)
    {
        var p = new Vector2(world.z, -world.x) / Mathf.Max(1f, boundary);
        return p.sqrMagnitude > 1f ? p.normalized : p;
    }

    /// +1: the off side is on the map's right (a right-hander); -1: on its left.
    public static float OffSide(eBattingStyle hand) => hand == eBattingStyle.LeftHanded ? -1f : 1f;

    /// Whether `now` is a different field from `before`: places are places, whoever stands there.
    /// False when either is not there yet (the first ball, a match just continued).
    public static bool Changed(IReadOnlyList<Vector3> before, IReadOnlyList<Vector3> now, float tolerance = Moved)
    {
        if (before == null || now == null || before.Count == 0 || now.Count == 0)
            return false;
        if (before.Count != now.Count)
            return true;
        var taken = new bool[before.Count];
        for (int i = 0; i < now.Count; i++)
        {
            int best = -1;
            float bestSqr = tolerance * tolerance;
            for (int j = 0; j < before.Count; j++)
            {
                float dx = now[i].x - before[j].x, dz = now[i].z - before[j].z;
                float sqr = dx * dx + dz * dz;
                if (!taken[j] && sqr <= bestSqr)
                {
                    best = j;
                    bestSqr = sqr;
                }
            }
            if (best < 0)
                return true;
            taken[best] = true;
        }
        return false;
    }
}
