using UnityEngine;

/// <summary>
/// Round the wicket: from the other side of the stumps, on a nearly straight run (2026-12-07: "run
/// in a bit straighter instead of such an angle"). It was the over-the-wicket mark moved 1.55 m
/// across: a right-armer set off on the over side and cut across behind the stumps, through the
/// umpire and the non-striker's spot, and a left-armer never left the over side at all.
///
/// Now his mark is on the side he bowls from (right-arm -z, left-arm +z), RoundAngle wide of the
/// line to where he lets go, RoundReleaseZ from the middle: clear of the stumps and the umpire
/// inside, the back foot inside the return crease (1.32) outside. How far down the pitch he starts
/// is the over-the-wicket mark's, so his front foot lands where it did. A right-armer's clips drift
/// across as they run (RunAngle), so his whole run is turned by the difference and every stride
/// stays the clip's own; a left-armer is steered along the line as he always is.
/// </summary>
public partial class AnimatedBowler
{
    /// How far from the line of the stumps his root is as he lets go, round the wicket (m): nearer
    /// for Steyn's action, whose back foot lands 0.6 m outside his root.
    public static float RoundReleaseZ(int action, bool captured) =>
        action == SpinAction ? 0.95f : !captured && action == MocapDelivery.PaceAction ? 0.63f : 0.76f;
    private const int SpinAction = 3;
    /// Following through, he comes no nearer the line of the stumps than this (m): the clips, made
    /// for over the wicket, carried a left-armer across onto the pitch.
    public const float FollowKeep = 0.6f;
    private const float FollowTurnRate = 240f;
    /// The run-up's angle to the pitch, closing on the stumps (degrees).
    public const float RoundAngle = 1.5f;

    /// The way a right-armer's running strides drift (degrees, negative to his right; measured in
    /// play 2026-12-07): Steyn, Bumrah, Lyon, and a captured clip's. This is turned out of his run.
    public static float RunAngle(int action, bool captured) =>
        captured ? -5.5f : action == MocapDelivery.PaceAction ? -4.85f : action == MocapDelivery.MediumAction ? -7f : -6.2f;

    /// How far his delivery stride then carries him across, outward round the wicket (m, whatever
    /// the length of the run): Lyon pivots half a metre.
    public static float Pivot(int action, bool captured) =>
        captured ? -0.2f : action == MocapDelivery.PaceAction ? 0.12f : action == MocapDelivery.MediumAction ? 0.2f : 0.48f;

    /// +1 (+z) for a left-armer round the wicket, -1 for a right-armer.
    private static float RoundSide(bool leftArm) => leftArm ? 1f : -1f;

    /// A left-arm medium-pacer lets go this much nearer: his arm is on the far side from the
    /// stumps, and the ball left from 1.1 m out (2026-12-07: "far too wide").
    public const float LeftMediumIn = 0.13f;

    private static float RoundZ(bool leftArm, int action, bool captured) =>
        RoundReleaseZ(action, captured) - (leftArm && action == MocapDelivery.MediumAction ? LeftMediumIn : 0f);

    public static Vector3 RoundEnd(bool leftArm, int action, bool captured) =>
        new Vector3(RunUpEndX, 0f, RoundSide(leftArm) * RoundZ(leftArm, action, captured));

    /// The over-the-wicket mark (its distance back) moved to the round-the-wicket line.
    public static AFInfo RoundMark(AFInfo over, bool leftArm, bool captured)
    {
        if (over == null)
            return null;
        float side = RoundSide(leftArm), run = RunUpEndX - over.startPos.x;
        AFInfo m = over.ShiftedCopy(Vector3.zero);
        float zRel = RoundZ(leftArm, over.myIndex, captured);
        if (leftArm)
        {
            m.startPos.z = side * (zRel + run * Mathf.Tan(RoundAngle * Mathf.Deg2Rad));
            // Straighter than over the wicket, the same strides carry him a little further.
            m.startPos.x -= 0.06f;
            return m;
        }
        float running = RunAngle(over.myIndex, captured);
        // Yaw 90 is down the pitch; less than that turns him toward +z.
        m.startRot.y = 90f - (RoundAngle - running);
        // Lyon's pivot takes a right-armer past the stumps: wider, with room for his back foot.
        if (over.myIndex == SpinAction)
            zRel += 0.2f;
        // Running at RoundAngle toward +z, then the delivery stride's own step back out.
        m.startPos.z = side * zRel - run * Mathf.Tan(RoundAngle * Mathf.Deg2Rad) + Pivot(over.myIndex, captured);
        // Steyn's and Lyon's heels came down 6-9 cm further over the line than over the wicket.
        if (!captured && over.myIndex != MocapDelivery.MediumAction)
            m.startPos.x -= 0.06f;
        // Straighter, the same strides carry him further down the pitch: start that much further back.
        m.startPos.x -= run * (Mathf.Cos(RoundAngle * Mathf.Deg2Rad) / Mathf.Cos(running * Mathf.Deg2Rad) - 1f);
        return m;
    }

    /// After the release, round the wicket: once as near the middle as he may come, a step that
    /// would take him nearer turns him (body and step together, so no foot slides) down the pitch.
    private void KeepOffTheLine(ref Vector3 step)
    {
        float side = RoundSide(LeftArm);
        if (!RoundTheWicket || animator.GetInteger("Action") == -1 || side * (transform.position.z + step.z) >= FollowKeep)
            return;
        var flat = new Vector3(step.x, 0f, step.z);
        if (side * flat.z >= 0f || flat.sqrMagnitude < 1e-10f)
            return;
        var along = new Vector3(flat.x < 0f ? -1f : 1f, 0f, 0f);
        float most = FollowTurnRate * Time.deltaTime;
        Quaternion bend = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(flat, along, Vector3.up), -most, most), Vector3.up);
        step = bend * step;
        transform.rotation = bend * transform.rotation;
    }
}
