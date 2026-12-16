using UnityEngine;

/// <summary>
/// The stadium's roofed dugout, in the gap left in the boards on the pavilion side (DugoutBuilder
/// makes it, under the Stadium root, so the club ground puts it away with the rest). These are its
/// measurements: BattingSide seats the team on its bench by them.
/// </summary>
public static class Dugout
{
    public const string ObjectName = "Dugout";
    /// Bearing (degrees from +x toward +z): the middle of the board taken out for it, 29 degrees off
    /// the batter's line, well clear of the sightscreen.
    public const float Bearing = 151.25f;
    /// The bench, outside the rope (56.64) and under the roof (59.4 to 61.7).
    public const float BenchRadius = 60.9f, SeatHeight = 0.46f, Spacing = 1.35f;
    public const float Width = 8.4f;

    /// Out from the middle of the ground, and along the bench.
    public static Vector3 Out => new Vector3(Mathf.Cos(Bearing * Mathf.Deg2Rad), 0f, Mathf.Sin(Bearing * Mathf.Deg2Rad));
    public static Vector3 Along => Vector3.Cross(Vector3.up, Out);

    /// The floor under seat `i` of `count`.
    public static Vector3 Seat(int i, int count) =>
        Out * BenchRadius + Along * ((i - (count - 1) * 0.5f) * Spacing) + Vector3.up * BallFlight.OutfieldY;
}
