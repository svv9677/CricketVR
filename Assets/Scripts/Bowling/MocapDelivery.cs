using UnityEngine;

/// <summary>
/// Bowling actions made in Blender or captured from video (Tools/mocap, imported by
/// MocapBowlerImport), bowled alongside the hand-made ones. Each bowler gets one action for the
/// match, drawn at random when the side is picked (Bowler.ActionRoll): his own (Steyn for a quick,
/// Bumrah for a medium-pacer, Lyon for a spinner) or any clip here that the bowling controller has
/// (2026-11-17: "randomize the bowler for each type of bowling"). Where full-length actions serve
/// him he draws only from those (2026-12-18: "we want the full action for all the bowlers, not the
/// standard running animation"); his own action and the clips bowled off the game's run are kept for
/// a ball no full action can bowl.
/// Until 2026-11-17 a clip replaced every quick's and medium-pacer's action behind an editor
/// switch ("Use Mocap Delivery For Pace"), while it was being tried out.
///
/// One clip serves a quick and a medium-pacer alike (2026-11-17: "he could be both a fast or medium
/// pace"). The medium-pacer runs in from his own, shorter mark, and the clip's sidecar can give him
/// his own mark trims, a gentler run-up and a slower action (<see cref="Delivery.medium"/>).
/// A clip whose arm speed fits only one kind says so in its sidecar's <c>pace</c> ("fast" or
/// "medium"; empty: both), and only that kind draws it (2026-12-11, MocapMalinga: measured medium).
/// A spinner's clip says "spin", and only spinners draw it (they draw nothing else).
///
/// A clip whose sidecar names a <c>kind</c> (eBowlerKind: "Fast", "Medium", "OffSpin", "LegSpin",
/// "Mystery") serves only that kind of bowler, and with <c>for_arm</c> ("right", "left") only when he
/// bowls with that arm this ball; <c>pace</c> no longer matters for it (2026-12-19: "Kuldeep ...
/// should be for all leg spinners and wrist spinners. Mystery is always Muralitharan. Jadeja is left
/// arm orthodox. Lyon is right arm off spin. Steyn and Starc are for right arm fast and left arm fast
/// respectively. Malinga and Bumrah are medium fast both arms doesnt matter"). A clip without a
/// <c>kind</c> (HandAnderson) is drawn by the <c>pace</c> rule above.
///
/// A full-length action (sidecar <c>full_action</c>: run-up, delivery and follow-through in one clip,
/// 2026-12-11: "eventually steyn anderson and bumrah animations will all be replaced with full length
/// animations") is entered straight from Idle, not after the game's Jog and Run, from a mark placed
/// so the clip's own front toe lands where every bowler's does (<see cref="FullMark"/>).
///
/// Round the wicket too since 2026-12-25 (roadmap I8). A captured run-up comes in at the bowler's own
/// angle, made for over the wicket: from the other side of the stumps it would cross behind them,
/// through the umpire. So round the wicket he sets off turned by the clip's <c>round_turn_deg</c>
/// and comes out of that turn over his last strides (<see cref="Bend"/>), so that he lets go exactly
/// as captured. FullActionMarks finds the least turn that keeps him clear of the
/// umpire and the stumps; a clip it finds none for (no <c>round_out</c>) is not bowled round the wicket.
/// </summary>
public static class MocapDelivery
{
    /// <summary>
    /// A captured delivery: its state in the bowling controller (its clip's name), the controller's
    /// Action value that leads to it (Steyn 2, Lyon 3, Bumrah 4), and how far his mark moves for it so
    /// his front foot lands where Steyn's does and the ball leaves from about the same place.
    /// </summary>
    public struct Delivery
    {
        public string state;
        public int action;
        public float markForward, markWide;
        /// A left-armer's mark set back this much more than a right-armer's (metres): the mirrored
        /// clip, steered onto his line (AnimatedBowlerArm), does not always cover the right-armer's ground.
        public float leftBack;
        /// How much faster the run-up plays into it (the Run state's RunPace): the game's run is
        /// 3.7 m/s, a captured action may start much faster (Anderson 5.1-6.9 m/s), and the jump
        /// at the handover is a lurch. The run covers the same ground per stride, only sooner.
        public float runPace;
        /// The action's speed against the game's own for this ball (the controller's Time
        /// parameter, which also plays his follow-through): 1 for a quick.
        public float actionSpeed;
        /// The bowling arm turned this much further from the head around the release
        /// (AnimatedBowlerWide), from the sidecar's <c>arm_out_deg</c>.
        public float armOutDegrees;
        /// The bowling arm swung down across him in one sweep after the release, in code, over the
        /// clip's own follow-through (AnimatedBowlerFollow), from the sidecar's <c>follow_arm</c>.
        public bool followArm;
        /// His mark this much further out from the stumps (metres; the sidecar's <c>crease_wide</c>,
        /// applied by <see cref="Wider"/>).
        public float creaseWide;
        /// The same clip bowled by a medium-pacer (Action 4): his own mark trims, run-up pace and
        /// action speed, from the sidecar's <c>medium_*</c> fields. Null when the clip has none:
        /// a medium-pacer then bowls it with the quick's values (as before 2026-11-17).
        public Variant medium;
        /// Who bowls it (the sidecar's <c>pace</c>): "fast" only quicks, "medium" only medium-pacers,
        /// "spin" only spinners, empty quicks and medium-pacers (<see cref="Serves(Delivery, int)"/>).
        /// Not read when <see cref="kind"/> is set.
        public string pace;
        /// The kind of bowler it is for (the sidecar's <c>kind</c>: an eBowlerKind name), or empty for
        /// the <see cref="pace"/> rule.
        public string kind;
        /// With a <see cref="kind"/>, the arm it is for this ball (the sidecar's <c>for_arm</c>:
        /// "right", "left"), or empty for either.
        public string forArm;
        /// A full-length action: its own run-up from the clip's first frame (Delivery doc above).
        public bool full;
        /// Where the clip takes his front toe by the release, from its first frame, in his facing
        /// (metres forward, and to his right): DeliveryClipProbe's frontToe, the sidecar's
        /// <c>toe_forward</c> and <c>toe_right</c>, as a right-armer bowls it. Places a full action's mark.
        public float toeForward, toeRight;
        /// The clip was captured from a left-armer (the sidecar's <c>clip_arm</c> "left"): the
        /// controller plays it mirrored for a right-armer and as it is for a left-armer
        /// (MocapBowlerImport: its state mirrored by <see cref="ClipMirrorParam"/>), and its
        /// toe_forward / toe_right are measured as a right-armer bowls it, like every other clip.
        public bool leftArmClip;
        /// The sidecar's <c>start_yaw_deg</c>: how far to a right-armer's right of straight down the
        /// pitch his mark faces. CORRECTED 2026-12-19: this was "he faces as the clip starts (along his
        /// run-up)". It is now set so that his facing at the release, from that mark with the clip's
        /// turn as root motion, is the capture's own (FullActionMarks.MeasureOne). From his mark his
        /// facing follows his body (the clip's turn is root motion: MocapBowlerImport), so he does not
        /// turn on the spot out of the clip.
        public float startYaw;
        /// The sidecar's <c>release_hand_out</c>: how far to his own side of the middle stump's line the
        /// ball leaves his hand, from his mark at <see cref="creaseWide"/>, with the nearest grip his kind
        /// bowls (FullActionMarks measures it as the game plays the clip: CreaseRule.Sides). Load gives NaN
        /// when the sidecar has none; a Delivery made in code has 0 unless it sets it, and FullJitter
        /// treats that as measured.
        public float handOut;
        /// Round the wicket: how far to a right-armer's right he is turned as he sets off
        /// (the sidecar's <c>round_turn_deg</c>; <see cref="Bend"/>), his front toe at the release from
        /// that mark in startYaw's facing (<c>round_toe_forward</c>, <c>round_toe_right</c>), and how far
        /// it lands from the middle stump's line on that side (<c>round_out</c>; 0: not bowled round).
        public float roundTurn, roundToeForward, roundToeRight, roundOut;
        /// The release, as a fraction of the clip.
        public float releaseAt;
        /// Bowled round the wicket as well as over.
        public bool Round => full && roundOut > 0f && releaseAt > 0f;
    }

