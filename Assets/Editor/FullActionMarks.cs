using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

/// <summary>
/// Where each full-length action (MocapDelivery: a sidecar with <c>full_action</c>) takes his front
/// toe by the release, measured as the game plays it: the bowling controller on the real Bowler
/// prefab, from Idle into the clip on its Action (the blend and the clip offset included), root
/// motion summed from the start. Writes <c>toe_forward</c> / <c>toe_right</c> into each sidecar, as a
/// right-armer bowls the clip, so MocapDelivery.FullMark puts his front toe on the popping crease.
///
/// Until 2026-12-18 these were measured by hand (MocapMalinga) or taken from the capture's export,
/// which measured in the bowler's own first facing: with the clip's original orientation kept on
/// import, the game moves him in the capture's frame, and for a run-up at an angle the two differ by
/// metres. Re-run after any clip, sidecar or controller change (CricketVR > Bowling > Measure Full
/// Action Marks); it also logs the left-armer's numbers, which should be the mirror image.
/// Edit mode only: the transform does not move outside play mode, so root motion is summed here.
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
    }

    [MenuItem("CricketVR/Bowling/Measure Full Action Marks")]
    public static void MeasureAll()
    {
        var sb = new StringBuilder("[FullActionMarks] front toe at the release from his mark, played from Idle (x his right, z forward):\n");
        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { MocapBowlerImport.Folder.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            MocapBowlerImport.Sidecar side = MocapBowlerImport.ReadSidecar(path);
            if (side == null || !side.full_action)
                continue;
            string name = Path.GetFileNameWithoutExtension(path);
            Result right = Measure(name, side, false), left = Measure(name, side, true);
            if (!right.reached)
            {
                sb.AppendLine($"  {name}: never reached its release from Idle (Action {side.action}): not written");
                continue;
            }
            Write(Path.ChangeExtension(path, ".mocap.json"), right.frontToe.z, right.frontToe.x);
            sb.AppendLine($"  {name}: toe {right.frontToe.z:F3} forward, {right.frontToe.x:F3} right; hand {right.hand.x:F2} right; " +
                          $"release {right.releaseAt:F2} s | left-armer toe {left.frontToe.z:F3}, {left.frontToe.x:F3}");
        }
        AssetDatabase.Refresh();
        MocapDelivery.Reload();
        Debug.Log(sb.ToString());
    }

    public static Result Measure(string clipName, MocapBowlerImport.Sidecar side, bool leftArm)
    {
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(BowlerMirrorSetup.ControllerPath);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Prefabs/Bowler.prefab");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        PlayableGraph graph = PlayableGraph.Create("FullActionMarks");
        var r = new Result { clip = clipName, leftArm = leftArm };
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
            const float dt = 1f / 240f;
            for (int i = 0; i < 120; i++)        // half a second in Idle, as he stands at his mark
                graph.Evaluate(dt);

            // The game puts him on his mark here (AnimatedBowler.StartBowling) and sets the Action.
            play.SetInteger("Action", side.action);
            int hash = Animator.StringToHash(clipName);
            float release = side.release_frame / (float)Mathf.Max(1, side.frames - 1);
            Transform toe = anim.GetBoneTransform(leftArm ? HumanBodyBones.RightToes : HumanBodyBones.LeftToes);
            Transform hand = anim.GetBoneTransform(leftArm ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Vector3 root = Vector3.zero;
            Quaternion rot = Quaternion.identity;
            float limit = side.frames / Mathf.Max(1f, side.fps) / Mathf.Max(0.1f, side.state_speed) + 2f;
            for (float t = 0f; t < limit; t += dt)
            {
                graph.Evaluate(dt);
                root += rot * anim.deltaPosition;
                rot = anim.deltaRotation * rot;
                AnimatorStateInfo now = play.GetCurrentAnimatorStateInfo(0);
                if (now.shortNameHash == hash && now.normalizedTime >= release)
                {
                    r.reached = true;
                    r.releaseAt = t + dt;
                    r.frontToe = root + rot * (toe.position - go.transform.position);
                    r.hand = root + rot * (hand.position - go.transform.position);
                    break;
                }
            }
            return r;
        }
        finally
        {
            graph.Destroy();
            Object.DestroyImmediate(go);
        }
    }

    /// The sidecar's toe_forward / toe_right replaced in place (every other field as it was).
    private static void Write(string json, float forward, float right)
    {
        string text = File.ReadAllText(json);
        text = Set(text, "toe_forward", forward);
        text = Set(text, "toe_right", right);
        File.WriteAllText(json, text);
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
