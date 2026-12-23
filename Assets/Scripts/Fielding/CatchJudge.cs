using UnityEngine;

/// <summary>
/// A take near the rope is only complete once the fielder has the ball under control wholly
/// inside the field (Law 19, 33): a fielder who takes it and then carries over the boundary - a
/// dive that lands beyond it, a step back onto the rope - has not fielded it; it is a boundary,
/// six if it had not bounced (a "catch" taken over the rope), four if it had.
///
/// AnimatedFielderManagement.Take hands a take within `NearRope` of the boundary here instead of
/// calling it fielded on the spot. From then until the fielder has settled - at least `Settle`
/// seconds, on his feet (not diving, down or getting up), at most `GiveUp` - every part of him
/// (feet, hands, head, hips) is watched: any of it over the rope makes it a boundary; otherwise
/// it is fielded (a catch, if it had not bounced), as before. With a team-mate near he flicks it back to
/// him before he goes over (FlickBack). Takes in the middle of the field
/// are called at once, as they always were.
/// </summary>
public class CatchJudge : MonoBehaviour
{
    /// Takes closer than this to the rope wait for the fielder to settle.
    private const float NearRope = 6f;
    private const float Settle = 0.6f, GiveUp = 2.5f;

    private static CatchJudge instance;
    public static float Boundary { get; set; } = 56f;

    private static readonly HumanBodyBones[] Extremities =
    {
        HumanBodyBones.Hips, HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
        HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes,
    };

    private AnimatedFielder fielder;
    private FielderRagdoll ragdoll;
    private readonly Transform[] parts = new Transform[Extremities.Length];
    private string fielderName;
    private float since;

    private void Awake() => instance = this;

    /// True when the take is near enough the rope to be judged here (the caller then does not
    /// call it fielded).
    public static bool Begin(AnimatedFielder fielder, string name)
    {
        if (instance == null || fielder == null)
            return false;
        Vector3 p = fielder.transform.position;
        if (new Vector2(p.x, p.z).magnitude < Boundary - NearRope)
            return false;
        instance.Watch(fielder, name);
        return true;
    }

    private void Watch(AnimatedFielder who, string name)
    {
        fielder = who;
        fielderName = name;
        since = Time.time;
        lastOut = 0f;
        ragdoll = who.GetComponent<FielderRagdoll>();
        Animator animator = who.GetComponent<Animator>();
        for (int i = 0; i < Extremities.Length; i++)
            parts[i] = animator != null && animator.isHuman ? animator.GetBoneTransform(Extremities[i]) : null;
    }

    private void LateUpdate()
    {
        if (fielder == null)
            return;
        Main inst = Main.Instance;
        if (inst == null || inst.gameState != eGameState.InGame_BallHitLoop)
        {
            fielder = null;     // the ball was decided some other way (or the next ball began)
            return;
        }
        if (GoingOver() && FlickBack(inst))
            return;
        if (OverTheRope())
        {
            fielder = null;
            // Carried over the rope with the ball: a boundary. HUD scores six if it never bounced.
            inst.gameState = eGameState.InGame_BallPastBoundary;
            return;
        }
        float held = Time.time - since;
        bool settled = held >= Settle && (ragdoll == null || !ragdoll.Busy);
        if (settled || held >= GiveUp)
        {
            AnimatedFielder who = fielder;
            fielder = null;
            if (RunPlay.StaysLive(who, fielderName))
                return;
            inst.currentFielderName = fielderName;
            inst.gameState = eGameState.InGame_BallFielded;
        }
    }

    /// This near the rope (m) and still going out faster than this (m/s), he will not stop inside it.
    private const float NearlyOver = 0.7f, GoingOut = 1.2f;
    /// A team-mate this near takes it from him, this long in the air (s).
    private const float MateWithin = 18f, FlickTime = 0.8f;
    private float lastOut;

    /// He has it, and is about to carry it over.
    private bool GoingOver()
    {
        float furthest = Out(fielder.transform.position);
        foreach (Transform part in parts)
            if (part != null)
                furthest = Mathf.Max(furthest, Out(part.position));
        float speed = Time.deltaTime > 0f ? (furthest - lastOut) / Time.deltaTime : 0f;
        bool known = lastOut > 0f;
        lastOut = furthest;
        return known && speed > GoingOut && furthest > Boundary - NearlyOver && furthest <= Boundary;
    }

    /// Back up in the air to the nearest man, before he goes over: still live, and still a catch if it
    /// has not touched the ground (Law 33). False: nobody near.
    private bool FlickBack(Main inst)
    {
        Vector3 ball = inst.theBall.transform.position;
        AnimatedFielderManagement field = fielder.GetComponentInParent<AnimatedFielderManagement>();
        AnimatedFielder mate = null;
        float nearest = MateWithin;
        foreach (AnimatedFielder f in AnimatedFielder.All)
        {
            if (f == null || f == fielder || !f.Available)
                continue;
            float d = Vector3.Distance(f.Position, fielder.transform.position);
            if (d < nearest) { mate = f; nearest = d; }
        }
        if (mate == null || field == null || Over(ball))
            return false;
        Debug.Log($"[CatchJudge] {fielderName} flicks it back to {mate.Name}, {nearest:F0} m away");
        fielder.FlickBack();
        fielder = null;
        Vector3 to = mate.Position - ball;
        Rigidbody rb = inst.theBallRigidBody;
        rb.position = ball;
        rb.isKinematic = false;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.linearVelocity = new Vector3(to.x / FlickTime, (to.y + 1.2f) / FlickTime + 0.5f * -Physics.gravity.y * FlickTime, to.z / FlickTime);
        field.LooseAgain();
        return true;
    }

    private static float Out(Vector3 p) => new Vector2(p.x, p.z).magnitude;

    private bool OverTheRope()
    {
        if (Over(fielder.transform.position))
            return true;
        foreach (Transform part in parts)
            if (part != null && Over(part.position))
                return true;
        return false;
    }

    private static bool Over(Vector3 p) => new Vector2(p.x, p.z).magnitude > Boundary;
}
