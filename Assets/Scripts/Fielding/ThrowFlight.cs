using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A throw's path through the air: one gravity arc on the full, or two with a bounce short of the
/// receiver when it is too far for that. Planned, not simulated, so it always gets there. Used by
/// ThrowBack (the dead ball going home) and RunPlay (a throw at a run out).
/// </summary>
public class ThrowFlight
{
    /// Fastest throw, m/s. A long throw bounces this far short of the receiver.
    public const float MaxSpeed = 27f, BounceShort = 7f;
    /// A fielder's throw on the full reaches this far.
    public const float FielderDirect = 38f;

    private struct Segment
    {
        public Vector3 start, velocity;
        public float from, to;
    }

    private readonly List<Segment> flight = new List<Segment>();
    /// Seconds in the air.
    public float Time { get; private set; }
    public bool Bounces => flight.Count > 1;

    /// From `from` to `to`, aimed at about `aimTime` in the air (faster for a long one, up to
    /// MaxSpeed); beyond `direct` metres, one bounce BounceShort before `to`.
    public void Plan(Vector3 from, Vector3 to, float direct, float aimTime)
    {
        flight.Clear();
        Vector3 flat = Flat(to - from);
        float d = Mathf.Max(0.1f, flat.magnitude);
        Vector3 dir = flat / d;
        if (d <= direct)
            Add(from, to, dir, Speed(d, aimTime), 0f);
        else
        {
            Vector3 bounce = to - dir * BounceShort;
            bounce.y = BallFlight.GroundY(bounce) + BallFlight.Radius;
            float t1 = Add(from, bounce, dir, MaxSpeed, 0f);
            Add(bounce, to, dir, MaxSpeed * 0.7f, t1);
        }
        Time = flight[flight.Count - 1].to;
    }

    private static float Speed(float d, float aimTime) => Mathf.Clamp(d / aimTime, 8f, MaxSpeed);

    /// Seconds a throw of `d` metres will take, as Plan would make it.
    public static float TimeFor(float d, float direct, float aimTime) =>
        d <= direct ? Mathf.Max(0.05f, d / Speed(Mathf.Max(0.1f, d), aimTime))
                    : (d - BounceShort) / MaxSpeed + BounceShort / (MaxSpeed * 0.7f);

    private float Add(Vector3 from, Vector3 to, Vector3 dir, float h, float startTime)
    {
        float t = Mathf.Max(0.05f, Flat(to - from).magnitude / h);
        float g = -Physics.gravity.y;
        float vy = (to.y - from.y + 0.5f * g * t * t) / t;
        flight.Add(new Segment { start = from, velocity = dir * h + Vector3.up * vy, from = startTime, to = startTime + t });
        return startTime + t;
    }

    /// Where the ball is `t` seconds after it left the hand.
    public Vector3 Evaluate(float t, out Vector3 velocity)
    {
        Segment s = flight[flight.Count - 1];
        foreach (Segment seg in flight)
            if (t <= seg.to) { s = seg; break; }
        float dt = t - s.from;
        velocity = s.velocity + Physics.gravity * dt;
        return s.start + s.velocity * dt + 0.5f * Physics.gravity * dt * dt;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}
