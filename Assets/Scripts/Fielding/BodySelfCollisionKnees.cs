using UnityEngine;

/// <summary>
/// Arms through knees (2026-12-07: "their elbows and arms go through their knees"): bent for a ball
/// on the ground, a forearm crossed a knee by up to 10 cm, and the arm cannot be moved while the
/// hands are on the ball. So the knee moves, as a fielder's does: swung round the hip-to-ankle line
/// - the foot stays where it is - by the least that clears both arms, outward by preference.
/// </summary>
public partial class BodySelfCollision
{
    private static readonly float[] KneeSwings = { 8f, 16f, 24f, 32f, 42f, 52f, 64f };
    /// Degrees a second the knee settles back.
    private const float KneeClose = 150f;

    private class Knee
    {
        public float swing;
        public Quaternion lastOut;
        public bool posed;
    }

    private readonly Knee leftKnee = new Knee(), rightKnee = new Knee();
    private readonly Vector3[] armPoints = new Vector3[14];

    /// Deepest the arms are left in a leg this frame (metres; checks).
    public float LastKneeDepth { get; private set; }

    private void ForgetKnees()
    {
        leftKnee.swing = rightKnee.swing = 0f;
        leftKnee.posed = rightKnee.posed = false;
    }

    private void OpenKnees()
    {
        if (lKnee == null || rKnee == null || lFoot == null || rFoot == null)
            return;
        LastKneeDepth = 0f;
        int n = 0;
        ArmPoints(left, ref n);
        ArmPoints(right, ref n);
        Vector3 mid = (lThigh.position + rThigh.position) * 0.5f;
        Vector3 toRight = rThigh.position - lThigh.position;
        Open(leftKnee, lThigh, lKnee, lFoot, mid, -toRight, n);
        Open(rightKnee, rThigh, rKnee, rFoot, mid, toRight, n);
    }

    private void ArmPoints(Arm arm, ref int n)
    {
        if (arm.upper == null || arm.lower == null || arm.hand == null)
            return;
        Vector3 e = arm.lower.position, w = arm.hand.position;
        armPoints[n++] = Vector3.Lerp(arm.upper.position, e, 0.75f);
        for (int i = 0; i <= 4; i++)
            armPoints[n++] = Vector3.Lerp(e, w, i * 0.25f);
        armPoints[n++] = HandTip(arm);
    }

    private void Open(Knee knee, Transform thigh, Transform shin, Transform foot, Vector3 mid, Vector3 outward, int n)
    {
        // Not posed afresh by the animator (culled): what was done last frame is still there.
        if (knee.posed && thigh.localRotation == knee.lastOut)
            return;
        Vector3 hip = thigh.position, k = shin.position, ankle = foot.position;
        Vector3 axis = ankle - hip;
        if (axis.sqrMagnitude < 1e-6f)
            return;
        axis.Normalize();
        float side = Vector3.Dot(Vector3.Cross(axis, k - hip), outward) >= 0f ? 1f : -1f;
        float wanted = 0f, best = LegDepth(hip, k, ankle, n);
        if (best > Slack)
        {
            foreach (float a in KneeSwings)
            {
                foreach (float sign in Signs)
                {
                    float cand = a * sign * side;
                    float d = LegDepth(hip, hip + Quaternion.AngleAxis(cand, axis) * (k - hip), ankle, n);
                    if (d < best - 1e-3f)
                    {
                        best = d;
                        wanted = cand;
                    }
                }
                if (best <= Slack)
                    break;
            }
        }
        // In the leg: out of it at once, as the arm is (easing there left the arm in the knee for the
        // frames it took). Clear again: settled back gently.
        knee.swing = Mathf.Abs(wanted) > 0.01f ? wanted : Mathf.MoveTowards(knee.swing, 0f, KneeClose * Time.deltaTime);
        if (Mathf.Abs(wanted) <= 0.01f && LegDepth(hip, hip + Quaternion.AngleAxis(knee.swing, axis) * (k - hip), ankle, n) > Slack)
            knee.swing = 0f;
        if (Mathf.Abs(knee.swing) > 0.01f)
        {
            Quaternion footWas = foot.rotation;
            thigh.rotation = Quaternion.AngleAxis(knee.swing, axis) * thigh.rotation;
            foot.rotation = footWas;
        }
        // Only what was turned is remembered: a leg held still and left alone is looked at again.
        knee.posed = Mathf.Abs(knee.swing) > 0.01f;
        knee.lastOut = thigh.localRotation;
        LastKneeDepth = Mathf.Max(LastKneeDepth, LegDepth(thigh.position, shin.position, foot.position, n));
    }

    /// Deepest any of the arms' points is inside this leg with its knee there (metres).
    private float LegDepth(Vector3 hip, Vector3 knee, Vector3 ankle, int n)
    {
        float worst = 0f;
        for (int i = 0; i < n; i++)
        {
            float thighDepth = (ThighR + ForearmR) * scale - FromSegment(armPoints[i], hip, knee);
            float shinDepth = (ShinR + 0.01f + ForearmR) * scale - FromSegment(armPoints[i], knee, ankle);
            worst = Mathf.Max(worst, Mathf.Max(thighDepth, shinDepth));
        }
        return worst;
    }

    private static float FromSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
        return Vector3.Distance(p, a + ab * t);
    }
}
