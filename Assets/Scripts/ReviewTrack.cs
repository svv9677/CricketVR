using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Ball tracking's lines: where the ball went (red) and where it was going (blue), with a mark where it
/// pitched and one where it hit him. World space, seen by the replay's camera alone in the headset
/// (Show, around its render) and by the only camera on the laptop. Made by ReviewScreenBuilder.
/// </summary>
public class ReviewTrack : MonoBehaviour
{
    [SerializeField] private LineRenderer path, ahead;
    [SerializeField] private Renderer hit;
    [Tooltip("On the laptop the lines are simply on; in the headset only the replay's camera may see them.")]
    [SerializeField] private bool alwaysSeen;

    private Vector3[] pathPoints = new Vector3[0], aheadPoints = new Vector3[0];

    private void Awake()
    {
        Clear();
        Show(alwaysSeen);
    }

    public void Clear()
    {
        path.positionCount = ahead.positionCount = 0;
        hit.enabled = false;
    }

    public void Set(List<Vector3> been, List<Vector3> going)
    {
        Clear();
        pathPoints = been.ToArray();
        aheadPoints = going.ToArray();
        if (pathPoints.Length > 0)
            hit.transform.position = pathPoints[pathPoints.Length - 1];
    }

    /// The path up to `share` of the way to the pad (0 to 1).
    public void Follow(float share)
    {
        Draw(path, pathPoints, share);
        if (share >= 1f && pathPoints.Length > 0)
            hit.enabled = true;
    }

    /// Where it was going, `share` of the way to the stumps.
    public void Reveal(float share) => Draw(ahead, aheadPoints, share);

    private static void Draw(LineRenderer line, Vector3[] points, float share)
    {
        int n = PointsShown(points.Length, share);
        line.positionCount = n;
        for (int i = 0; i < n; i++)
            line.SetPosition(i, points[i]);
    }

    /// None at all until there is a line to draw.
    public static int PointsShown(int of, float share)
    {
        int n = Mathf.RoundToInt(of * Mathf.Clamp01(share));
        return n < 2 ? 0 : n;
    }

    public void Show(bool on)
    {
        path.forceRenderingOff = ahead.forceRenderingOff = hit.forceRenderingOff = !on;
    }
}
