using System.Collections;
using UnityEngine;

public class Ball : MonoBehaviour
{
    private Rigidbody myRigidBody;

    [SerializeField]
    protected AudioClip audioClip;

    //[HideInInspector]
    //public ParticleSystem myParticles;
    [HideInInspector]
    public TrailRenderer myParticles;
    [HideInInspector]
    public bool fresh;
    [HideInInspector]
    public bool bounced;
    [HideInInspector]
    public bool wide;
    [HideInInspector]
    public Vector3 lastVelocity;

    /// Swing and turn for the delivery in flight, set by Main at release.
    [HideInInspector]
    public BallFlight.DeliveryEffects deliveryEffects;
    private bool touchingGround;

    /// Where the current delivery actually pitched, and where it crossed the batsman's stumps
    /// (NaN until it has). What the aim is checked against.
    [HideInInspector] public Vector3 lastPitchPoint = new Vector3(float.NaN, 0f, 0f);
    [HideInInspector] public float lastLineAtStumps = float.NaN;
    private Vector3 prevPosition;
    /// Seconds of path the trail shows: bowled (0.07 s, ~2.5 m at 35 m/s; was 0.12) and after the
    /// hit. Was 0.25 s throughout.
    private const float DeliveryTrail = 0.07f, HitTrail = 0.3f;
    /// While it is being bowled the trail is drawn at half its opacity; once hit, at full.
    private const float DeliveryTrailAlpha = 0.5f;
    private Gradient hitColours, deliveryColours;
    private bool deliveryLook;

    /// The trail's own colours after the hit; the same at DeliveryTrailAlpha of their opacity while
    /// it is bowled. Set only when it changes: assigning a gradient copies it.
    private void SetTrailLook(bool delivery)
    {
        if (hitColours == null)
        {
            hitColours = myParticles.colorGradient;
            GradientAlphaKey[] alphas = hitColours.alphaKeys;
            for (int i = 0; i < alphas.Length; i++)
                alphas[i].alpha *= DeliveryTrailAlpha;
            deliveryColours = new Gradient { mode = hitColours.mode };
            deliveryColours.SetKeys(hitColours.colorKeys, alphas);
            deliveryLook = false;
        }
        if (delivery == deliveryLook)
            return;
        deliveryLook = delivery;
        myParticles.colorGradient = delivery ? deliveryColours : hitColours;
    }

    // The seamed ball the player sees (BallVisual) is on the Ball prefab, with its child mesh.
    void Start()
    {
        myRigidBody = GetComponent<Rigidbody>();
        // A Rigidbody property the inspector does not show, so it cannot be authored.
        myRigidBody.maxAngularVelocity = 100f;
        fresh = true;
        bounced = false;
        wide = false;
    }

