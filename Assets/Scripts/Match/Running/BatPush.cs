using UnityEngine;

/// <summary>
/// A hand pushed out from the body: how the player runs his bat in (RunPlay). Read in the tracking
/// space, so the view being moved about does not count. Either hand will do.
/// </summary>
public class BatPush
{
    /// Out from the head by this much more (m) than it was within the last Within seconds.
    public const float Far = 0.2f, Within = 0.3f;

    private readonly Hand left = new Hand(), right = new Hand();

    /// Once per frame.
    public bool Pushed(float now)
    {
        if (!XRInput.TryGetHead(out Vector3 head))
            return false;
        bool l = XRInput.TryGetHand(true, out Vector3 a) && left.Pushed(Out(head, a), now);
        bool r = XRInput.TryGetHand(false, out Vector3 b) && right.Pushed(Out(head, b), now);
        return l || r;
    }

    private static float Out(Vector3 head, Vector3 hand) => new Vector2(hand.x - head.x, hand.z - head.z).magnitude;

    /// One hand: how far out it is, against the nearest in it has just been.
    public class Hand
    {
        private float nearest = float.MaxValue, nearestAt = -1f;

        public bool Pushed(float reach, float now)
        {
            if (reach <= nearest || now - nearestAt > Within)
            {
                nearest = reach;
                nearestAt = now;
                return false;
            }
            if (reach - nearest < Far)
                return false;
            nearest = reach;   // the next push starts from here
            nearestAt = now;
            return true;
        }
    }
}