    /// He holds his turn until this much of the way to his release, then runs out of it by the release. It
    /// was out of him by 0.8 at first (2026-12-25): the captured run-ups keep their angle until the last
    /// strides, and only 6 of 22 then passed the umpire; held this long, 20 do.
    public const float BendFrom = 0.75f;

    /// How far he is still turned off the captured run-up, `clip` of the way through the clip (its
    /// normalized time), setting off turned by `turn` and letting go at `releaseAt`: all of it until
    /// BendFrom of the way there, none at the release, eased at both ends.
    public static float Bend(float turn, float clip, float releaseAt) =>
        releaseAt <= 0f ? 0f : turn * (1f - Mathf.SmoothStep(0f, 1f, (clip / releaseAt - BendFrom) / (1f - BendFrom)));

    /// The least a full action's ball may leave his hand to his own side of the middle stump's line
    /// (m), with the nearest grip his kind bowls (CreaseRule). Two approved clips leave nearer at the
    /// marks they were approved at, MocapMuralitharan -0.021 (across the line) and MocapStarc +0.037;
    /// FullJitter keeps theirs out. Only for the clip's own kind: in open nets the player can give a
    /// clip to any bowler (ChosenInTheNets), and another kind's grips are not measured.
    public const float HandMin = 0.05f;

