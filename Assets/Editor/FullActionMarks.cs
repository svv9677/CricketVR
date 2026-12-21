using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;

/// <summary>
/// Where each full-length action (MocapDelivery: a sidecar with <c>full_action</c>) faces as it
/// starts and takes his front toe by the release, measured as the game plays it: the bowling
/// controller on the real Bowler prefab, from Idle into the clip on its Action (the blend and the
/// clip offset included), root motion summed from the start. Writes into each sidecar:
///
///   start_yaw_deg         how far to his right of the pitch line his mark faces: his facing at the
///                         release with the clip's turn in the pose, less his facing there as the
///                         game plays it from a mark facing down the pitch (MeasureOne). His mark
///                         faces that way (MocapDelivery.FullMark), and with its turn as root motion
///                         (MocapBowlerImport) the run-up then goes where it was captured, and he
///                         turns with his body: none on the spot into the clip or out of it.
///   toe_forward/right     his front toe at the release, from his mark in that facing, as a
///                         right-armer bowls it.
///   release_hand_out      how far to his side of the middle stump's line the ball leaves his hand,
///                         and how far out his hips pass his stumps, from his mark at crease_wide,
///   stumps_hips_out       the lesser of the two arms' (CreaseRule.Sides).
///
/// Until 2026-12-18 the toe was measured by hand (MocapMalinga) or taken from the capture's export,
/// which measured in the bowler's own first facing while the game moved him in the capture's frame:
/// for a run-up at an angle the two differ by metres. Re-run after any clip, sidecar or controller
/// change (CricketVR > Bowling > Measure Full Action Marks), then Set Up Mocap Deliveries. It logs
/// the left-armer's numbers too, which should be the mirror image. Edit mode only, in a preview
/// scene (the open scene is not touched); the transform does not move outside play mode, so root
/// motion is summed here.
/// </summary>
public static class FullActionMarks
{
    public struct Result
    {
        public string clip;
        public bool leftArm, reached;
        /// From where he stands at his mark, facing +z (x his right), at the release.
        public Vector3 frontToe, hand;
        /// Seconds from the Action to the release.
        public float releaseAt;
        /// Degrees to his right of +z that his body faces once the blend from Idle is done, at the
        /// release, and as the clip hands over to its exit_to state.
        public float entryYaw, releaseYaw, endYaw;
        /// Degrees his body faces to the right of his own facing (the transform's) as the clip hands
        /// over: the turn on the spot its exit_to state would make.
        public float endTurn;
        /// Degrees his body swings through the blend out (his facing held, as OnAnimatorMove does).
        public float exitSwing;
        /// His front toe where it came down for the delivery stride (same frame as frontToe), and
        /// seconds before the release it did: the step back from the release over which the toe stays
        /// within LandedUp of its height at the release and moves slower than LandedSpeed. (By height
        /// alone, Jadeja's toe skimming in at 3-5 m/s counts as down 4 cm early.)
        public Vector3 landedToe;
        public float landedBefore;
        /// Where the toe first came within TouchedUp of its release height, however fast, walking back
        /// from landedToe (landedToe itself if the foot was still above that when it stopped) (a skid
        /// into the plant shows as the distance from here to frontToe), and the lowest the toe
        /// went from the Action to the release (the ground, for the toe at the release).
        public Vector3 touchedToe;
        public float toeGroundY;
        /// The bowling hand's index, middle and little fingers' first joints at the release (with `hand`,
        /// what BowlerGrip.ReleaseCentre puts each grip's ball on), and his hips every step from the
        /// Action to the release, from his mark like frontToe (CreaseRule).
        public Vector3 index1, middle1, little1;
        public Vector3[] hipsPath;
    }

    /// How far above its height at the release the front toe may be and still count as down (m).
    public const float LandedUp = 0.03f;
    /// How close to its release height the toe must be to touch the ground (m). LandedUp is looser:
    /// a toe steeply coming down is within it a few cm out (Lyon: 3 cm up 5.9 cm out, 2026-12-19).
    public const float TouchedUp = 0.01f;
    /// The fastest the front toe may move along the ground and still count as down (m/s).
    public const float LandedSpeed = 0.5f;

    [MenuItem("CricketVR/Bowling/Measure Full Action Marks")]
    public static void MeasureAll()
    {
        var sb = new StringBuilder("[FullActionMarks] his mark's facing and front toe at the release, from his mark (x his right, z forward):\n");
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { MocapBowlerImport.Folder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            MocapBowlerImport.Sidecar side = MocapBowlerImport.ReadSidecar(path);
            if (side != null && side.full_action)
                sb.AppendLine("  " + MeasureOne(path, side));
        }
        AssetDatabase.Refresh();
        MocapDelivery.Reload();
        Debug.Log(sb.ToString());
    }

