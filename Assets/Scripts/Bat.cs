using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

public partial class Bat : MonoBehaviour
{
    [SerializeField]
    protected Transform controllerParent;
    [SerializeField]
    public Transform leftHandParent;
    [SerializeField]
    public Transform rightHandParent;
    [SerializeField]
    public Vector3 leftGrabOffsetPosition;
    // Euler degrees, not a raw quaternion. The old Quaternion fields held degree values
    // typed into x/y/z/w (magnitude ~38), which normalised to an arbitrary rotation.
    [SerializeField]
    public Vector3 leftGrabOffsetEuler;
    [SerializeField]
    public Vector3 rightGrabOffsetPosition;
    [SerializeField]
    public Vector3 rightGrabOffsetEuler;
    [SerializeField]
    protected GameObject trackerObject;
    [SerializeField]
    protected GameObject fieldersParent;

    public bool grabbable = true;

    [HideInInspector]
    public Transform attachParent;
    [HideInInspector]
    public Vector3 trackerVelocity;
    [HideInInspector]
    public List<float> trackerMags;
    [HideInInspector]
    public bool hasHitBall;

    private bool grabbing = false;
    private Collider[] myColliders;
    private Rigidbody myRigidBody;
    private Vector3 ballInitialVelocity;

    public Vector3 startingPosition;
    public Quaternion startingRotation;

    public Vector3 trackerPos { get { return trackerObject.transform.position; } }
    private Vector3 trackerPreviousPos;

    [HideInInspector]
    public BoxCollider batCollider;
    [HideInInspector]
    public Vector3 originalSize;


    // Start is called before the first frame update
    void Start()
    {
        batCollider = GetComponent<BoxCollider>();
        originalSize = batCollider.size;

        startingPosition = transform.localPosition;
        startingRotation = transform.localRotation;

        myColliders = GetComponentsInChildren<Collider>();
        myRigidBody = GetComponent<Rigidbody>();

        hasHitBall = false;
        // BatWhoosh (the air off the blade) and BatMarks (the ball's prints on the face) are on the
        // Bat prefab, put there by CricketVR > Scene Objects > Place Bat Audio And Marks.
    }

    public void CheckAndGrab()
    {
        if (grabbable && !grabbing)
        {
            // Set Bat to Ignore Hands Collision
            SetBatIgnoreHandCollision(true);

            grabbing = true;
        }
        if (!grabbable && grabbing)
        {
            // Enable Bat & Hands Collision
            SetBatIgnoreHandCollision(false);

            grabbing = false;
        }
    }

    public void SetBatIgnoreHandCollision(bool ignore)
    {
        Collider[] lColliders = controllerParent.GetComponentsInChildren<Collider>();

        foreach (Collider mc in myColliders)
        {
            foreach (Collider lc in lColliders)
            {
                if (!lc.isTrigger && !mc.isTrigger)
                    Physics.IgnoreCollision(lc, mc, ignore);
            }
        }
    }

    // ---- Contact (see BatContact / BatGeometry) -------------------------------------------------
    private BatGeometry geometry;
    private BatSounds sounds;
    private bool havePreviousPose;
    private Vector3 previousPosition;
    private Quaternion previousRotation;
    private Vector3 previousBallPosition;
    /// The Easy bat's help: how fast the sweet spot has been going (BattingHelp).
    private readonly BattingHelp.Swing swing = new BattingHelp.Swing();

    /// Every bat-ball contact, for the scoreboard and anything else that wants to know.
    public static event System.Action<ShotInfo> ShotStruck;

