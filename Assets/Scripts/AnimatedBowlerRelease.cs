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
/// When the release fires depends on the Animator's update mode: after Update in Normal (the match
/// scene), in the fixed step before Update in AnimatePhysics (the Nets scene sets it on the bowler).
/// Either way this frame's LateUpdate takes the release point from the holder once BowlerGrip has
/// turned the wrist and WidenArm and FollowArm have run, and puts the still-carried ball on it;
/// DeliverBall waits for that (ReleasingThisFrame) and solves the flight from it on the next
/// frame. An earlier version took the point in DeliverBall in the Nets, before the grip's wrist turn
/// (up to 130 degrees for a googly: BowlerGrips), and before that moved the live ball after its
/// flight was solved (2026-12-19 reviews). SettleRelease is the fallback if that LateUpdate never
/// ran. TakeRelease only moves a ball that is still carried (InGame_DeliverBall, kinematic).
/// </summary>
public partial class AnimatedBowler
{
    /// Set by ReleaseBall; cleared by the release frame's LateUpdate (which takes the release point
    /// from the posed holder whenever the game is still delivering), or by SettleRelease.
    private bool releasing;
    private int releasingFrame = -1;

    /// The release fired this frame and its LateUpdate has not yet taken the release point.
    public bool ReleasingThisFrame => releasing && releasingFrame == Time.frameCount;

    /// MainStates.DeliverBall, before it reads ReleasePosition: the release point from the holder as
    /// posed now, if the release frame's LateUpdate never took it (a fallback; see the summary).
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
        ReleasePosition = hand.transform.position;
        HasReleasePosition = true;
        // As HoldBall: move the rigidbody as well, or interpolation puts the Transform back. And never
        // a live ball (DeliverBall makes it dynamic and solves its flight from ReleasePosition).
        Rigidbody rb = inst.theBallRigidBody;
        if (rb != null && !rb.isKinematic)
            return;
        if (rb != null)
            rb.position = ReleasePosition;
        inst.theBall.transform.position = ReleasePosition;
    }
}