    /// One clip: which way his mark faces, then, with the clip's turn as root motion as the game plays it,
    /// where his toe goes. His facing at the release with the turn in the pose (the capture's own, its
    /// delivery down +Z) less his facing there as the game plays it from a mark facing down the pitch:
    /// the game then turns him through the clip as captured, the run-up where it was captured.
    ///
    /// CORRECTED 2026-12-19: this was his facing with the turn in the pose once the blend in was done
    /// (0.3 s in), taken as where the clip starts. A bowler turning as he steps off (Bumrah 7 degrees to his
    /// left in those 0.3 s) then had his mark turned that much too far, and his whole run-up with it:
    /// Bumrah's straight run-up came in from 1.2 m across the stumps' line.
    private static string MeasureOne(string path, MocapBowlerImport.Sidecar side)
    {
        string name = Path.GetFileNameWithoutExtension(path), json = Path.ChangeExtension(path, ".mocap.json");
        Result captured;
        try
        {
            MocapBowlerImport.Configure(path, bakeTurn: true);
            captured = Measure(name, side, false);
        }
        finally
        {
            MocapBowlerImport.Configure(path);      // back as the game plays it, whatever happened
        }
        Result right = Measure(name, side, false), left = Measure(name, side, true);
        if (!captured.reached || !right.reached || !left.reached)
            return $"{name}: never reached its release from Idle (Action {side.action}): not written";
        float y0 = Mathf.DeltaAngle(right.releaseYaw, captured.releaseYaw);
        string text = File.ReadAllText(json);
        text = Set(text, "start_yaw_deg", y0);
        text = Set(text, "toe_forward", right.frontToe.z);
        text = Set(text, "toe_right", right.frontToe.x);
        var placed = new MocapDelivery.Delivery
        {
            full = true, toeForward = right.frontToe.z, toeRight = right.frontToe.x, startYaw = y0, creaseWide = side.crease_wide,
            kind = side.kind,
        };
        // The ball's room on the crease is the arm with less of it (the clip mirrored for the other arm
        // differs by at most 0.4 cm, 2026-12-20; CreaseRuleTests.SidecarSidesAreWhatItDoes allows 2 cm).
        CreaseRule.Sides(right, placed, out float handOut, out float hipsOut);
        CreaseRule.Sides(left, placed, out float handLeft, out float hipsLeft);
        if (float.IsNaN(handOut + handLeft + hipsOut + hipsLeft))
            return $"{name}: his hips never pass his stumps before the release: nothing written";
        handOut = Mathf.Min(handOut, handLeft);
        hipsOut = Mathf.Min(hipsOut, hipsLeft);
        text = Set(text, "release_hand_out", handOut);
        text = Set(text, "stumps_hips_out", hipsOut);
        File.WriteAllText(json, text);
        return $"{name}: mark faces {y0:F1} deg right (body {right.entryYaw:F1} off his mark as the blend in ends); toe {right.frontToe.z:F3} forward, {right.frontToe.x:F3} right, " +
               $"facing {right.releaseYaw:F1} at the release, {right.endYaw:F1} at its end (turn {right.endTurn:F1}, swings {right.exitSwing:F1} in the blend out); ball {handOut:+0.00;-0.00} m his side of the middle stump at the release, hips {hipsOut:F2} m out at the stumps; release {right.releaseAt:F2} s; " +
               $"front foot down {right.landedBefore:F2} s before it, slides {Flat(right.frontToe - right.landedToe) * 100f:F1} cm (touched {Flat(right.frontToe - right.touchedToe) * 100f:F1} cm back)" +
               $" | left-armer: toe {left.frontToe.z:F3}, {left.frontToe.x:F3}, facing {left.releaseYaw:F1} / {left.endYaw:F1} (turn {left.endTurn:F1}, swings {left.exitSwing:F1})";
    }