    private void CheckForContact()
    {
        Main inst = Main.Instance;
        Rigidbody ball = inst != null ? inst.theBallRigidBody : null;
        // The ball as drawn, not as simulated. With interpolation on (set at release) the transform
        // is where the player sees the ball this frame; ball.position is the last physics step,
        // which runs up to one step (10 ms, 35 cm at 35 m/s) ahead and jitters by a different amount
        // every frame as 100 Hz physics beats against the display rate. The bat is posed at display
        // time, so sweeping it against the physics ball met a ball the player never saw, early, with
        // the bat turned up to 20-40 degrees short of where it looked in a hard swing.
        Vector3 ballNow = ball != null ? ball.transform.position : Vector3.zero;

        RememberSwing();
        bool live = ball != null && !ball.isKinematic && !hasHitBall && !holdingStill &&
                    inst.gameState == eGameState.InGame_DeliverBallLoop && !ContactSuspended;
        if (live && havePreviousPose && (ballNow - previousBallPosition).sqrMagnitude < 9f)
        {
            TrySweep(inst, ball, ballNow);
            // Past the bat: his legs may stop it.
            if (!hasHitBall)
                BodyContact.Check(inst, ball, previousBallPosition, ballNow, trackerVelocity.magnitude);
            // Off the bat or the pad it is not where it was drawn.
            ballNow = ball.transform.position;
        }

        previousPosition = transform.position;
        previousRotation = transform.rotation;
        previousBallPosition = ballNow;
        havePreviousPose = true;
    }

    /// The sweet spot's velocity this frame, before the contact check, so the peak includes it.
    private void RememberSwing()
    {
        if (geometry == null)
            geometry = GetComponent<BatGeometry>();
        if (geometry == null || !geometry.IsFitted)
            return;
        if (!havePreviousPose)
        {
            swing.Clear();
            return;
        }
        swing.Add(SweetSpotVelocity(1f), Time.time);
    }

    private Vector3 SweetSpotVelocity(float t)
    {
        Vector3 pivotLocal = attachParent != null ? transform.InverseTransformPoint(attachParent.position) : Vector3.zero;
        return BatContact.PointVelocity(new Vector3(0f, 0f, geometry.Blade.sweetZ), transform.lossyScale.x,
                                        previousPosition, previousRotation, transform.position, transform.rotation,
                                        Mathf.Max(Time.deltaTime, 1e-4f), pivotLocal, t);
    }