    /// His mark's shift on the crease from ball to ball for a full action, from the shift drawn for
    /// it (`jitter`, m, + further out, uniform over +/-`vary`: AnimatedBowler's creaseJitter). A clip
    /// with room for the whole draw gets it unchanged. A clip without it gets the draw spread over the
    /// room it has (from nearer the stumps than keeps the ball <see cref="HandMin"/> to his side, out to
    /// +`vary`), so the hand never goes nearer (as FullActionMarks measures it; Play mode within 1.5 cm:
    /// CreaseRule) and no two balls share a spot; with less room than that
    /// (handOut below HandMin), every ball's shift is out by at least what keeps it there. Spread, at
    /// handOut with the nearest grip (2026-12-20, round 2): Starc (+0.037) over +0.013 to +0.10 and
    /// Muralitharan (-0.021) over +0.071 to +0.10, both approved and always out from their approved marks;
    /// Kuldeep (+0.133) -0.083, Lee (+0.137) -0.087, Akhtar (+0.142) -0.092 and Archer (+0.118) -0.068,
    /// each to +0.10; every other clip unchanged. A clip with none
    /// measured: unchanged. A clip whose ball leaves at HandMin - vary (-0.05) or nearer from his mark
    /// would get the same shift (HandMin - handOut) on every ball; none does (the nearest is
    /// Muralitharan's -0.021).
    public static float FullJitter(Delivery d, float jitter, float vary)
    {
        float lo = HandMin - d.handOut;
        if (float.IsNaN(lo) || lo <= -vary)
            return jitter;
        if (lo >= vary)
            return lo;
        return lo + (jitter + vary) * (vary - lo) / (2f * vary);
    }

    /// The bowling controller's bool that mirrors a left-armer's clip: the opposite of Mirror
    /// (AnimatedBowler.ApplyMirror sets both), so each clip plays with the arm the bowler bowls with.
    public const string ClipMirrorParam = "MirrorLeftClip";

    /// A medium-pacer's mark trims, run-up and action for a clip a quick bowls too.
    public class Variant
    {
        public float markForward, markWide, leftBack, runPace, actionSpeed;
    }

    /// The bowling controller's multiplier on the Run state's speed (1: as it always was).
    public const string RunPaceParam = "RunPace";

    /// <summary>
    /// The deliveries in the project: one per clip in Resources/Animations/Bowling/Mocap, read from the
    /// clip's own sidecar (<c>&lt;Name&gt;.mocap.json</c>), so a clip exported from Blender
    /// (Tools/mocap/handanim) is picked up without a code change. Highest <c>priority</c> first: hand
    /// animation (10) over the captured clips (0).
    ///
    /// His mark is the export's (<c>mark_forward</c>, <c>mark_wide</c>: the clip's front toe against
    /// Steyn's, worked out in Blender) plus what play showed it still needed (<c>trim_forward</c>,
    /// <c>trim_wide</c>, <c>left_back</c>, set by hand after watching where his front foot lands;
    /// an export keeps them). The trims cover what Blender cannot see: the Animator's own transition
    /// into the clip, and the left-armer's steered run-up. HandAnderson, measured 2026-11-15 in the
    /// Nets against Steyn's front toe: right-arm 0.23 m short and 0.81 m wide; left-arm 1.66 m over.
    /// </summary>
    public static Delivery[] Captured => captured ??= Load();
    private static Delivery[] captured;

