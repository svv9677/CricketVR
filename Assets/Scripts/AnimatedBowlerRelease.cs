using UnityEngine;

/// <summary>
/// The release point is where the ball is held (the holder, `hand`, at its grip's centre: BowlerGrip)
/// on the hand as posed on the release frame, not as it was a frame before.
///
/// The ReleaseBall animation event runs inside the Animator's update, before that frame's pose is on
/// the bones (the order AnimatedBowlerWide also works around), so the hand it reads is last frame's.
/// Measured 2026-12-19 in the Nets: the ball started 0.13-0.26 m behind the hand drawn that frame at
/// about 230 fps, and 0.73 m behind on a 50 ms frame, for every action, the game's own included.
///
/// When DeliverBall runs depends on the Animator's update mode:
///   Normal (the match scene): the event fires after Update, so DeliverBall runs on the next frame.
///     This frame's LateUpdate takes the release point from the posed holder and puts the ball on it.
///   AnimatePhysics (the Nets scene sets it on the bowler): the event fires in the fixed step,
///     before Update, so DeliverBall runs this same frame, before any LateUpdate. It calls
///     SettleRelease first, which takes the release point from the holder as posed now.
/// Either way the flight is solved from the point the ball leaves from. TakeRelease only moves the
/// ball while it is still being carried (InGame_DeliverBall, kinematic): never once it is live.
/// </summary>
public partial class AnimatedBowler
{
    /// Set by ReleaseBall, cleared once the release point has been taken from the posed holder.
    private bool releasing;

    /// MainStates.DeliverBall, before it reads ReleasePosition: the release point from the holder as
    /// posed now, if this frame's LateUpdate has not taken it yet.
    public void SettleRelease()
    {
        if (!releasing)
            return;
        releasing = false;
        if (hand == null)
            return;
        ReleasePosition = hand.transform.position;
        HasReleasePosition = true;
    }

    /// LateUpdate, after WidenArm and FollowArm: on a release frame whose ball is still carried, the
    /// release point from the posed holder, and the ball put on it for this last frame.
    private void TakeRelease(Main inst)
    {
        if (!releasing)
            return;
        releasing = false;
        if (hand == null || inst == null || inst.theBall == null || inst.gameState != eGameState.InGame_DeliverBall)
            return;
        // As HoldBall: move the rigidbody as well, or interpolation puts the Transform back. And never
        // a live ball (DeliverBall makes it dynamic and solves its flight from ReleasePosition).
        Rigidbody rb = inst.theBallRigidBody;
        if (rb != null && !rb.isKinematic)
            return;
        ReleasePosition = hand.transform.position;
        HasReleasePosition = true;
        if (rb != null)
            rb.position = ReleasePosition;
        inst.theBall.transform.position = ReleasePosition;
    }
}
