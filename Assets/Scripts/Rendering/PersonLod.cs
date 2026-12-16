using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// People further away are drawn with lighter meshes (PersonLodTable): beyond MidBeyond about
/// two fifths of the triangles, beyond FarBeyond under a fifth, swapped back as they come close.
///
/// Measured 2026-11-11 in a match, from the batter's eyes (CricketVR.unity, packed stadium): facing
/// the bowler 787k triangles were in view and 219k more drawn into the shadow map, facing the
/// keeper 272k and 146k. Almost all of it is people, ~48k triangles each and skinned every frame,
/// and facing the bowler there are about fourteen of them against three or four behind ("only
/// when I look forward, at the bowler, it becomes very laggy"). The crowd stands are ~7k.
///
/// Distance is from the nearest camera drawing the scene; a zoomed one counts as nearer by its
/// zoom. Not the replay's camera (ReplayLens): its long lens made everyone "near", the live players
/// too, and as it is on only for the frames it films, the meshes swapped back and forth many times a
/// second. Its stand-ins keep one light mesh (ReplayActors) and are left alone. Each step back to a heavier mesh waits until Return metres
/// nearer than the step out, so someone standing at the line does not flick between the two.
/// Only the mesh changes: bones, materials and animation are the renderer's own.
///
/// Since 2026-12-07 where the head is turned counts too (the headset runs out of GPU time, worst
/// with the spin field's men a few metres away): someone well to the side of the gaze, where the
/// lenses and foveation blur everything, gets the next lighter mesh, and someone out of view (the
/// keeper and slips behind) the far one - they still cost their shadow and skinning. Beyond
/// TinyBeyond, where a man is a few dozen pixels, a fourth and lightest mesh.
///
/// On the Systems object of Splash, CricketVR and Nets (until 2026-11-15 one was made in code and
/// kept across scenes).
/// </summary>
public class PersonLod : MonoBehaviour
{
    /// Beyond these (effective metres) the mid and the far mesh.
    public const float MidBeyond = 12f, FarBeyond = 25f, TinyBeyond = 38f;
    private const float Return = 1.5f;
    /// Degrees from the gaze to a person's nearest edge: beyond Periphery one mesh lighter, beyond
    /// OutOfView (the headset sees about 50 to the side) the far one. Coming back waits ReturnAngle.
    public const float Periphery = 40f, OutOfView = 70f;
    private const float ReturnAngle = 5f;
    /// Half a person's height (m): how far their edge is from their middle.
    private const float HalfPerson = 0.9f;
    /// How often the scene is searched for people (new ones appear: fielder looks, replay stand-ins).
    private const float RescanSeconds = 1f;
    /// The field of view a camera counts as unzoomed at (the headset's is about this).
    private const float PlainFov = 90f;

    private class Person
    {
        public SkinnedMeshRenderer skin;
        public Mesh[] meshes;       // full, mid, far, tiny
        public int distance, zone;
    }

    /// The replay's camera (CameraReplay): it has no say in anyone's mesh.
    public static Camera ReplayLens;

    [Tooltip("Resources/" + PersonLodTable.ResourceName + ": each person mesh with its lighter ones.")]
    [SerializeField] private PersonLodTable table;
    private readonly List<Person> people = new List<Person>();
    private readonly HashSet<SkinnedMeshRenderer> known = new HashSet<SkinnedMeshRenderer>();
    private Camera[] cameras = new Camera[8];
    private float rescanAt;

    private void LateUpdate()
    {
        if (Time.unscaledTime >= rescanAt)
        {
            rescanAt = Time.unscaledTime + RescanSeconds;
            Rescan();
        }
        int count = Camera.allCamerasCount;
        if (cameras.Length < count)
            cameras = new Camera[count * 2];
        count = Camera.GetAllCameras(cameras);
        for (int i = people.Count - 1; i >= 0; i--)
        {
            Person p = people[i];
            if (p.skin == null)
            {
                known.Remove(p.skin);
                people.RemoveAt(i);
                continue;
            }
            View(p.skin.bounds.center, count, out float d, out float angle);
            p.distance = Level(p.distance, d);
            p.zone = Zone(p.zone, angle);
            Mesh want = p.meshes[Drawn(p.distance, p.zone)];
            if (want != p.skin.sharedMesh)
                p.skin.sharedMesh = want;
        }
    }

    /// 0 full, 1 mid, 2 far, 3 tiny: the level for someone `d` effective metres away who is at `now`.
    public static int Level(int now, float d)
    {
        int wanted = d > TinyBeyond ? 3 : d > FarBeyond ? 2 : d > MidBeyond ? 1 : 0;
        if (wanted >= now)
            return wanted;
        // Coming nearer: only once clearly inside the line.
        if (now == 3 && d > TinyBeyond - Return)
            return 3;
        if (now >= 2 && d > FarBeyond - Return)
            return 2;
        return d > MidBeyond - Return ? 1 : 0;
    }

    /// 0 ahead, 1 to the side, 2 out of view: for an edge `angle` degrees off the gaze.
    public static int Zone(int now, float angle)
    {
        int wanted = angle > OutOfView ? 2 : angle > Periphery ? 1 : 0;
        if (wanted >= now)
            return wanted;
        if (now == 2 && angle > OutOfView - ReturnAngle)
            return 2;
        return angle > Periphery - ReturnAngle ? 1 : 0;
    }

    /// The mesh drawn for a distance level seen in a zone.
    public static int Drawn(int distance, int zone) =>
        zone == 0 ? distance : zone == 1 ? Mathf.Max(distance, Mathf.Min(distance + 1, 2)) : Mathf.Max(distance, 2);

    /// Metres to the nearest camera drawing the scene (shortened by its zoom), and the least angle
    /// off any camera's gaze.
    private void View(Vector3 at, int count, out float distance, out float angle)
    {
        distance = float.PositiveInfinity;
        angle = 180f;
        for (int c = 0; c < count; c++)
        {
            Camera cam = cameras[c];
            if (cam == null || cam == ReplayLens || !cam.isActiveAndEnabled)
                continue;
            Vector3 to = at - cam.transform.position;
            float d = to.magnitude;
            float half = Mathf.Asin(Mathf.Min(1f, HalfPerson / Mathf.Max(d, 1e-3f))) * Mathf.Rad2Deg;
            angle = Mathf.Min(angle, Mathf.Max(0f, Vector3.Angle(cam.transform.forward, to) - half));
            if (!cam.stereoEnabled && cam.fieldOfView < PlainFov)
                d *= Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(PlainFov * 0.5f * Mathf.Deg2Rad);
            distance = Mathf.Min(distance, d);
        }
    }

    private void Rescan()
    {
        known.RemoveWhere(s => s == null);
        foreach (SkinnedMeshRenderer skin in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
        {
            if (known.Contains(skin) || skin.transform.root.name == ReplayActors.StageName)
                continue;
            // Lashes cast nothing anyone can see: one draw less a person in the shadow map.
            if (skin.sharedMesh != null && skin.sharedMesh.name.EndsWith("Eyelashes"))
                skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            int at = table.Find(skin.sharedMesh);
            if (at < 0)
                continue;
            known.Add(skin);
            people.Add(new Person
            {
                skin = skin,
                meshes = new[] { table.full[at], table.mid[at], table.far[at], table.tiny[at] },
            });
        }
    }
}