    public static Result Measure(string clipName, MocapBowlerImport.Sidecar side, bool leftArm)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(BowlerMirrorSetup.ControllerPath);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Prefabs/Bowler.prefab");
        Scene scene = EditorSceneManager.NewPreviewScene();
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        PlayableGraph graph = PlayableGraph.Create("FullActionMarks");
        try
        {
            foreach (MonoBehaviour mb in go.GetComponentsInChildren<MonoBehaviour>(true))
                mb.enabled = false;
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var anim = go.GetComponent<Animator>();
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.applyRootMotion = true;
            anim.runtimeAnimatorController = null;
            anim.fireEvents = false;
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "out", anim);
            var play = AnimatorControllerPlayable.Create(graph, ctrl);
            output.SetSourcePlayable(play);
            play.SetBool(AnimatedBowler.MirrorParam, leftArm);
            play.SetBool(MocapDelivery.ClipMirrorParam, !leftArm);
            play.SetFloat("Time", 1.2f);
            play.SetInteger("Action", 0);
            graph.Play();
            for (int i = 0; i < 120; i++)        // half a second in Idle, as he stands at his mark
                graph.Evaluate(Step);
            // The game puts him on his mark here (AnimatedBowler.StartBowling) and sets the Action.
            play.SetInteger("Action", side.action);
            return Run(clipName, side, leftArm, graph, play, anim, go.transform);
        }
        finally
        {
            graph.Destroy();
            Object.DestroyImmediate(go);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    private const float Step = 1f / 240f;

    /// From the Action to the release: his facing once the blend is done, then the release.
    private static Result Run(string clipName, MocapBowlerImport.Sidecar side, bool leftArm, PlayableGraph graph,
                              AnimatorControllerPlayable play, Animator anim, Transform root0)
    {
        var r = new Result { clip = clipName, leftArm = leftArm };
        int hash = Animator.StringToHash(clipName);
        float release = side.release_frame / (float)Mathf.Max(1, side.frames - 1);
        Transform toe = anim.GetBoneTransform(leftArm ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
        Transform hand = anim.GetBoneTransform(leftArm ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
        Transform hipsBone = anim.GetBoneTransform(HumanBodyBones.Hips);
        if (!BowlerGrip.Knuckles(hand, leftArm, out Transform index1, out Transform middle1, out Transform little1))
            throw new System.InvalidOperationException($"{clipName}: no finger bones under {hand.name}");
        var hips = new System.Collections.Generic.List<Vector3>();
        Vector3 root = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        float settled = side.blend + 0.1f, limit = side.frames / Mathf.Max(1f, side.fps) / Mathf.Max(0.1f, side.state_speed) + 2f;
        bool faced = false, handing = false;
        float handYaw = 0f;
        var toes = new System.Collections.Generic.List<Vector3>();   // the front toe, every step to the release
        for (float t = 0f; t < limit; t += Step)
        {
            graph.Evaluate(Step);
            AnimatorStateInfo now = play.GetCurrentAnimatorStateInfo(0);
            // Blending out of the clip his facing holds (AnimatedBowler.OnAnimatorMove).
            bool leaving = r.reached && play.IsInTransition(0) && now.shortNameHash == hash;
            root += rot * anim.deltaPosition;
            if (!leaving)
                rot = anim.deltaRotation * rot;
            if (!faced && t + Step >= settled)
            {
                faced = true;
                r.entryYaw = Yaw(rot * Facing(anim));
            }
            if (!r.reached)
            {
                toes.Add(root + rot * (toe.position - root0.position));
                hips.Add(root + rot * (hipsBone.position - root0.position));
            }
            if (!r.reached && now.shortNameHash == hash && now.normalizedTime >= release)
            {
                r.reached = true;
                r.releaseAt = t + Step;
                r.frontToe = root + rot * (toe.position - root0.position);
                int j = toes.Count - 1;
                while (j > 0 && toes[j - 1].y < r.frontToe.y + LandedUp &&
                       new Vector2(toes[j].x - toes[j - 1].x, toes[j].z - toes[j - 1].z).magnitude < LandedSpeed * Step)
                    j--;
                r.landedToe = toes[j];
                r.landedBefore = (toes.Count - 1 - j) * Step;
                while (j > 0 && toes[j - 1].y < r.frontToe.y + TouchedUp)
                    j--;
                r.touchedToe = toes[j];
                r.toeGroundY = float.MaxValue;
                foreach (Vector3 p in toes)
                    r.toeGroundY = Mathf.Min(r.toeGroundY, p.y);
                r.hand = root + rot * (hand.position - root0.position);
                r.index1 = root + rot * (index1.position - root0.position);
                r.middle1 = root + rot * (middle1.position - root0.position);
                r.little1 = root + rot * (little1.position - root0.position);
                r.hipsPath = hips.ToArray();
                r.releaseYaw = Yaw(rot * Facing(anim));
            }
            if (r.reached && !handing && (leaving || now.shortNameHash != hash))
            {
                handing = true;
                r.endYaw = handYaw = Yaw(rot * Facing(anim));
                r.endTurn = Yaw(Facing(anim));
            }
            if (handing)
            {
                r.exitSwing = Mathf.Max(r.exitSwing, Mathf.Abs(Mathf.DeltaAngle(handYaw, Yaw(rot * Facing(anim)))));
                if (!play.IsInTransition(0))
                    break;
            }
        }
        return r;
    }

    private static float Yaw(Vector3 f) => Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;

    /// Length along the ground.
    public static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    /// The way his hips and shoulders face, flat on the ground.
    private static Vector3 Facing(Animator anim)
    {
        Vector3 Across(HumanBodyBones l, HumanBodyBones rt) =>
            anim.GetBoneTransform(rt).position - anim.GetBoneTransform(l).position;
        Vector3 right = Across(HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg).normalized +
                        Across(HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm).normalized;
        right.y = 0f;
        return Vector3.Cross(right.normalized, Vector3.up);
    }

    private static string Set(string text, string key, float value)
    {
        string v = value.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        var re = new Regex($"\"{key}\"\\s*:\\s*-?[0-9.eE+-]+");
        if (re.IsMatch(text))
            return re.Replace(text, $"\"{key}\": {v}", 1);
        int end = text.LastIndexOf('}');
        return text.Substring(0, end).TrimEnd() + $",\n  \"{key}\": {v}\n" + text.Substring(end);
    }
}
