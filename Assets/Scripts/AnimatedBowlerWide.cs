using UnityEngine;

/// <summary>
/// A clip's bowling arm held a little wider of the head at the top of its swing (its sidecar's
/// <c>arm_out_deg</c>; HandAnderson, 2026-12-07: "too straight, too close to the head - a high
/// three-quarter arm"). The upper arm is turned outward over the Animator's pose, eased in before
/// the release and out after it, so the clip, its timing and its ReleaseBall event are untouched.
/// ReleaseBall applies it before reading the hand (that event runs before the frame's pose is on the
/// bones, so this does not carry into what is drawn), and LateUpdate applies it to every frame. It
/// used to skip LateUpdate after the event: the release frame was drawn without it, the arm jumping
/// 13 degrees toward the head and back.
/// A left-armer's mirrored arm turns the other way by itself: "out" is read from his shoulders.
/// </summary>
public partial class AnimatedBowler
{
    /// The turn's share by the clip's normalized time: in by ArmFull, held past the release
    /// (0.833 on HandAnderson), gone by ArmGone (inside the blend to the follow-through).
    private const float ArmFrom = 0.45f, ArmFull = 0.8f, ArmHeld = 0.9f, ArmGone = 1.3f;

    public static float ArmOutShare(float t) =>
        t < ArmHeld ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(ArmFrom, ArmFull, t))
                    : Mathf.SmoothStep(1f, 0f, Mathf.InverseLerp(ArmHeld, ArmGone, t));

    /// Over the Animator's pose: once a frame, and once from ReleaseBall for the release point.
    private void WidenArm()
    {
        if (animator == null || !animator.isHuman || Fielding)
            return;
        float degrees = 0f;
        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
            if (d.armOutDegrees != 0f && now.IsName(d.state))
                degrees = d.armOutDegrees * ArmOutShare(now.normalizedTime);
        if (degrees == 0f)
            return;
        Transform upper = animator.GetBoneTransform(LeftArm ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        Transform other = animator.GetBoneTransform(LeftArm ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
        Transform end = animator.GetBoneTransform(LeftArm ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        Vector3 arm = (end.position - upper.position).normalized;
        Vector3 outward = (upper.position - other.position).normalized;
        // Only while the arm is up: low, "outward" is not away from his head.
        float up = Mathf.Clamp01(arm.y * 2f);
        upper.rotation = Quaternion.AngleAxis(degrees * up, Vector3.Cross(arm, outward).normalized) * upper.rotation;
    }
}
