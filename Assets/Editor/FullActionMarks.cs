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
///   start_yaw_deg         how far to his right of straight ahead he faces where the clip starts
///                         (along his run-up), with no turn on import. His mark faces that way
///                         (MocapDelivery.FullMark), so he does not turn on the spot from Idle.
///   root_yaw_offset_deg   the clip's turn on import that cancels it (its sign found by measuring
///                         twice), so the run-up still goes where it was captured.
///   toe_forward/right     his front toe at the release, in that facing, as a right-armer bowls it.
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
        /// Degrees to his right of +z that his body faces once the blend from Idle is done.
        public float entryYaw;
    }

    [MenuItem("CricketVR/Bowling/Measure Full Action Marks")]
    public static void MeasureAll()
    {
        var sb = new StringBuilder("[FullActionMarks] facing where the clip starts and front toe at the release, from his mark (x his right, z forward):\n");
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

    /// One clip: the turn that faces him straight ahead where it starts, then where his toe goes.
    private static string MeasureOne(string path, MocapBowlerImport.Sidecar side)
    {
        string name = Path.GetFileNameWithoutExtension(path), json = Path.ChangeExtension(path, ".mocap.json");
        float y0 = Turned(path, json, name, side, 0f);
        float offset = 0f;
        if (Mathf.Abs(y0) >= 1f)
        {
            float first = -y0, y1 = Turned(path, json, name, side, first);
            float k = (y1 - y0) / first;          // how his facing answers the import's turn: +-1
            offset = Mathf.Abs(k) > 0.5f ? -y0 / k : first;
            Turned(path, json, name, side, offset);
        }
        Result right = Measure(name, side, false), left = Measure(name, side, true);
        if (!right.reached)
            return $"{name}: never reached its release from Idle (Action {side.action}): not written";
        string text = File.ReadAllText(json);
        text = Set(text, "start_yaw_deg", y0);
        text = Set(text, "root_yaw_offset_deg", offset);
        text = Set(text, "toe_forward", right.frontToe.z);
        text = Set(text, "toe_right", right.frontToe.x);
        File.WriteAllText(json, text);
        return $"{name}: faces {y0:F1} deg right at the start, turned {offset:F1} on import (now {right.entryYaw:F1}); " +
               $"toe {right.frontToe.z:F3} forward, {right.frontToe.x:F3} right; hand {right.hand.x:F2} right; release {right.releaseAt:F2} s" +
               $" | left-armer: faces {left.entryYaw:F1}, toe {left.frontToe.z:F3}, {left.frontToe.x:F3}";
    }

    /// The clip imported with this turn, and how far to his right he then faces where it starts.
    private static float Turned(string path, string json, string name, MocapBowlerImport.Sidecar side, float offset)
    {
        File.WriteAllText(json, Set(File.ReadAllText(json), "root_yaw_offset_deg", offset));
        MocapBowlerImport.Configure(path);
        return Measure(name, side, false).entryYaw;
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
        Vector3 root = Vector3.zero;
        Quaternion rot = Quaternion.identity;
        float settled = side.blend + 0.1f, limit = side.frames / Mathf.Max(1f, side.fps) / Mathf.Max(0.1f, side.state_speed) + 2f;
        bool faced = false;
        for (float t = 0f; t < limit; t += Step)
        {
            graph.Evaluate(Step);
            root += rot * anim.deltaPosition;
            rot = anim.deltaRotation * rot;
            if (!faced && t + Step >= settled)
            {
                faced = true;
                Vector3 f = rot * Facing(anim);
                r.entryYaw = Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg;
            }
            AnimatorStateInfo now = play.GetCurrentAnimatorStateInfo(0);
            if (now.shortNameHash == hash && now.normalizedTime >= release)
            {
                r.reached = true;
                r.releaseAt = t + Step;
                r.frontToe = root + rot * (toe.position - root0.position);
                r.hand = root + rot * (hand.position - root0.position);
                break;
            }
        }
        return r;
    }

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
