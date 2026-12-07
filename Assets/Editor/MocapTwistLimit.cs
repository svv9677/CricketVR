using UnityEditor;
using UnityEngine;

/// <summary>
/// A hand-made delivery's bowling arm kept inside what the humanoid retarget can pose, as the clip
/// imports (so a re-export from Blender gets it too). HandAnderson, seen from the front as the arm
/// snapping (2026-12-07):
///
///   * its forearm twist was keyed to a muscle of 2.3 (over 200 degrees) around the release: past
///     180 the avatar took it the other way round, and the forearm flipped half a turn in one frame
///     and back seven frames later;
///   * its forearm stretch went to 1.18, past straight: the elbow bent backwards 14 degrees at the
///     release and straightened again, a sideways kick of the hand.
///
/// Only the bowling arm (the clip's right; a left-armer plays its mirror). Timing, the swing of the
/// upper arm and the rest of the action are the clip's own.
/// </summary>
public sealed class MocapTwistLimit : AssetPostprocessor
{
    /// Untouched up to Knee (muscle units); eased toward, never past, Most.
    public const float TwistKnee = 0.9f, TwistMost = 1.5f, StretchKnee = 0.98f, StretchMost = 1.04f;

    public static float Limit(float muscle, float knee, float most)
    {
        float over = Mathf.Abs(muscle) - knee;
        if (over <= 0f)
            return muscle;
        return Mathf.Sign(muscle) * (knee + (most - knee) * (float)System.Math.Tanh(over / (most - knee)));
    }

    public override uint GetVersion() => 3;

    private void OnPostprocessAnimation(GameObject root, AnimationClip clip)
    {
        if (!assetPath.StartsWith(MocapBowlerImport.Folder))
            return;
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
        {
            if (binding.propertyName == "Right Forearm Twist In-Out")
                LimitCurve(clip, binding, TwistKnee, TwistMost);
            else if (binding.propertyName == "Right Forearm Stretch")
                LimitCurve(clip, binding, StretchKnee, StretchMost);
        }
    }

    private static void LimitCurve(AnimationClip clip, EditorCurveBinding binding, float knee, float most)
    {
        Keyframe[] keys = AnimationUtility.GetEditorCurve(clip, binding).keys;
        bool changed = false;
        for (int i = 0; i < keys.Length; i++)
        {
            float v = Limit(keys[i].value, knee, most);
            changed |= v != keys[i].value;
            keys[i].value = v;
        }
        if (!changed)
            return;
        var limited = new AnimationCurve(keys);
        for (int i = 0; i < keys.Length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(limited, i, AnimationUtility.TangentMode.ClampedAuto);
            AnimationUtility.SetKeyRightTangentMode(limited, i, AnimationUtility.TangentMode.ClampedAuto);
        }
        AnimationUtility.SetEditorCurve(clip, binding, limited);
    }
}