    private void TrySweep(Main inst, Rigidbody ball, Vector3 ballNow)
    {
        if (geometry == null)
            geometry = GetComponent<BatGeometry>();   // on the Bat prefab, markers fitted in the editor
        if (geometry == null || !geometry.IsFitted)
        {
            Debug.LogError("Bat has no fitted BatGeometry - run Tools > CricketVR > Build UI Prefabs (or Fit on the component).", this);
            return;
        }
        float scale = transform.lossyScale.x;
        // Straight from the difficulty: reading it back off the trigger collider's size depended on
        // this Start having recorded originalSize before Main resized it.
        float widthMultiplier = inst.BatWidthMultiplier;
        BatContact.Blade blade = geometry.Blade;

        // The bat turns about the hand holding it.
        Vector3 pivotLocal = attachParent != null ? transform.InverseTransformPoint(attachParent.position) : Vector3.zero;
        if (!BatContact.Sweep(previousPosition, previousRotation, transform.position, transform.rotation, scale,
                              previousBallPosition, ballNow, blade, widthMultiplier, BallFlight.Radius, pivotLocal,
                              out BatContact.Hit hit))
            return;

        float dt = Mathf.Max(Time.deltaTime, 1e-4f);
        Vector3 contactWorld = hit.position + hit.rotation * (hit.localBat * scale);
        // The bat's velocity comes from the poses the player saw, the same two the sweep used, so
        // the direction of the hit agrees with the swing on screen. The controller's own reported
        // velocity used to override this when "close enough" (within 60% of the swing speed - 18 m/s
        // of disagreement at 30 m/s), but the runtime filters it, it lags the pose at the peak of a
        // swing, and its angular velocity is combined with a lever arm in a frame we never checked -
        // all errors that grow with swing speed, which is where shots went the wrong way.
        Vector3 swingVelocity = BatContact.PointVelocity(hit.localBat, scale, previousPosition, previousRotation,
                                                         transform.position, transform.rotation, dt, pivotLocal, hit.t);
        // Bat power scales the swing, not the result: a harder swing hits further, while the ball's
        // own pace still rebounds by the real amount. It used to multiply the outgoing velocity,
        // which also multiplied the ball's pace - a ramp off a 17 km/h bat left at 172 km/h from a
        // 143 km/h delivery. Fixed at 90% of a real swing (Constants.BatPowerFixed); it was a
        // slider.
        Vector3 batPointVelocity = swingVelocity * BatContact.SwingScale(Constants.BatPowerFixed);

        Vector3 incoming = ball.linearVelocity;
        BatContact.Result result = BatContact.Respond(hit, blade, scale, incoming, batPointVelocity, ball.mass, widthMultiplier);
        if (result.velocity == incoming)
            return; // grazed, already separating
        // Easy helps the ball on its way; where it was met (quality, kind) is still reported as it was.
        bool help = BattingHelp.For(inst.Difficulty);
        float plainExit = result.velocity.magnitude;
        if (help)
        {
            BatContact.Hit helpedHit = BattingHelp.TowardMiddle(hit, blade, incoming);
            Vector3 helpedSwing = BattingHelp.Velocity(SweetSpotVelocity(hit.t), hit.rotation * helpedHit.localNormal, swing, Time.time);
            BatContact.Result helped = BatContact.Respond(helpedHit, blade, scale, incoming, helpedSwing, ball.mass, widthMultiplier);
            if (helped.velocity != incoming)
            {
                result.velocity = helped.velocity;
                result.impactSpeed = helped.impactSpeed;
            }
        }
        Vector3 outgoing = result.velocity;

        // Put the ball back where it touched the bat - the frame may have carried it through.
        Vector3 contactCentre = hit.position + hit.rotation * (hit.localBall * scale);
        Vector3 normal = (contactCentre - contactWorld).normalized;
        contactCentre += normal * 0.002f;
        ball.position = contactCentre;
        ball.transform.position = contactCentre;
        ball.linearVelocity = outgoing;

        Debug.Log($"[BatHit] {result.kind} quality={result.quality:F2} e={result.restitution:F2} M={result.effectiveMass:F2} " +
                  $"in={incoming.magnitude:F1} bat={batPointVelocity.magnitude:F1} impact={result.impactSpeed:F1} out={outgoing.magnitude:F1} " +
                  $"local={hit.localBat.ToString("F3")} normal={normal.ToString("F2")} t={hit.t:F2} " +
                  $"width={widthMultiplier:F0}x help={help} plain={plainExit:F1}");
        // The same contact on the real-width blade, for measuring (the career): the shield only
        // ever changes the shot, never the measurement (RealBlade).
        RealBlade.Contact real = RealBlade.Evaluate(hit, blade, scale, widthMultiplier, incoming, batPointVelocity, ball.mass);
        // Report the swing the player actually made, not the power-scaled one.
        OnBallHit(inst, incoming, outgoing, swingVelocity.magnitude, result, real, contactCentre);
    }

    private void OnBallHit(Main inst, Vector3 incoming, Vector3 outgoing, float batSpeed, BatContact.Result result,
                           RealBlade.Contact real, Vector3 contactCentre)
    {
        hasHitBall = true;
        inst.gameState = eGameState.InGame_BallHit;

        if (sounds == null)
            sounds = GetComponent<BatSounds>();
        if (sounds != null)
            sounds.Play(result.kind, result.impactSpeed, inst.theBall.transform.position, result.quality);

        ShotStruck?.Invoke(new ShotInfo
        {
            ballSpeedIn = incoming.magnitude,
            batSpeed = batSpeed,
            exitSpeed = outgoing.magnitude,
            quality = result.quality,
            contactLabel = BatContact.Label(result.kind),
            edge = result.edge,
            kind = result.kind,
            impactSpeed = result.impactSpeed,
            exitVelocity = outgoing,
            contactPoint = contactCentre,
            incoming = incoming,
            realQuality = real.quality,
            realContact = real.contact,
            realKind = real.kind,
            realExitVelocity = real.exitVelocity,
        });

        // Haptics follow the contact too, in the controller holding the bat only (2026-11-07: "Only
        // the controller that I'm using for the bat should have the haptic vibration"), and match the
        // sound: as hard as it was hit, a mishit buzzing harder and longer (ImpactCurves).
        ImpactCurves.HitHaptics(result.impactSpeed, ImpactCurves.Clean(result.kind), out float strength, out float duration);
        XRInput.SendHaptics(attachParent == leftHandParent, strength, duration);
        ShotDistance.Instance.RecordHit(inst.theBall.transform.position);
        if (SceneManager.GetActiveScene().name == "Nets")
            StartCoroutine(AutomaticReset(2f));
    }

