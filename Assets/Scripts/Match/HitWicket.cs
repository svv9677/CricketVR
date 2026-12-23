using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Hit wicket (Law 35), without a scene: did something move into the stumps? The three stumps are one thin
/// box, as wide as they are and as tall.
/// </summary>
public static class HitWicketRules
{
    /// Half the box along the pitch: a stump's own radius (m).
    public const float HalfDepth = 0.02f;
    /// Setting off for a run counts until this long after the ball is hit (s).
    public const float AfterTheShot = 1f;

    /// Moved from `a` to `b` this frame, `radius` thick, it met the stumps at x `stumpsX`. False when it
    /// was already in them: only going into them breaks them.
    public static bool Touches(Vector3 a, Vector3 b, float radius, float stumpsX, float groundY)
    {
        Vector3 half = new Vector3(HalfDepth + radius, BallLedgerMath.StumpHeight * 0.5f, BallLedgerMath.StumpHalfWidth + radius);
        Vector3 middle = new Vector3(stumpsX, groundY + BallLedgerMath.StumpHeight * 0.5f, 0f);
        Vector3 from = a - middle, step = b - a;
        if (Inside(from, half))
            return false;
        float enter = 0f, leave = 1f;
        for (int i = 0; i < 3; i++)
        {
            if (Mathf.Abs(step[i]) < 1e-6f)
            {
                if (Mathf.Abs(from[i]) > half[i])
                    return false;
                continue;
            }
            float t0 = (-half[i] - from[i]) / step[i], t1 = (half[i] - from[i]) / step[i];
            enter = Mathf.Max(enter, Mathf.Min(t0, t1));
            leave = Mathf.Min(leave, Mathf.Max(t0, t1));
        }
        return enter <= leave;
    }

    private static bool Inside(Vector3 p, Vector3 half) =>
        Mathf.Abs(p.x) <= half.x && Mathf.Abs(p.y) <= half.y && Mathf.Abs(p.z) <= half.z;
}

/// <summary>
/// The striker breaking his own wicket with the bat or his legs, playing the ball or setting off from it:
/// the bails come off and he is out. Watched each frame from the bat (Bat.LateUpdate) while the ball is
/// live. The blade is the real one, not the shield's wider one, and his legs are where LegGuard has them.
/// Not in the nets, for a partner, or off a no-ball or free hit.
/// </summary>
public static class HitWicket
{
    private const int Along = 6;
    /// His back leg is this thick there (m).
    private const float Leg = 0.07f;
    /// Further than this in a frame is tracking jumping, not a swing (m).
    private const float Jump = 1f;

    private static readonly Vector3[] before = new Vector3[Along * 2 + 1], now = new Vector3[Along * 2 + 1];
    private static bool have;
    private static float hitAt = -1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Clear()
    {
        have = false;
        hitAt = -1f;
    }

    public static void Watch(Main inst, Bat bat)
    {
        eGameState s = inst.gameState;
        if (s == eGameState.InGame_BallHit)
            hitAt = Time.time;
        bool live = s == eGameState.InGame_DeliverBallLoop ||
                    ((s == eGameState.InGame_BallHit || s == eGameState.InGame_BallHitLoop) && hitAt >= 0f &&
                     Time.time - hitAt < HitWicketRules.AfterTheShot && !Extras.InPlay);
        Camera eye = Camera.main;
        if (!live || eye == null || bat.batCollider == null || RunView.Away || Bat.ContactSuspended || Striker.IsPartner ||
            NoBalls.Protected || Appeal.Deciding || Dismissals.Pending != eHowOut.None ||
            SceneManager.GetActiveScene().name == NetsSession.NetsScene)
        {
            have = false;
            return;
        }
        Vector3 head = eye.transform.position;
        float ground = BallFlight.GroundY(head);
        Where(inst, bat, head, ground);
        bool hit = false;
        if (have)
            for (int i = 0; i < now.Length && !hit; i++)
                hit = (now[i] - before[i]).sqrMagnitude < Jump * Jump &&
                      HitWicketRules.Touches(before[i], now[i], i == now.Length - 1 ? Leg : 0f, BallDelivery.BatsmanStumpsX, ground);
        System.Array.Copy(now, before, now.Length);
        have = true;
        if (hit && Dismissals.Give(eHowOut.HitWicket))
            Broken(inst, bat);
    }

    /// Points down both edges of the blade, and his back leg at the height of the stumps' middle.
    private static void Where(Main inst, Bat bat, Vector3 head, float ground)
    {
        Transform t = bat.batCollider.transform;
        Vector3 size = bat.originalSize.sqrMagnitude > 0f ? bat.originalSize : bat.batCollider.size, c = bat.batCollider.center;
        // Its longest side is the blade's length, the next its width.
        int length = size.x > size.y && size.x > size.z ? 0 : size.y > size.z ? 1 : 2;
        int a = (length + 1) % 3, b = (length + 2) % 3, width = size[a] > size[b] ? a : b;
        for (int i = 0; i < Along; i++)
            for (int side = 0; side < 2; side++)
            {
                Vector3 p = c;
                p[length] += size[length] * (i / (Along - 1f) - 0.5f);
                p[width] += size[width] * (side - 0.5f);
                now[i * 2 + side] = t.TransformPoint(p);
            }
        bool left = inst.BattingStyle == eBattingStyle.LeftHanded;
        now[now.Length - 1] = new Vector3(head.x + LegGuard.HalfStance, ground + BallLedgerMath.StumpHeight * 0.5f,
                                          head.z + (left ? LegGuard.ToesToShins : -LegGuard.ToesToShins));
    }

    private static void Broken(Main inst, Bat bat)
    {
        Debug.Log("[HitWicket] he has broken his own wicket");
        have = false;
        foreach (Bail bail in Object.FindObjectsByType<Bail>(FindObjectsSortMode.None))
            if (bail.transform.position.x > 0f)
                bail.TakeOff(new Vector3(0.3f, 0.5f, Random.Range(-0.2f, 0.2f)));
        inst.resetDelay = Main.NextBallDelay;
        inst.gameState = eGameState.InGame_BallMissed;
    }
}
