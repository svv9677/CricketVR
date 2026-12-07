using UnityEngine;

/// <summary>
/// The bowling arm after the ball has gone, for a clip that asks for it (sidecar <c>follow_arm</c>;
/// HandAnderson, 2026-12-07: "after the release point his arm twitches inward and then down - much
/// smoother and much more linear"). Measured: the clip took the hand down across him, stopped, and
/// the blend into the follow-through clip swung it back out to the side and behind him before it
/// came forward again. Instead, from just after the release the arm goes down one arc, from
/// wherever it is to beside the opposite thigh, slowing into it; it rests there and is then handed
/// back to the animation. Set over the Animator's pose each frame, like AnimatedBowlerWide.
/// </summary>
public partial class AnimatedBowler
{
    /// The clip's normalized time it takes over at (release 0.833 on HandAnderson).
    private const float FollowFrom = 0.86f;
    /// The sweep, the rest at the bottom, and the hand back to the animation (s).
    public const float FollowSweep = 0.24f, FollowRest = 0.9f, FollowBack = 0.45f;
    /// Where it ends, in his own frame for a right arm: down, a little forward and across.
    private static readonly Vector3 FollowEnd = new Vector3(-0.15f, -0.96f, 0.22f);
    private const float FollowBend = 18f;

    private float followAt = -1f;
    private bool followDone;
    private Vector3 followStart;

    /// 0 to 1 along the arc: fast off the release (the arm is at its quickest), slowing to a stop.
    public static float FollowAlong(float seconds)
    {
        float s = 1f - Mathf.Clamp01(seconds / FollowSweep);
        return 1f - s * s;
    }

    /// How much of the arm is this, against the animation's.
    public static float FollowShare(float seconds) =>
        1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(FollowSweep + FollowRest, FollowSweep + FollowRest + FollowBack, seconds));

    private void FollowArm(float dt)
    {
        if (animator == null || !animator.isHuman || Fielding)
        {
            followAt = -1f;
            return;
        }
        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        bool wanted = false;
        foreach (MocapDelivery.Delivery d in MocapDelivery.Captured)
            wanted |= d.followArm && now.IsName(d.state);
        if (!wanted && followAt < 0f)
        {
            followDone = false;      // ready for the next ball
            return;
        }
        Transform upper = animator.GetBoneTransform(LeftArm ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
        Transform fore = animator.GetBoneTransform(LeftArm ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
        Transform end = animator.GetBoneTransform(LeftArm ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        if (followAt < 0f)
        {
            if (followDone || now.normalizedTime < FollowFrom || now.normalizedTime > 1.2f)
            {
                if (now.normalizedTime < FollowFrom)
                    followDone = false;
                return;
            }
            followAt = 0f;
            followStart = transform.InverseTransformDirection(fore.position - upper.position).normalized;
        }
        else
        {
            followAt += dt;
        }

        float share = FollowShare(followAt);
        if (share <= 0f)
        {
            followAt = -1f;
            followDone = true;
            return;
        }
        Vector3 finish = FollowEnd.normalized;
        if (LeftArm)
            finish.x = -finish.x;
        float along = FollowAlong(followAt);
        Vector3 path = transform.TransformDirection(Vector3.Slerp(followStart, finish, along));
        Aim(upper, fore.position - upper.position, path, share);
        // The elbow eases from straight to a relaxed bend, the forearm leading forward.
        Vector3 forearm = Vector3.RotateTowards(path, transform.forward, FollowBend * Mathf.Deg2Rad * along, 0f);
        Aim(fore, end.position - fore.position, forearm, share);
    }

    private static void Aim(Transform bone, Vector3 from, Vector3 to, float share) =>
        bone.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(from, to), share) * bone.rotation;
}
