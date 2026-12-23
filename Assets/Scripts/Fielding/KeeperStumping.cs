using UnityEngine;

/// <summary>
/// The keeper's stumping: up to the stumps with the ball in his gloves and the batter out of his
/// ground, he takes the bails off. The delivery stays live until he does, so a batter who gets his
/// foot or his bat back first is in (CreaseRules).
/// </summary>
public partial class KeeperCatcher
{
    /// From the take to the bails coming off, seconds; and how near the stumps he must be keeping.
    private const float StumpingTime = 0.35f, UpToStumps = 2f;
    /// Not off a ball that took him this far across: his gloves would not reach back to the stumps.
    private const float StumpingShuffle = 0.7f;
    /// Off a wide he goes further for it and brings it back, which takes him longer (s for each metre more).
    private const float WideShuffle = 1.4f, BackTime = 0.35f;
    /// Bails: their height, and how they are flicked (toward the batter).
    private const float BailHeight = 0.74f;

    /// He steps in to the stumps this far (his arms alone stop 0.3 m short), and back out slower.
    private const float StepIn = 0.4f, StepInSpeed = 1.6f, StepOutSpeed = 0.9f;

    private float stumpingAt = -1f, steppedIn;

    /// He has just taken a delivery: go for the stumps if it is on.
    private bool BeginStumping()
    {
        float across = Mathf.Abs(shuffleX);
        if (away || diving || jumping || across > (Main.Instance.theBallScript.wide ? WideShuffle : StumpingShuffle) || !MayStump())
            return false;
        stumpingAt = Time.time + StumpingTime + BackTime * Mathf.Max(0f, across - StumpingShuffle);
        stumpingTakes = stumpingAt - Time.time;
        return true;
    }

    private float stumpingTakes = StumpingTime;

    /// He is keeping up to the stumps, and the batter is out of his ground.
    private bool MayStump() =>
        !NoBalls.Protected && !Striker.IsPartner && Dismissals.Pending == eHowOut.None &&
        Mathf.Abs(transform.position.x - BallDelivery.BatsmanStumpsX) <= UpToStumps && !BatterIn();

    /// A wide has just been called: is a stumping on, so that it stays live until he has it?
    public static bool StumpingOn()
    {
        Main inst = Main.Instance;
        KeeperCatcher k = inst.theKeeper != null ? inst.theKeeper.GetComponentInChildren<KeeperCatcher>() : null;
        return k != null && !k.away && !k.diving && k.hasIntercept && k.MayStump() &&
               Mathf.Abs(k.FootworkGoal(k.transform.InverseTransformPoint(k.intercept).x)) <= WideShuffle;
    }

    /// Where his feet go while he has it: back to within reach of the stumps if he is taking the bails off.
    private float HoldingGoal() =>
        stumpingAt >= 0f ? Mathf.Clamp(shuffleX, -StumpingShuffle, StumpingShuffle) : shuffleX;

    private static bool BatterIn()
    {
        Camera eye = Camera.main;
        if (eye == null)
            return true;
        Vector3 head = eye.transform.position;
        return CreaseRules.InGround(head.x, BatToe(Main.Instance.theBatScript), BallFlight.GroundY(head));
    }

    /// The lowest corner of the bat as it is held: the end it is grounded with.
    private static Vector3 BatToe(Bat bat)
    {
        BoxCollider box = bat != null ? bat.batCollider : null;
        if (box == null)
            return Vector3.positiveInfinity;
        Vector3 half = (bat.originalSize.sqrMagnitude > 0f ? bat.originalSize : box.size) * 0.5f, lowest = Vector3.positiveInfinity;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = box.center + new Vector3((i & 1) == 0 ? -half.x : half.x, (i & 2) == 0 ? -half.y : half.y, (i & 4) == 0 ? -half.z : half.z);
            Vector3 p = box.transform.TransformPoint(corner);
            if (p.y < lowest.y)
                lowest = p;
        }
        return lowest;
    }

    /// How far in front of his line he is, in his own space (forward).
    private float StumpingStep(float dt)
    {
        bool going = stumpingAt >= 0f;
        steppedIn = Mathf.MoveTowards(steppedIn, going ? StepIn / transform.lossyScale.z : 0f, (going ? StepInSpeed : StepOutSpeed) * dt);
        return steppedIn;
    }

    /// Gloves from the take to the bails, over the hold's own pose.
    private void ReachForStumps()
    {
        if (stumpingAt < 0f)
            return;
        float t = Mathf.Clamp01(1f - (stumpingAt - Time.time) / stumpingTakes);
        body.handTarget = Vector3.Lerp(contact, new Vector3(BallDelivery.BatsmanStumpsX + 0.05f, BailHeight, 0f), Mathf.SmoothStep(0f, 1f, t));
        body.weight = 1f;
        body.leftHandShare = 1f;
        body.quickness = 2.5f;
    }

    /// The bails come off: out if he is still out of his ground.
    private void UpdateStumping()
    {
        if (stumpingAt < 0f || Time.time < stumpingAt)
            return;
        stumpingAt = -1f;
        Main inst = Main.Instance;
        if (!holding || inst.gameState != eGameState.InGame_DeliverBallLoop)
            return;
        bool isOut = !BatterIn() && Dismissals.Give(eHowOut.Stumped);
        if (isOut)
            inst.currentFielderName = name;
        Debug.Log($"[Stumping] {(isOut ? "out" : "back in time")}");
        void End()
        {
            if (inst.gameState == eGameState.InGame_DeliverBallLoop)
                inst.gameState = eGameState.InGame_BallMissed;
        }
        if (NoBalls.Protected)
            End();
        else
            Appeal.UpToThird(isOut, "Back in time", ReviewShot.AtCrease(true, Time.time, -EndPose.NonStrikerSide), End);
        foreach (Bail bail in FindObjectsByType<Bail>(FindObjectsSortMode.None))
            if (bail.transform.position.x > 0f)
                bail.TakeOff(new Vector3(-0.3f, 0.6f, Random.Range(-0.2f, 0.2f)));
    }
}