    void FixedUpdate()
    {
        Main inst = Main.Instance;
        //if (myParticles == null)  PARTICLE
        //    myParticles = GetComponent<ParticleSystem>();
        if (myParticles == null)
           myParticles = GetComponent<TrailRenderer>();

        // Off the batter's legs: out, run on for leg byes, or dead at his feet.
        BodyContact.Tick(inst, myRigidBody);

        //If, ball comes to a stop by itself, BEFORE a shot, assume that it was a dead ball
        // (It has pitched: `fresh` is cleared at the bounce. This tested `bounced`, which is only
        // ever set after a hit, so a delivery that died short of the keeper hung the game.)
        if (!fresh && !BodyContact.Struck && !myRigidBody.isKinematic && myRigidBody.linearVelocity.magnitude < 0.1f && inst.gameState == eGameState.InGame_DeliverBallLoop)
        {
            inst.resetDelay = 0.5f;
            // A wide still live for a stumping is a wide yet.
            inst.gameState = wide ? eGameState.InGame_BallMissed : eGameState.InGame_ResetToReady;
        }

        // Set the particles to not leave unwanted trails
        if (inst.gameState != eGameState.InGame_BallHit &&
            inst.gameState != eGameState.InGame_BallHitLoop &&
            inst.gameState != eGameState.InGame_BallMissed &&
            inst.gameState != eGameState.InGame_BallMissedLoop &&
            inst.gameState != eGameState.InGame_BallPastBoundary &&
            inst.gameState != eGameState.InGame_BallPastBoundaryLoop &&
            inst.gameState != eGameState.InGame_DeliverBall &&
            inst.gameState != eGameState.InGame_DeliverBallLoop)
        {
            //if (myParticles.isPlaying) PARTICLE
            //{
            //    myParticles.Stop();
            //    myParticles.Clear();
            //}
            if (myParticles.enabled)
            {
                myParticles.Clear();
                myParticles.enabled = false;
            }
        }
        //else if (!myParticles.isPlaying) PARTICLE
        //{
        //    myParticles.Play();
        //}
        else if (!myParticles.enabled)
        {
            myParticles.enabled = true;
        }
        // Shorter and half see-through while it is being bowled (a long, solid streak coming at the
        // batter gives the line away and clutters the view), as it was once it is hit.
        if (myParticles.enabled)
        {
            bool delivery = inst.gameState == eGameState.InGame_DeliverBall || inst.gameState == eGameState.InGame_DeliverBallLoop;
            myParticles.time = delivery ? DeliveryTrail : HitTrail;
            SetTrailLook(delivery);
        }

        Vector3 here = myRigidBody.position;
        if (inst.gameState == eGameState.InGame_DeliverBallLoop && float.IsNaN(lastLineAtStumps) &&
            prevPosition.x < BallDelivery.BatsmanStumpsX && here.x >= BallDelivery.BatsmanStumpsX)
        {
            float f = (BallDelivery.BatsmanStumpsX - prevPosition.x) / Mathf.Max(1e-5f, here.x - prevPosition.x);
            lastLineAtStumps = Mathf.Lerp(prevPosition.z, here.z, f);
            // Over the batter's head at the stumps: a wide, called there like the side wides.
            float heightAtStumps = Mathf.Lerp(prevPosition.y, here.y, f);
            if (heightAtStumps - BallFlight.Radius > HeadTop() && !BodyContact.Struck)
            {
                wide = true;
                inst.gameState = eGameState.InGame_BallMissed;
            }
        }
        prevPosition = here;

        // Air and ground forces, from the shared model in BallFlight so that delivery aiming and the
        // fielders' prediction see exactly the flight the player sees.
        if (!myRigidBody.isKinematic)
        {
            Vector3 velocity = myRigidBody.linearVelocity;
            bool swinging = inst.gameState == eGameState.InGame_DeliverBallLoop && fresh;
            Vector3 air = BallFlight.AirAcceleration(velocity,
                swinging ? deliveryEffects.swingAccelPerV2 : 0f, deliveryEffects.swingSign);
            // A top-spinner's dip (BallFlight.DeliveryEffects.dip), until it pitches.
            if (swinging && deliveryEffects.dip != 0f)
                air.y -= deliveryEffects.dip;
            myRigidBody.AddForce(air, ForceMode.Acceleration);

            // PhysX has no rolling resistance, so without this a ball on the ground rolls forever.
            if (touchingGround && Mathf.Abs(velocity.y) < 0.5f)
            {
                Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z);
                float speed = horizontal.magnitude;
                if (speed > 1e-4f)
                {
                    float slowed = Mathf.Max(0f, speed - BallFlight.RollingDecelAt(transform.position, speed) * Time.fixedDeltaTime);
                    myRigidBody.linearVelocity = new Vector3(velocity.x * slowed / speed, velocity.y, velocity.z * slowed / speed);
                    myRigidBody.angularVelocity *= slowed / speed;
                }
            }
        }
        touchingGround = false;