    [System.Serializable]
    private class Sidecar
    {
        public int action;
        public float mark_forward, mark_wide, run_pace = 1f;
        public float trim_forward, trim_wide, left_back;
        public float arm_out_deg, crease_wide;
        public bool follow_arm;
        public int priority;
        public string pace = "";
        public string kind = "", for_arm = "";
        public bool full_action;
        public float toe_forward, toe_right;
        public string clip_arm = "";
        public float start_yaw_deg;
        public float release_hand_out = float.NaN;
        public float round_turn_deg, round_toe_forward, round_toe_right, round_out;
        public int frames, release_frame;
        // A medium-pacer bowling the clip (Delivery.medium); medium_run_pace 0 means none.
        public float medium_run_pace, medium_action_speed = 1f;
        public float medium_trim_forward, medium_trim_wide, medium_left_back;
    }

    private static Delivery[] Load()
    {
        var list = new System.Collections.Generic.List<(int priority, Delivery d)>();
        foreach (TextAsset t in Resources.LoadAll<TextAsset>("Animations/Bowling/Mocap"))
        {
            if (!t.name.EndsWith(".mocap"))
                continue;
            Sidecar s;
            try { s = JsonUtility.FromJson<Sidecar>(t.text); }
            catch (System.Exception) { continue; }
            if (s == null || s.action <= 0)
                continue;
            list.Add((s.priority, new Delivery
            {
                state = t.name.Substring(0, t.name.Length - ".mocap".Length), action = s.action,
                markForward = s.mark_forward + s.trim_forward, markWide = s.mark_wide + s.trim_wide,
                leftBack = s.left_back, runPace = s.run_pace > 0f ? s.run_pace : 1f, actionSpeed = 1f,
                armOutDegrees = s.arm_out_deg, creaseWide = s.crease_wide, followArm = s.follow_arm,
                pace = s.pace ?? "", kind = s.kind ?? "", forArm = s.for_arm ?? "",
                full = s.full_action, toeForward = s.toe_forward, toeRight = s.toe_right,
                leftArmClip = s.clip_arm == "left", startYaw = s.start_yaw_deg, handOut = s.release_hand_out,
                roundTurn = s.round_turn_deg, roundToeForward = s.round_toe_forward, roundToeRight = s.round_toe_right,
                roundOut = s.round_out, releaseAt = s.release_frame / (float)Mathf.Max(1, s.frames - 1),
                medium = s.medium_run_pace > 0f ? new Variant
                {
                    markForward = s.mark_forward + s.medium_trim_forward, markWide = s.mark_wide + s.medium_trim_wide,
                    leftBack = s.medium_left_back, runPace = s.medium_run_pace,
                    actionSpeed = s.medium_action_speed > 0f ? s.medium_action_speed : 1f,
                } : null,
            }));
        }
        list.Sort((x, y) => y.priority != x.priority ? y.priority.CompareTo(x.priority) : string.CompareOrdinal(x.d.state, y.d.state));
        return list.ConvertAll(x => x.d).ToArray();
    }

    /// Read the sidecars again (the editor, after an export from Blender).
    public static void Reload() => captured = null;

    /// The first captured delivery's Action (kept for MocapBowlerImport's default).
    public const int Action = 5;

    /// For trying an action out (the editor, a probe): true, every quick, medium-pacer and spinner
    /// bowls a clip from here; false, every one bowls his own; null (the game), each his own draw.
    /// Not saved.
    public static bool? Force;

    /// The pace bowler's own Action (Steyn), the spinner's (Lyon) and the medium-pacer's (Bumrah):
    /// a captured delivery stands in for any of them.
    public const int PaceAction = 2, SpinAction = 3, MediumAction = 4;