    /// Nets only: a hit ball is called dead after `delay`. Only while it is still the hit ball in
    /// play - by then a ball that was bowled, caught or reset has moved on (BowledLoop's wicket
    /// pause outlasts the delay), and forcing BallMissed there scored a second ball and could
    /// reset the next delivery mid run-up.
    private IEnumerator AutomaticReset(float delay)
    {
        yield return new WaitForSeconds(delay);
        eGameState state = Main.Instance.gameState;
        if (state == eGameState.InGame_BallHit || state == eGameState.InGame_BallHitLoop)
            Main.Instance.gameState = eGameState.InGame_BallMissed;
    }

    // The bat-swing term below was originally tuned against a per-frame position delta
    // (metres/frame) rather than a velocity, which made every shot frame-rate dependent.
    // trackerVelocity is now a true m/s velocity; this constant is the frame time that the
    // existing BatAmplifier / ampMin / ampMax tuning implicitly assumed (72 Hz on Quest),
    // so shot power is unchanged on device but no longer varies with framerate.
    public const float SwingTuningReferenceDeltaTime = 1f / 72f;

    // Update is called once per frame
    private void Update()
    {
        trackerVelocity = (trackerPos - trackerPreviousPos) / Mathf.Max(Time.deltaTime, 1e-5f);
        if (trackerMags.Count < 5)
        {
            trackerMags.Add(trackerVelocity.magnitude);
        }
        else
        {
            trackerMags.RemoveAt(0);
            trackerMags.Add(trackerVelocity.magnitude);
        }
        trackerPreviousPos = trackerPos;
    }

    // While grip calibration runs the bat stands still in the world instead of following the hand,
    // so the player can move the controller onto the handle (see BatGripCalibration).
    private bool holdingStill;
    private Vector3 stillPosition;
    private Quaternion stillRotation;

    public void HoldStill(Vector3 position, Quaternion rotation)
    {
        holdingStill = true;
        stillPosition = position;
        stillRotation = rotation;
    }

    public void ReleaseHold()
    {
        holdingStill = false;
    }

    public void SetGrabOffset(bool leftHand, Vector3 position, Vector3 euler)
    {
        if (leftHand)
        {
            leftGrabOffsetPosition = position;
            leftGrabOffsetEuler = euler;
        }
        else
        {
            rightGrabOffsetPosition = position;
            rightGrabOffsetEuler = euler;
        }
    }

    void LateUpdate()
    {
        if (holdingStill)
        {
            myRigidBody.transform.position = stillPosition;
            myRigidBody.transform.rotation = stillRotation;
            havePreviousPose = false;
            return;
        }

        // Check if we need to start the attach/detach step
        CheckAndGrab();

        if (attachParent == null)
            return;

        // If all set, and grabbing, update the transforms
        if (grabbable && grabbing)
        {
            HeldPose(out Vector3 finalPos, out Quaternion finalRot);
            myRigidBody.transform.position = finalPos;
            myRigidBody.transform.rotation = finalRot;
            CheckGroundTap();
        }

        CheckForContact();
        if (Main.Instance != null)
            HitWicket.Watch(Main.Instance, this);
    }

    /// Where the bat is with the hand holding it where attachParent is now.
    private void HeldPose(out Vector3 position, out Quaternion rotation)
    {
        Vector3 destPos = attachParent.TransformPoint(Vector3.zero); // Replace with any local offset on hand, if needed
        Quaternion destRot = attachParent.rotation * Quaternion.identity; // Replace with any local rotation on hand

        Vector3 grabOffsetPosition;
        Quaternion grabOffsetRotation;
        if (attachParent == rightHandParent)
        {
            grabOffsetPosition = rightGrabOffsetPosition;
            grabOffsetRotation = Quaternion.Euler(rightGrabOffsetEuler);
        }
        else
        {
            grabOffsetPosition = leftGrabOffsetPosition;
            grabOffsetRotation = Quaternion.Euler(leftGrabOffsetEuler);
        }

        position = destPos + destRot * grabOffsetPosition;
        rotation = destRot * grabOffsetRotation;
        KeepAboveGround(destPos, ref position, ref rotation);
    }

}
