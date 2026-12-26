using UnityEngine;

/// <summary>
/// The bowler's arm, ball by ball (BowlerArm: the player's setting, the bowler's own, the nets' spell). A left-armer is the world mirror image of a
/// right-armer across the pitch's centre line: his mark on the other side of the stumps, his
/// action the humanoid's own mirror (the controller's Mirror bool on every state), the ball in his
/// real left hand (BowlerGrip binds it), his right foot over the line (FrontFoot), and his run-up
/// along the mirror of a right-armer's line.
///
/// Why not a negative scale (2026-11-06, both tried): flipping the bowler's own X scale, or putting
/// him under a reflection, renders the skinned mesh inside out on this pipeline - the far side's
/// inner faces, or the right faces lit from inside: "the hands and legs are not flipped, or
/// somewhat weird". The humanoid mirror draws a real body.
///
/// Its catch is the run-up: the mirrored clip's root motion turns him the wrong way and carries
/// him further (traced: yaw about 105 deg against a right-armer's 98, out to z -5.6, and 13% more
/// ground). So until he lets go he is steered (OnAnimatorMove): toward the mirror of where a
/// right-armer from the same mark lets go (RunUpEnd), on the clip's own strides from a mark set back
/// for the extra ground (MirrorMark), turning smoothly onto his line.
/// After the release the clip moves him, its turns mirrored.
/// </summary>
public partial class AnimatedBowler
{
    /// The bowling controller's bool that mirrors every state (BowlerMirrorSetup puts it there).
    public const string MirrorParam = "Mirror";

    /// He bowls left-arm this ball.
    public bool LeftArm { get; private set; }
    /// Local pass-and-play: bowl round the wicket (AnimatedBowlerRound).
    public bool RoundTheWicket { get; set; }

    private AFInfo baseBowlerInfo;
    /// The nets: this spell's arm, swapped each time a pace bowler comes on (BowlerArm).
    private bool spellLeft;
    private int lastBowlerIndex = -1;

    /// A bowler has come on (HUD.SetBowler, through UpdateInfo): in the nets a new pace spell is
    /// the other arm from the last, so Change bowler brings on a left-armer every other time.
    private void BowlerCameOn(int index)
    {
        bool changed = lastBowlerIndex >= 0 && index != lastBowlerIndex;
        lastBowlerIndex = index;
        Bowler b = HUD.Instance != null && HUD.Instance.Bowlers != null && index >= 0 && index < HUD.Instance.Bowlers.Count
            ? HUD.Instance.Bowlers[index] : null;
        if (changed && b != null)
            spellLeft = !spellLeft;
        // The non-striker's side for this bowler (EndPose): away from his run-up.
        if (b != null)
            EndPose.SetBowlerArm(WillBowlLeftArm(b));
    }
    /// The bowler on has been renamed (a career's roster): his arm decided again before the first
    /// ball, so the non-striker (EndPose) is on the right side of the stumps from the start, and
    /// the next-ball card names the right arm.
    public void RefreshArm(Bowler b)
    {
        if (b != null)
            EndPose.SetBowlerArm(WillBowlLeftArm(b));
    }

    /// This ball's step out from the stumps (MocapDelivery.Wider), signed z.
    private float creaseShift;
    /// Where on the crease this ball is bowled from, against his usual spot (m, + further out).
    private float creaseJitter;
    private bool roundCaptured;
    /// This ball is a full-length action (MocapDelivery.FullMark): its own run-up, not steered.
    private bool fullAction;
    private int fullStateHash;
    /// Round the wicket, how far a full action sets off turned (degrees, + to his right), how much of
    /// it is left, and the release's place in the clip (MocapDelivery.Bend).
    private float bendTurn, bent, bendRelease;
    private Transform rightHand, leftHand;
    private Vector3 handLocal;

    /// Right before the run-up: this ball's arm - the bowler's own in a match, drawn per ball in
    /// the nets - and his mark, action and hand to go with it.
    private void ChooseArm()
    {
        // No bowler lands on the same spot twice: a little wider or closer each ball.
        creaseJitter = UnityEngine.Random.Range(-CreaseVary, CreaseVary);
        // Open nets: over, round, or either, as the player set it (OpenNets.Wicket).
        if (OpenNets.Active)
            RoundTheWicket = OpenNets.RoundNext(() => UnityEngine.Random.value);
        // A career's sides are its own: the player's choice is for quick play and the free nets.
        SetArm(WillBowlLeftArm(HUD.Instance != null ? HUD.Instance.CurrentBowler : null));
    }