    /// The clip this bowler bowls, if not his own action: a pace (2), spin (3) or medium (4) bowler
    /// whose draw (Bowler.ActionRoll) fell on one of the clips the controller has that serve his kind
    /// (Bowler.Kind; forced with no bowler, the kind his own action is: <see cref="KindFor"/>) and the
    /// arm he bowls with this ball (AnimatedBowler.LeftArm, set by SetArm before anything here asks,
    /// so his mark, run-up and Action all come from one clip). Where a full-length action can bowl this
    /// ball he draws only among those (<see cref="Usable"/>). A medium-pacer's comes with the clip's
    /// medium values in place of the quick's (its mark, run-up and action speed), when it has them.
    /// No bowler (none on yet): his own action.
    public static bool TryChoose(Animator animator, int own, Bowler bowler, out Delivery chosen)
    {
        chosen = default;
        if (Force == false || (own != PaceAction && own != MediumAction && own != SpinAction) || animator == null ||
            animator.runtimeAnimatorController == null)
            return false;
        if (OpenNets.Active && !string.IsNullOrEmpty(OpenNets.Action))
            return ChosenInTheNets(animator, own, OpenNets.Action, out chosen);
        if (bowler == null && Force != true)
            return false;
        bool round = RoundTheWicket(animator);
        eBowlerKind kind = bowler != null ? bowler.Kind : KindFor(own);
        var usable = Usable(Captured, own, kind, LeftArm(animator), round,
                            d => animator.HasState(0, Animator.StringToHash(d.state)));
        int pick = Pick(OwnChoices(Force == true, usable), usable.Count, bowler != null ? bowler.ActionRoll : 0);
        if (pick < 0)
            return false;
        chosen = own == MediumAction ? AsMedium(usable[pick]) : usable[pick];
        return true;
    }

    /// How many of the draw's choices are his own action: none when forced onto a clip, or when the
    /// clips he may draw are full-length actions (they replace his own run and action); else one.
    public static int OwnChoices(bool forced, System.Collections.Generic.List<Delivery> usable) =>
        forced || (usable.Count > 0 && usable[0].full) ? 0 : 1;

    /// The clips a `kind` of bowler whose own action is `own` may draw this ball, bowling `leftArm`,
    /// in the order given: the full-length actions that serve him (<see cref="Serves(Delivery, int,
    /// eBowlerKind, bool)"/>) when there are any (round the wicket, those measured for it), otherwise the
    /// clips bowled off the game's run. `inController`: the bowling controller has its state.
    public static System.Collections.Generic.List<Delivery> Usable(Delivery[] clips, int own, eBowlerKind kind, bool leftArm,
                                                                  bool roundTheWicket, System.Func<Delivery, bool> inController)
    {
        var full = new System.Collections.Generic.List<Delivery>();
        var run = new System.Collections.Generic.List<Delivery>();
        foreach (Delivery d in clips)
            if (Serves(d, own, kind, leftArm) && inController(d))
            {
                if (!d.full)
                    run.Add(d);
                else if (!roundTheWicket || d.Round)
                    full.Add(d);
            }
        return full.Count > 0 ? full : run;
    }

    /// The kind of bowler whose own action is `own`, for a draw with no Bowler (Force true): a quick
    /// for Steyn's, a medium-pacer for Bumrah's, an off-spinner for Lyon's.
    public static eBowlerKind KindFor(int own) =>
        own == PaceAction ? eBowlerKind.Fast : own == MediumAction ? eBowlerKind.Medium : eBowlerKind.OffSpin;

    /// The arm he bowls this ball with (AnimatedBowler.LeftArm, set by SetArm); right with none.
    private static bool LeftArm(Animator animator) =>
        animator.TryGetComponent(out AnimatedBowler b) && b.LeftArm;

    /// The action the player picked in open nets (OpenNets.Action): his own (false), or the clip by
    /// name whoever bowls it, unless this ball is round the wicket and it is a full-length action not measured for that.
    private static bool ChosenInTheNets(Animator animator, int own, string action, out Delivery chosen)
    {
        chosen = default;
        if (action == OpenNets.OwnAction)
            return false;
        // A spinner's mark and Time suit only a full action (its own run-up) among the clips.
        foreach (Delivery d in Captured)
            if (d.state == action && !(d.full && !d.Round && RoundTheWicket(animator)) && (d.full || own != SpinAction) &&
                animator.HasState(0, Animator.StringToHash(d.state)))
            {
                chosen = own == MediumAction ? AsMedium(d) : d;
                return true;
            }
        return false;
    }

