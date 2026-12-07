using UnityEngine;

/// <summary>
/// A team-mate sitting on the dugout's bench: after the animator (and before HumanoidReach turns the
/// hands) the hips are set down on the seat, thighs forward and shins down to the floor, and the
/// hands rest on the thighs until his reach wants them (clapping). Everything above the hips stays
/// the animation's, so he breathes, looks and claps as he did standing. Every bone is set to where
/// it should be, not turned by an amount, so a frame the animator skips (culled) changes nothing.
/// </summary>
[DefaultExecutionOrder(-80)]
public class SeatedPose : MonoBehaviour
{
    /// The hip joint this far above the seat (a man sits on the flesh under it).
    private const float HipAboveSeat = 0.1f;

    private Transform hips;
    private readonly Transform[] thigh = new Transform[2], shin = new Transform[2], foot = new Transform[2];
    private readonly Transform[] upperArm = new Transform[2], foreArm = new Transform[2], hand = new Transform[2];
    private readonly Quaternion[] footFlat = new Quaternion[2];
    private HumanoidReach reach;
    private float hipHeight, ankle;

    /// Seat him: `seatHeight` is the bench's top above his feet. Call while he still stands.
    public void Sit(float seatHeight)
    {
        Animator a = GetComponent<Animator>();
        reach = GetComponent<HumanoidReach>();
        hips = a.GetBoneTransform(HumanBodyBones.Hips);
        for (int i = 0; i < 2; i++)
        {
            bool l = i == 0;
            thigh[i] = a.GetBoneTransform(l ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            shin[i] = a.GetBoneTransform(l ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            foot[i] = a.GetBoneTransform(l ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            upperArm[i] = a.GetBoneTransform(l ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            foreArm[i] = a.GetBoneTransform(l ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            hand[i] = a.GetBoneTransform(l ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            footFlat[i] = Quaternion.Inverse(transform.rotation) * foot[i].rotation;
        }
        ankle = Mathf.Clamp(foot[0].position.y - transform.position.y, 0.05f, 0.15f);
        hipHeight = seatHeight + HipAboveSeat;
    }

    private void LateUpdate()
    {
        if (hips == null)
            return;
        Vector3 up = transform.up, fwd = transform.forward;
        hips.position = transform.position + up * hipHeight;
        float free = 1f - (reach != null ? reach.SmoothedWeight : 0f);
        for (int i = 0; i < 2; i++)
        {
            Vector3 outward = transform.right * (i == 0 ? -1f : 1f);
            Aim(thigh[i], shin[i], fwd + outward * 0.14f, 1f);
            // The shin angled so the foot comes down flat on the floor.
            float length = Vector3.Distance(shin[i].position, foot[i].position);
            float drop = Mathf.Min(length, shin[i].position.y - transform.position.y - ankle);
            float along = Mathf.Sqrt(Mathf.Max(0f, length * length - drop * drop));
            Aim(shin[i], foot[i], fwd * along - up * drop, 1f);
            foot[i].rotation = transform.rotation * footFlat[i];
            Aim(upperArm[i], foreArm[i], -up + fwd * 0.3f + outward * 0.18f, free);
            Aim(foreArm[i], hand[i], fwd - up * 0.3f - outward * 0.12f, free);
        }
    }

    /// Turns `bone` so that `child` lies along `direction`, by `share` of the way.
    private static void Aim(Transform bone, Transform child, Vector3 direction, float share)
    {
        Quaternion turn = Quaternion.FromToRotation(child.position - bone.position, direction);
        bone.rotation = Quaternion.Slerp(Quaternion.identity, turn, share) * bone.rotation;
    }
}