    /// The arm he will bowl his next ball with, without choosing it (the next-ball card's "left-arm
    /// over"): what ChooseArm will decide, for the bowler on now.
    public bool WillBowlLeftArm(Bowler b)
    {
        if (b == null)
            return false;
        bool nets = gameObject.scene.name == NetsSession.NetsScene;
        // The player's choice is for the free nets; a match's sides (quick play or a career) are
        // their own, half left-arm.
        bool career = CareerMatchSession.Active || NetsSession.Career || !nets;
        BowlerArm.eSetting setting = career ? BowlerArm.eSetting.Both : BowlerArm.Setting;
        HUD hud = HUD.Instance;
        int index = hud != null && hud.Bowlers != null ? hud.Bowlers.IndexOf(b) : -1;
        string first = hud != null && hud.Bowlers != null && hud.Bowlers.Count > 0 ? hud.Bowlers[0].Name : "";
        return BowlerArm.Force ?? BowlerArm.Decide(setting, nets, spellLeft, b.LeftArm ?? BowlerArm.IsLeftArm(index, first));
    }

    public void SetArm(bool left)
    {
        LeftArm = left;
        // The non-striker stands across the stumps from wherever this ball is bowled from.
        EndPose.SetBowlerArm(left != RoundTheWicket);
        if (baseBowlerInfo == null)
            baseBowlerInfo = currentBowlerInfo;
        creaseShift = 0f;
        MocapDelivery.Delivery full = default;
        fullAction = baseBowlerInfo != null && MocapDelivery.TryChooseFull(animator, baseBowlerInfo.myIndex, BowlerOn, out full);
        if (fullAction)
        {
            fullStateHash = Animator.StringToHash(full.state);
            // His clip's own run-up from a mark that puts its front toe on the crease, a little
            // wider or closer each ball (creaseJitter) like everyone else, never so close that his
            // hand goes across the middle stump (MocapDelivery.FullJitter).
            float overstep = NoBalls.Overstep ? NoBalls.OverstepBy : 0f;
            // Round the wicket he sets off turned, and runs out of it (Unbend); his hand is on the far
            // side from the stumps, so the shift needs no room.
            float jitter = RoundTheWicket ? creaseJitter : (left ? -1f : 1f) * MocapDelivery.FullJitter(full, creaseJitter, CreaseVary);
            AFInfo mark = RoundTheWicket ? MocapDelivery.FullRoundMark(baseBowlerInfo, left, full, overstep)
                                         : MocapDelivery.FullMark(baseBowlerInfo, left, full, overstep);
            currentBowlerInfo = mark.ShiftedCopy(new Vector3(0f, 0f, jitter));
            bendTurn = RoundTheWicket ? (left ? -full.roundTurn : full.roundTurn) : 0f;
            bendRelease = full.releaseAt;
            bent = bendTurn;
            roundCaptured = true;
            creaseShift = jitter;
        }
        else if (baseBowlerInfo != null)
        {
            currentBowlerInfo = MocapDelivery.Mark(left ? MirrorMark(baseBowlerInfo) : LongerRunUp(baseBowlerInfo), left, animator, BowlerOn);
            roundCaptured = MocapDelivery.TryChoose(animator, currentBowlerInfo.myIndex, BowlerOn, out _);
            if (RoundTheWicket)
                currentBowlerInfo = RoundMark(currentBowlerInfo, left, roundCaptured);
            else
            {
                currentBowlerInfo = MocapDelivery.Wider(currentBowlerInfo, left, false, animator, BowlerOn, out creaseShift);
                float more = (left ? -1f : 1f) * (CreaseAdjust(currentBowlerInfo.myIndex, roundCaptured, left) + creaseJitter);
                currentBowlerInfo = currentBowlerInfo.ShiftedCopy(new Vector3(0f, 0f, more));
                creaseShift += more;
            }
        }
        ApplyMirror();
        MoveHand(left);
    }


    /// Over the wicket, how much further out (m; negative nearer) each action goes than its mark
    /// and run-up put it, so the front heel comes down about 0.7 m from the middle stump (0.8 for
    /// the medium-pacer, whose arm comes over his head: nearer, the ball left from straight in
    /// front of the umpire). Measured in play 2026-12-07, heel before: quick own 0.32 R / 0.56 L,
    /// quick Anderson 0.53 / 1.12, medium own 0.49 / 0.62, medium Anderson 0.71 / 0.92. The
    /// spinners (0.57 / 0.65) were right.
    public static float CreaseAdjust(int action, bool captured, bool left)
    {
        if (action == MocapDelivery.PaceAction)
            return captured ? (left ? -0.37f : 0.22f) : (left ? 0.14f : 0.38f);
        if (action == MocapDelivery.MediumAction)
            return captured ? (left ? -0.14f : 0.07f) : (left ? 0.22f : 0.35f);
        return 0f;
    }