    private static bool RoundTheWicket(Animator animator) =>
        animator.TryGetComponent(out AnimatedBowler b) && b.RoundTheWicket;

    /// Where every bowler's front toe comes down at the release, over the wicket (x along the pitch,
    /// z out from the stumps, a right-armer's side +): the marks in AnimatedBowler.Awake are set for
    /// it (front toe measured at x -9.39 and z 0.75-0.8, then moved 0.29 m in and 0.28 m across).
    public const float ToeAtReleaseX = -9.10f, ToeAtReleaseZ = 0.49f;

    /// A full-length action's mark: his own mark's facing, placed so the clip's front toe lands on
    /// (ToeAtReleaseX, ToeAtReleaseZ), that much further out by the clip's creaseWide, mirrored for a
    /// left-armer (whose clip is mirrored: toe_forward / toe_right are a right-armer's, whichever arm
    /// the clip was captured from), facing along his run-up (startYaw, the other way for a left-armer:
    /// toe_forward / toe_right are measured in that facing). `overstep` (m): that much further down the pitch, for a ball he
    /// oversteps (NoBalls.OverstepBy) - placed on his mark while he stands, as FrontFoot cannot (it
    /// moves him when he jogs, and a full action never does).
    public static AFInfo FullMark(AFInfo mark, bool leftArm, Delivery d, float overstep = 0f)
    {
        if (mark == null)
            return null;
        Quaternion facing = Quaternion.Euler(mark.startRot) * Quaternion.Euler(0f, leftArm ? -d.startYaw : d.startYaw, 0f);
        float z = ToeAtReleaseZ + d.creaseWide;
        Vector3 toe = new Vector3(ToeAtReleaseX + overstep, mark.startPos.y, leftArm ? -z : z);
        Vector3 start = toe - facing * new Vector3(leftArm ? -d.toeRight : d.toeRight, 0f, d.toeForward);
        AFInfo m = mark.ShiftedCopy(start - mark.startPos);
        m.startRot = facing.eulerAngles;
        return m;
    }

    /// A full-length action's mark round the wicket: like <see cref="FullMark"/>, from the other side of
    /// the stumps, turned by the clip's roundTurn, which he runs out of (<see cref="Bend"/>).
    public static AFInfo FullRoundMark(AFInfo mark, bool leftArm, Delivery d, float overstep = 0f)
    {
        if (mark == null)
            return null;
        Quaternion facing = Quaternion.Euler(mark.startRot) * Quaternion.Euler(0f, leftArm ? -d.startYaw : d.startYaw, 0f);
        Vector3 toe = new Vector3(ToeAtReleaseX + overstep, mark.startPos.y, leftArm ? d.roundOut : -d.roundOut);
        Vector3 start = toe - facing * new Vector3(leftArm ? -d.roundToeRight : d.roundToeRight, 0f, d.roundToeForward);
        AFInfo m = mark.ShiftedCopy(start - mark.startPos);
        m.startRot = (facing * Quaternion.Euler(0f, leftArm ? -d.roundTurn : d.roundTurn, 0f)).eulerAngles;
        return m;
    }

    /// The full-length action this bowler bowls this ball, if his draw fell on one.
    public static bool TryChooseFull(Animator animator, int own, Bowler bowler, out Delivery chosen) =>
        TryChoose(animator, own, bowler, out chosen) && chosen.full;

    /// Whether a `kind` of bowler whose own action is `own` may draw this clip bowling `leftArm` this
    /// ball: a clip with a <see cref="Delivery.kind"/> only if it names his kind, and its
    /// <see cref="Delivery.forArm"/> is empty or names his arm (2026-12-19, the class summary); a clip
    /// without one by its <c>pace</c> (<see cref="Serves(Delivery, int)"/>).
    public static bool Serves(Delivery d, int own, eBowlerKind kind, bool leftArm) =>
        string.IsNullOrEmpty(d.kind)
            ? Serves(d, own)
            : d.kind == kind.ToString() && (string.IsNullOrEmpty(d.forArm) || d.forArm == (leftArm ? "left" : "right"));

