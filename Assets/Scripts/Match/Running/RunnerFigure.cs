using UnityEngine;

/// <summary>
/// A batter seen from outside: running between the wickets with his bat in his right hand, or
/// standing at his end. The prefab Prefabs/Scene/Runner (RunningBuilder), padded up like the career's
/// partner. RunView puts him where RunPlay's rules have him. No colliders: nothing of his touches
/// the ball.
/// </summary>
public class RunnerFigure : MonoBehaviour
{
    /// The run clip's speed at human scale 1 (m/s, measured): his strides match his speed.
    private const float RunClipSpeed = 3.41f, RunsAbove = 0.8f, TurnRate = 540f;
    /// How the bat hangs from his hand: down and a little forward standing, more forward running.
    private const float StandLean = 12f, RunLean = 48f, LeanRate = 180f;
    /// Reaching for the crease: himself down over the bat, and its toe along the ground in front of him.
    private const float SlidePitch = 50f, SlideRate = 320f, ToeHeight = 0.03f;

    [SerializeField] private Animator animator;
    [SerializeField] private Transform bat;
    [SerializeField] private PartnerKit kit;
    [SerializeField] private Renderer[] renderers = new Renderer[0];

    private Transform hand, head;
    private BatGrip grip;
    private float lean = StandLean;
    private float pitch;
    private Quaternion heading = Quaternion.identity;
    private bool running, fitted;

    public Transform Bat => bat;
    /// Where his eyes are.
    public Vector3 Eyes => head != null ? head.position + Vector3.up * 0.1f + transform.forward * 0.08f : transform.position + Vector3.up * 1.65f;

    private void Awake()
    {
        hand = animator.GetBoneTransform(HumanBodyBones.RightHand);
        head = animator.GetBoneTransform(HumanBodyBones.Head);
    }

    /// His team's colours, when it is a real one (TeamKits), or else one of the kits he has.
    public void Dress(int kitIndex)
    {
        if (!TeamKits.DressBatter(kit))
            kit.Apply(kitIndex);
    }

    /// Whoever he is just now, in his own skin tone: the career player's as chosen, anyone else's by name.
    public void Be(Batsman who)
    {
        if (who == null)
            return;
        CareerProfile p = CareerMatchSession.Active && who.IsHuman ? CareerSaves.Current : null;
        if (p != null && p.look != null)
            SkinTones.Wear(transform, p.look.skin);
        else
            SkinTones.Wear(transform, who.Name);
    }

    /// The game bat's size and grip, once it is there to measure.
    private void Fit()
    {
        Main main = Main.Instance;
        MeshFilter source = main != null && main.theBat != null ? main.theBat.GetComponent<MeshFilter>() : null;
        if (source == null || source.sharedMesh == null)
            return;
        grip = PartnerStance.GripFrom(source.GetComponent<BatGeometry>(), source.sharedMesh, bat.lossyScale.x);
        fitted = true;
    }

    public bool Shown { get; private set; } = true;

    public void Show(bool shown)
    {
        Shown = shown;
        foreach (Renderer r in renderers)
            if (r != null && r.enabled != shown)
                r.enabled = shown;
    }

    /// Straight there, stood still.
    public void Stand(Vector3 at, Vector3 facing)
    {
        pitch = 0f;
        heading = Quaternion.LookRotation(facing);
        Move(at, facing, 0f, 0f);
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
    }

    /// Here now, going this way at this speed.
    public void Move(Vector3 at, Vector3 facing, float speed, float dt, bool sliding = false)
    {
        // His arms too while no eye is on him: the bat follows his hand, and a replay sees it.
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        transform.position = at;
        heading = Quaternion.RotateTowards(heading, Quaternion.LookRotation(facing), TurnRate * dt);
        pitch = Mathf.MoveTowards(pitch, sliding ? SlidePitch : 0f, SlideRate * dt);
        transform.rotation = heading * Quaternion.Euler(pitch, 0f, 0f);
        bool run = speed > RunsAbove && !sliding;
        if (run != running)
        {
            running = run;
            animator.SetInteger("Action", run ? 1 : 0);
            animator.CrossFadeInFixedTime(run ? "1 Run" : "0 Idle", 0.2f);
        }
        animator.speed = run ? Mathf.Clamp(speed / (RunClipSpeed * animator.humanScale * transform.lossyScale.y), 0.4f, 2.4f) : 1f;
        lean = Mathf.MoveTowards(lean, sliding ? Grounded() : run ? RunLean : StandLean, (sliding ? 2f : 1f) * LeanRate * dt);
    }

    private float Grounded() => !fitted ? RunLean
        : GroundedLean(hand.position.y - transform.position.y, (grip.topHandLocal - grip.toeLocal).magnitude * grip.scale);

    /// How far from upright a bat held `fist` above the ground hangs with its toe on it (degrees).
    public static float GroundedLean(float fist, float length) =>
        Mathf.Acos(Mathf.Clamp01((fist - ToeHeight) / Mathf.Max(0.1f, length))) * Mathf.Rad2Deg;

    /// After the animation: the bat in his hand.
    private void LateUpdate()
    {
        if (!fitted)
            Fit();
        if (!fitted || hand == null)
            return;
        // The bat's long axis runs from the toe up the handle (PartnerBatterBody.HoldBat): toe forward.
        Vector3 axis = Quaternion.AngleAxis(-lean, transform.right) * Vector3.up;
        Quaternion turn = Quaternion.LookRotation(axis, transform.forward);
        Vector3 fist = hand.position + hand.up * PartnerBatterBody.WristToGrip;
        bat.SetPositionAndRotation(fist - turn * (grip.topHandLocal * grip.scale), turn);
    }
}
