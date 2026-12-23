using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The two running batters in the replay (2026-12-23). They come on just after the scene starts
/// (RunView), after the other stand-ins are made, and are recorded on a track of their own
/// (ShotRecording.Runners), so the poses of the rest, and every saved clip of them, keep their layout.
/// Without this the third umpire was shown the batters wherever they stood by then, not the run out.
///
/// While one is out of sight in the game he is recorded far below the ground, and stays there in the
/// replay. While the player is being drawn as a runner, the loose helmet and bat that stand for him
/// (ReplayActors.Apply) are put away; so is a career's own partner, whom the runner replaces.
/// </summary>
public sealed partial class ReplayActors
{
    private const float Below = -100f;
    /// The helmet is this runner's if it is this near him, across the ground.
    private const float His = 0.8f;

    private RunnerFigure[] runners = new RunnerFigure[0];
    private Transform[] runnerStand;
    private readonly List<Transform> runnerBones = new List<Transform>(), runnerBoneStand = new List<Transform>();
    private readonly List<Transform> runnerMoves = new List<Transform>(), runnerMoveStand = new List<Transform>();

    public int RunnerRotations => runners.Length + runnerBones.Count;
    public int RunnerPositions => runners.Length + runnerMoves.Count;

    /// Both must be on and in sight as this is called.
    public void AddRunners(params RunnerFigure[] figures)
    {
        runners = figures;
        runnerStand = new Transform[figures.Length];
        var skip = new HashSet<Transform>();
        for (int i = 0; i < figures.Length; i++)
        {
            Transform root = figures[i].transform;
            var map = new Dictionary<Transform, Transform>();
            runnerStand[i] = ReplayStandIns.CopyTree(root, stage.transform, skip, map);
            Transform hips = figures[i].GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Hips);
            var seen = new HashSet<Transform>();
            foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                foreach (Transform bone in skin.bones)
                    if (bone != null && bone != root && map.ContainsKey(bone) && seen.Add(bone))
                        Track(bone, map[bone], bone == hips);
            Track(figures[i].Bat, map[figures[i].Bat], true);
            int from = stand.Count;
            AddRenderers(root, map);
            for (int k = from; k < stand.Count; k++)
                stand[k].forceRenderingOff = true;
        }
    }

    private void Track(Transform live, Transform copy, bool moves)
    {
        runnerBones.Add(live);
        runnerBoneStand.Add(copy);
        if (!moves)
            return;
        runnerMoves.Add(live);
        runnerMoveStand.Add(copy);
    }

    public void CaptureRunners(PoseTrack poses, int slot)
    {
        int n = runners.Length, r = slot * poses.Rotations, p = slot * poses.Positions;
        for (int i = 0; i < n; i++)
        {
            runners[i].transform.GetPositionAndRotation(out poses.positions[p + i], out poses.rotations[r + i]);
            if (!runners[i].Shown)
                poses.positions[p + i].y = Below;
        }
        for (int i = 0; i < runnerBones.Count; i++)
            poses.rotations[r + n + i] = runnerBones[i].localRotation;
        for (int i = 0; i < runnerMoves.Count; i++)
            poses.positions[p + n + i] = runnerMoves[i].localPosition;
    }

    private void ApplyRunners(ShotRecording shot, float time)
    {
        PoseTrack poses = shot.Runners;
        int n = runners.Length;
        if (n == 0)
            return;
        if (poses == null || poses.Rotations != RunnerRotations || !poses.Locate(shot.SinceBegin(time), out int a, out int b, out float f))
        {
            // A saved clip has none: as it was before they were recorded, but for the live ones.
            foreach (Transform t in runnerStand)
                t.localPosition = Vector3.up * Below;
            return;
        }
        int ra = a * poses.Rotations, rb = b * poses.Rotations, pa = a * poses.Positions, pb = b * poses.Positions;
        bool both = true;
        for (int i = 0; i < n; i++)
        {
            Vector3 at = Blend(poses.positions[pa + i], poses.positions[pb + i], f);
            runnerStand[i].SetLocalPositionAndRotation(at, Quaternion.Slerp(poses.rotations[ra + i], poses.rotations[rb + i], f));
            both &= at.y > Below * 0.5f;
            if (at.y > Below * 0.5f && headStand != null && Across(headStand.position - at) < His)
            {
                headStand.position = Vector3.up * Below;
                if (batStand != null)
                    batStand.localScale = Vector3.zero;
            }
        }
        for (int i = 0; i < runnerBones.Count; i++)
            runnerBoneStand[i].localRotation = Quaternion.Slerp(poses.rotations[ra + n + i], poses.rotations[rb + n + i], f);
        for (int i = 0; i < runnerMoves.Count; i++)
            runnerMoveStand[i].localPosition = Vector3.LerpUnclamped(poses.positions[pa + n + i], poses.positions[pb + n + i], f);
        if (both)
            PutPartnerAway();
    }

    /// A career's partner, standing where he stood when the run began.
    private void PutPartnerAway()
    {
        PartnerBatter partner = PartnerBatter.Instance;
        if (partner == null)
            return;
        for (int i = 0; i < wholeLive.Count; i++)
            if (wholeLive[i] == partner.transform || wholeLive[i] == partner.BatTransform)
                wholeStand[i].localPosition = Vector3.up * Below;
    }

    /// Between two poses; but coming into sight or going out of it he is in one place or the other.
    public static Vector3 Blend(Vector3 a, Vector3 b, float f) =>
        a.y < Below * 0.5f != b.y < Below * 0.5f ? (f < 0.5f ? a : b) : Vector3.LerpUnclamped(a, b, f);

    private static float Across(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}