        if (transform.position.y <= -10f)
        {
            myRigidBody.linearVelocity = Vector3.zero;
            myRigidBody.isKinematic = true;
        }
    }

    /// The top of the batter's head: the player's own eyes (the headset) plus the head above them.
    /// A ball passing the stumps with all of it above this is wide.
    private const float EyesToHeadTop = 0.12f, StandingEyes = 1.65f;

    private static float HeadTop()
    {
        Camera eye = Camera.main;
        float eyes = eye != null ? eye.transform.position.y : BallFlight.GroundY(new Vector3(BallDelivery.BatsmanStumpsX, 0f, 0f)) + StandingEyes;
        return Striker.HeadTopY(eyes + EyesToHeadTop);   // the partner's head, when he is the striker
    }

    public void PlayTrail()
    {

    }

    public void StopTrail()
    {

    }

    private void LateUpdate()
    {
        lastVelocity = myRigidBody.linearVelocity;
    }

    //private void OnCollisionEnter(Collision collision)
    //{
    //    if (fresh && collision.gameObject.name == "Plane")
    //    {
    //        firstImpact = transform.position.x;
    //        //print("1: " + transform.position.x);
    //        //print(Main.Instance.currentBowlingConfig.length);
    //        //print("### " + transform.position.z);
    //    }
    //}

    private void OnCollisionStay(Collision collisionInfo)
    {
        if (collisionInfo.gameObject.CompareTag("Ground"))
            touchingGround = true;
    }

    /// Every collision the ball makes, with how hard it went in along the contact (m/s): for the
    /// sounds of it pitching, bouncing and hitting the boards (MatchSounds).
    public static event System.Action<Collision, float> Collided;

    public void OnCollisionEnter(Collision collisionInfo)
    {
        Main inst = Main.Instance;
        if (Collided != null && collisionInfo.contactCount > 0)
            Collided(collisionInfo, Mathf.Abs(Vector3.Dot(collisionInfo.relativeVelocity, collisionInfo.GetContact(0).normal)));
        // The pitch grips: take the pace off the bounce PhysX has just resolved (BallFlight.Bounce
        // models the same, so the fielders' prediction agrees). Before the turn below, which only
        // rotates it.
        // A hard impact gives less back than PhysX's fixed e (BallFlight.Restitution): scale the
        // rebound PhysX has just resolved to the e for how hard it came in.
        if (collisionInfo.gameObject.CompareTag("Ground") && collisionInfo.contactCount > 0)
        {
            bool pitch = BallFlight.OnPitch(collisionInfo.GetContact(0).point);
            float impact = Mathf.Abs(collisionInfo.relativeVelocity.y);
            Vector3 v = myRigidBody.linearVelocity;
            if (v.y > 0f && impact > BallFlight.BounceThreshold)
                myRigidBody.linearVelocity = new Vector3(v.x, Mathf.Min(v.y, BallFlight.Restitution(pitch, impact) * impact), v.z);
        }
        if (collisionInfo.gameObject.CompareTag("Ground") && collisionInfo.contactCount > 0 &&
            BallFlight.OnPitch(collisionInfo.GetContact(0).point))
        {
            Vector3 v = myRigidBody.linearVelocity;
            myRigidBody.linearVelocity = new Vector3(v.x * BallFlight.PitchGrip, v.y, v.z * BallFlight.PitchGrip);
        }
        if(inst.gameState == eGameState.InGame_DeliverBall ||
            inst.gameState == eGameState.InGame_DeliverBallLoop)
        {
            // If we hit pitch, and this is our first bounce after release of delivery
            if (fresh && collisionInfo.gameObject.CompareTag("Ground"))
            {
                //print(transform.position.x);
                //print(((firstImpact + transform.position.x) / 2) - Main.Instance.currentBowlingConfig.length);
                fresh = false;
                lastPitchPoint = collisionInfo.GetContact(0).point;

                // Kick or skid off the first bounce (a top-spinner, a slider): the same rule
                // BallFlight.Simulate aims and predicts with.
                if (deliveryEffects.BounceScale != 1f)
                {
                    Vector3 kv = myRigidBody.linearVelocity;
                    myRigidBody.linearVelocity = new Vector3(kv.x, kv.y * deliveryEffects.BounceScale, kv.z);
                }

                // Turn off the pitch: PhysX has already bounced the ball, so rotate the velocity it
                // bounced with (BallFlight.Turn - the same rule BallDelivery aimed with).
                if (deliveryEffects.turnDegrees != 0f)
                    myRigidBody.linearVelocity = BallFlight.Turn(myRigidBody.linearVelocity, deliveryEffects.turnDegrees);
            }
        }
        if(inst.gameState == eGameState.InGame_BallHit ||
            inst.gameState == eGameState.InGame_BallHitLoop)
        {
            // If we hit the ground after the shot, mark as bounce.
            // (Was name == "Plane" - an object that does not exist in the CricketVR scene,
            //  so this never fired and the dead-ball reset in FixedUpdate never ran.)
            if (collisionInfo.gameObject.CompareTag("Ground"))
                bounced = true;
        }

        if (collisionInfo.gameObject.CompareTag("Ground"))
            touchingGround = true;

        //if (collisionInfo.gameObject.name.Contains("Stump") && audioClip != null)
        //{
        //    if (this.GetComponent<Collider>().bounds.Intersects(collisionInfo.gameObject.GetComponent<Collider>().bounds))
        //    {
        //        AudioSource.PlayClipAtPoint(audioClip, transform.position);
        //    }
        //}
    }

    

    
}
