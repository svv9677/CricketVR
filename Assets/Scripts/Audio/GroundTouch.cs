/// <summary>
/// When the bat on the ground is a knock to hear and feel (BatPose.CheckGroundTap). Pure, so it can
/// be tested.
///
/// Two kinds: touching down, however softly; and, while it rests there, the hand pushing on into
/// the ground - the bat stops at the surface, so the controller goes on without it, and in a real
/// hand that is force building up. Each further PushStep of push is felt once. Resting still, or
/// trembling, is silent: it lets go only once clearly lifted (Release).
/// </summary>
public struct GroundTouch
{
    /// Within this of the ground (m) is touching; once down it takes Release to count as lifted.
    public const float Band = 0.01f, Release = 0.025f;
    /// Further push (m) that is felt again, and the least time between two knocks (s).
    public const float PushStep = 0.05f, Gap = 0.12f;

    private bool down;
    private float felt, next;

    /// `gap` is the bat's lowest point over the ground before it is stopped there (negative: the
    /// hand holds it that far into the ground). True when this frame is a knock.
    public bool Step(float gap, float time)
    {
        float depth = gap < 0f ? -gap : 0f;
        if (gap >= (down ? Release : Band))
        {
            down = false;
            return false;
        }
        bool knock = (!down || depth > felt + PushStep) && time >= next;
        if (knock)
        {
            down = true;
            felt = depth;
            next = time + Gap;
        }
        else if (down && depth < felt - PushStep)
        {
            felt = depth;    // eased off: pushing back in is felt again
        }
        return knock;
    }
}
