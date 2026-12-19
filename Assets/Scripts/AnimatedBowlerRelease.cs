using UnityEngine;

/// <summary>
/// The release point is the bowling hand as the player sees it on the release frame.
///
/// The ReleaseBall animation event runs inside the Animator's update, before that frame's pose is
/// on the bones (the order AnimatedBowlerWide also works around), so the hand it reads is last
/// frame's. Measured 2026-12-19 in the Nets: on the release frame the ball started 0.12-0.23 m
/// behind and above the hand drawn that frame, for every action, the game's own included
/// (Bumrah 0.12, Lyon 0.21, Starc 0.23, the stock action 0.12). The faster the arm, the further.
///
/// ReleaseBall still reads the hand, so a release point exists even if this never runs. LateUpdate
/// then replaces it with the posed hand, after WidenArm and FollowArm, and puts the ball on it for
/// this last frame. Main delivers the ball from it on the next Update (MainStates.DeliverBall).
/// </summary>
public partial class AnimatedBowler
{
    /// Set by ReleaseBall. That frame's LateUpdate takes the release point from the posed hand.
    private bool releasing;

    private void TakeRelease(Main inst)
    {
        if (!releasing)
            return;
        releasing = false;
        if (hand == null)
            return;
        ReleasePosition = hand.transform.position;
        HasReleasePosition = true;
        if (inst == null || inst.theBall == null)
            return;
        // As HoldBall: move the rigidbody as well, or interpolation puts the Transform back.
        Rigidbody rb = inst.theBallRigidBody;
        if (rb != null)
            rb.position = ReleasePosition;
        inst.theBall.transform.position = ReleasePosition;
    }
}