    /// Ball to ball, this much either side of that (m).
    public const float CreaseVary = 0.1f;

    /// One turn of the Run clip moves him this far (measured on the prefab's Animator, 2026-12-07:
    /// 4 loops = 8.00 m forward and 0.40 m across).
    public static readonly Vector3 RunLoop = new Vector3(2.0f, 0f, 0.1f);

    /// A right-arm quick runs in one stride loop further (2026-12-07: "slightly longer"): the extra
    /// loop and his mark back by exactly what it covers, so his feet do not slide and he lets go
    /// where he did. Anyone else's mark as it was; a left-armer's is MirrorMark's.
    public static AFInfo LongerRunUp(AFInfo a)
    {
        if (a == null || a.myIndex != MocapDelivery.PaceAction)
            return a;
        AFInfo m = a.ShiftedCopy(-RunLoop);
        m.runRepeat++;
        return m;
    }

    /// The controller's Mirror to this ball's arm (again after fielding swapped the controller).
    private void ApplyMirror()
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;
        // Looked up each time (once a ball): the controller in place may be the fielding one.
        // A clip captured from a left-armer is mirrored the other way (MocapDelivery.ClipMirrorParam):
        // as it is for a left-armer, mirrored for a right-armer.
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.type == AnimatorControllerParameterType.Bool && p.name == MirrorParam)
                animator.SetBool(MirrorParam, LeftArm);
            else if (p.type == AnimatorControllerParameterType.Bool && p.name == MocapDelivery.ClipMirrorParam)
                animator.SetBool(MocapDelivery.ClipMirrorParam, !LeftArm);
    }

    /// The ball's holder (`hand`, made under the right hand) onto the bowling hand.
    private void MoveHand(bool left)
    {
        if (hand == null || animator == null || !animator.isHuman)
            return;
        if (rightHand == null)
        {
            rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            handLocal = hand.transform.localPosition;
        }
        Transform to = left ? leftHand : rightHand;
        if (to == null || hand.transform.parent == to)
            return;
        hand.transform.SetParent(to, false);
        hand.transform.localPosition = left ? new Vector3(-handLocal.x, handLocal.y, handLocal.z) : handLocal;
    }

    // ---- The left-armer's run-up ------------------------------------------------------------------

    /// Where a right-armer's root is as he lets go, by his mark's width (traced 2026-11-06: the
    /// quick's mark at z 2.32 lets go at x -9.18, z 0.90). A left-armer is steered to its mirror,
    /// never nearer the stumps than LeftClear: the medium-pacer's let go over the stumps
    /// ("he's basically on the stumps"), so his is held out wider than his mark gives.
    public const float RunUpIn = 1.42f, RunUpEndX = -9.18f, LeftClear = 0.75f;
    /// The mirrored clips cover more ground than the right-arm ones, by about the same distance
    /// whatever the run (traced 2026-11-06, the right-armer's run to his release against the
    /// left-armer's: the quick 14.3 m + 1.6, the medium-pacer 11.0 + 1.6, the spinner 4.5 + 1.9).
    /// Scaling the stride down to fit made his feet slide ("not as smooth as the righty"); his mark
    /// is set back by it instead (MirrorMark), so every stride is the clip's own.
    /// Each 0.1 m more, so his front toe lands where a right-armer's does (traced: 8 cm further over).
    public const float ExtraGroundPace = 1.7f, ExtraGroundSpin = 2.0f, ShortRun = 6f;
    /// How fast he turns onto his line (deg/s): smooth, not snapped each frame.
    private const float SteerTurnRate = 120f;

    /// The medium-pacer comes in closer: held at LeftClear he was far wide of the crease, 0.3 m
    /// outside where a right-arm medium-pacer lands (measured in play, 2026-12-07). His root here,
    /// his feet are 0.55-0.65 m out with his own action: still well clear of the stumps.
    public const float LeftClearMedium = 0.55f;

    public static Vector3 RunUpEnd(Vector3 mark, bool medium = false) =>
        new Vector3(RunUpEndX, 0f, Mathf.Sign(mark.z) *
                    (medium ? LeftClearMedium : Mathf.Max(LeftClear, Mathf.Abs(mark.z) - RunUpIn)));

    /// A left-armer's mark: the right-armer's mirrored across the pitch, and set back by the extra
    /// ground the mirrored run-up covers, so he arrives at the crease on the clip's own strides.
    private static AFInfo MirrorMark(AFInfo a)
    {
        if (a == null)
            return null;
        AFInfo m = a.MirroredCopy();
        float run = RunUpEndX - a.startPos.x;
        m.startPos.x -= run < ShortRun ? ExtraGroundSpin : ExtraGroundPace;
        return m;
    }

    /// Root motion, applied here: a right-armer, and anyone with it off, exactly as the Animator
    /// would; a left-armer steered until he lets go, then the clip's step with its turn mirrored
    /// (a full-length action: the clip's step and turn as they come, its state already mirrored).
    private void OnAnimatorMove()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        if (animator == null || !animator.applyRootMotion)
            return;
        Vector3 step = animator.rootPosition - transform.position;
        Quaternion turn = animator.rootRotation * Quaternion.Inverse(transform.rotation);
        // Blending out of a full action into its exit_to state, his facing holds: the clip's own
        // turn after the release would swing him through the blend (Starc ~50 degrees in 0.25 s)
        // and hand the next state a facing well off the pitch (FullActionMarks measures the same).
        if (fullAction && !Fielding && animator.IsInTransition(0) &&
            animator.GetCurrentAnimatorStateInfo(0).shortNameHash == fullStateHash)
            turn = Quaternion.identity;
        if (fullAction && ballInHand && !Fielding)
            turn = Unbend() * turn;
        if (!ballInHand && !Fielding)
            KeepOffTheLine(ref step);
        if (!LeftArm || Fielding)
        {
            transform.position += step;
            transform.rotation = turn * transform.rotation;
            return;
        }
        if (ballInHand && currentBowlerInfo != null && !fullAction)
        {
            Steer(step, turn);
            return;
        }
        if (fullAction)
        {
            // A full action's turn is root motion, and where its state is mirrored (a right-arm capture
            // for a left-armer, a left-arm capture for a right-armer) the Animator mirrors the turn
            // too, so its turn is already his, either arm (FullActionMarks measures both the same way).
            transform.position += step;
            transform.rotation = turn * transform.rotation;
            return;
        }
        transform.position += step;
        transform.rotation = MirrorTurn(turn) * transform.rotation;
    }

    /// This frame's part of a full action's turn back onto its captured run-up, round the wicket.
    private Quaternion Unbend()
    {
        if (bendTurn == 0f)
            return Quaternion.identity;
        AnimatorStateInfo now = animator.GetCurrentAnimatorStateInfo(0);
        if (now.shortNameHash != fullStateHash)
        {
            if (!animator.IsInTransition(0))
                return Quaternion.identity;
            now = animator.GetNextAnimatorStateInfo(0);
            if (now.shortNameHash != fullStateHash)
                return Quaternion.identity;
        }
        float was = bent;
        bent = MocapDelivery.Bend(bendTurn, now.normalizedTime, bendRelease);
        return Quaternion.Euler(0f, bent - was, 0f);
    }

    /// The line his ball goes down, flat, for its seam and spin (BowlerGrip): his facing, but a full
    /// action's facing follows his body, up to ~23 degrees off the pitch at the release, so for one it
    /// is his mark's line before FullMark turned it along his run-up: straight down the pitch.
    public Vector3 BallLine => Vector3.ProjectOnPlane(
        fullAction && baseBowlerInfo != null ? Quaternion.Euler(baseBowlerInfo.startRot) * Vector3.forward : transform.forward,
        Vector3.up).normalized;

    /// A turn about the vertical, the other way (mirrored across the pitch).
    private static Quaternion MirrorTurn(Quaternion q) => new Quaternion(-q.x, -q.y, q.z, q.w);

    private void Steer(Vector3 step, Quaternion turn)
    {
        // The clip's own stride along his facing (its sideways sway cancels out over a run).
        float stride = Mathf.Max(0f, (Quaternion.Inverse(transform.rotation) * step).z);
        // A clip's own step out from the stumps goes on after RunUpEnd, whose LeftClear would swallow it.
        Vector3 wide = Vector3.forward * creaseShift;
        Vector3 end = RoundTheWicket ? RoundEnd(true, currentBowlerInfo.myIndex, roundCaptured) : RunUpEnd(currentBowlerInfo.startPos - wide, currentBowlerInfo.myIndex == MocapDelivery.MediumAction) + wide;
        Vector3 to = new Vector3(end.x - transform.position.x, 0f, end.z - transform.position.z);
        Vector3 dir = to.x > 0.05f ? to.normalized : Vector3.right;
        transform.position += dir * stride + Vector3.up * step.y;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir, Vector3.up),
                                                      SteerTurnRate * Time.deltaTime);
    }
}
