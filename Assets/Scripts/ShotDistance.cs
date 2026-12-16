using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shot distances. When a hit clears the rope on the full, the flight is carried on from where it
/// crossed - same speed, same drag (BallFlight) - to where it would have come down; how far that is
/// from where the ball was struck is the six's distance, for the shot card (ShotCard) and the
/// replay's distance card (SixCard). Every hit's projected carry goes to the shot card too.
/// Sits on Main/Displays.
/// </summary>
public class ShotDistance : MonoBehaviour
{
    public static ShotDistance Instance;

    private Vector3 hitPoint;
    private readonly List<BallFlight.Sample> samples = new List<BallFlight.Sample>(1024);

    /// This ball's six in metres, 0 if it was not one.
    public float SixMetres { get; private set; }
    /// Who hit it (taken as it cleared the rope, before the over's change of strike).
    public string SixBatter { get; private set; }

    void Start()
    {
        if (ShotDistance.Instance == null)
            ShotDistance.Instance = this;
    }

    public void Clear()
    {
        SixMetres = 0f;
        SixBatter = null;
    }

    /// The bat met the ball here (called once the ball has its new velocity). The shot card gets
    /// the projected carry straight away: where the ball will first land, ignoring fielders.
    public void RecordHit(Vector3 position)
    {
        hitPoint = position;
        Clear();
        Rigidbody ball = Main.Instance != null ? Main.Instance.theBallRigidBody : null;
        if (ShotCard.Instance == null || ball == null)
            return;
        BallFlight.Simulate(position, ball.linearVelocity, BallFlight.DeliveryEffects.None, 8f, samples, s => s.bounced);
        ShotCard.Instance.SetDistance(HorizontalFromHit(LastSample(position)), false);
    }

    /// The ball has just cleared the rope without bouncing.
    public void OnSix(Vector3 position, Vector3 velocity)
    {
        float ground = BallFlight.OutfieldY + BallFlight.Radius;
        BallFlight.Simulate(position, velocity, BallFlight.DeliveryEffects.None, 10f, samples,
            s => s.position.y <= ground && s.velocity.y <= 0f || s.bounced);
        float distance = HorizontalFromHit(LastSample(position));
        SixMetres = distance;
        HUD hud = HUD.Instance;
        SixBatter = hud != null && hud.CurrentBatsman != null ? hud.CurrentBatsman.Name : null;
        if (ShotCard.Instance != null)
            ShotCard.Instance.SetDistance(distance, true);
    }

    private Vector3 LastSample(Vector3 fallback) => samples.Count > 0 ? samples[samples.Count - 1].position : fallback;

    private float HorizontalFromHit(Vector3 point) => new Vector2(point.x - hitPoint.x, point.z - hitPoint.z).magnitude;
}