    /// Whether a bowler whose own action is `own` (Steyn's for a quick, Bumrah's for a medium-pacer,
    /// Lyon's for a spinner) may draw a clip that names no <c>kind</c>: a spinner only a "spin" clip;
    /// a quick or medium-pacer one whose <c>pace</c> is empty or names his kind.
    public static bool Serves(Delivery d, int own) =>
        own == SpinAction ? d.pace == "spin"
        : string.IsNullOrEmpty(d.pace) || (d.pace == "fast" && own == PaceAction) || (d.pace == "medium" && own == MediumAction);

    /// Which of `clips` clips a draw of `roll` falls on, with `own` (0 or 1) more choices for the
    /// bowler's own action ahead of them: -1 for his own. Every choice is equally likely.
    public static int Pick(int own, int clips, int roll)
    {
        if (clips <= 0)
            return -1;
        int i = (roll & int.MaxValue) % (own + clips);
        return i < own ? -1 : i - own;
    }

    /// The delivery as a medium-pacer bowls it (unchanged if the clip has no medium values).
    public static Delivery AsMedium(Delivery d)
    {
        if (d.medium == null)
            return d;
        d.markForward = d.medium.markForward;
        d.markWide = d.medium.markWide;
        d.leftBack = d.medium.leftBack;
        d.runPace = d.medium.runPace;
        d.actionSpeed = d.medium.actionSpeed;
        return d;
    }

    /// What the bowling controller's Time (the action's speed) is multiplied by for this ball: the
    /// captured delivery's action speed, or 1.
    public static float ActionSpeed(Animator animator, int own, Bowler bowler) =>
        TryChoose(animator, own, bowler, out Delivery d) && d.actionSpeed > 0f ? d.actionSpeed : 1f;

    /// The Action to run in with: the captured delivery's when there is one, otherwise his own.
    public static int ActionFor(Animator animator, int own, Bowler bowler) =>
        TryChoose(animator, own, bowler, out Delivery d) ? d.action : own;

    /// The run-up's pace for this ball (RunPaceParam), set with the Action: the captured delivery's,
    /// or 1. Nothing happens if the controller has no such parameter.
    public static void SetRunPace(Animator animator, int own, Bowler bowler)
    {
        if (animator == null || animator.runtimeAnimatorController == null)
            return;
        float pace = TryChoose(animator, own, bowler, out Delivery d) && d.runPace > 0f ? d.runPace : 1f;
        foreach (AnimatorControllerParameter p in animator.parameters)
            if (p.name == RunPaceParam && p.type == AnimatorControllerParameterType.Float)
                animator.SetFloat(RunPaceParam, pace);
    }

    /// His mark further from the stumps for a clip that crowds them (Delivery.creaseWide): only
    /// when his mark is on the side he bowls from over the wicket (right-arm +z, left-arm -z). Round
    /// the wicket has its own line (AnimatedBowlerRound.RoundMark) and takes none of this.
    public static AFInfo Wider(AFInfo mark, bool leftArm, bool roundTheWicket, Animator animator, Bowler bowler, out float moved)
    {
        moved = 0f;
        float overSide = leftArm ? -1f : 1f;
        if (mark == null || (roundTheWicket && !leftArm) || Mathf.Sign(mark.startPos.z) != overSide ||
            !TryChoose(animator, mark.myIndex, bowler, out Delivery d) || d.creaseWide == 0f)
            return mark;
        moved = overSide * d.creaseWide;
        return mark.ShiftedCopy(new Vector3(0f, 0f, moved));
    }

    /// His mark for this ball: moved for the captured action's own ground when he will bowl it.
    public static AFInfo Mark(AFInfo mark, bool leftArm, Animator animator, Bowler bowler)
    {
        if (mark == null || !TryChoose(animator, mark.myIndex, bowler, out Delivery d))
            return mark;
        Quaternion facing = Quaternion.Euler(mark.startRot);
        return mark.ShiftedCopy(facing * new Vector3(leftArm ? -d.markWide : d.markWide, 0f,
                                                     leftArm ? d.markForward - d.leftBack : d.markForward));
    }
}
