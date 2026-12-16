using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// What the batter's eyes are given to draw, counted the same way every time so two builds can be
/// compared. In Play mode in the match scene, between balls:
///   RenderBudget.Eye();                       the batter's eyes, looking at the bowler, headset-wide
///   RenderBudget.Field(eSwingType.LegSpin);   the field for that bowler
///   ...a second later (PersonLod has chosen)  RenderBudget.Count()
///
/// Counts renderers inside the view (triangles, and draws as one a submesh) and, apart, the shadow
/// casters within the shadow distance. Not GPU time: that only the headset can say.
/// </summary>
public static class RenderBudget
{
    /// The headset's view, near enough: PersonLod treats a camera this wide as unzoomed.
    private const float Fov = 93f;

    public static void Eye(float yaw = 0f)
    {
        Camera cam = Camera.main;
        cam.fieldOfView = Fov;
        cam.aspect = 1f;
        cam.transform.SetPositionAndRotation(new Vector3(10.2f, 1.7f, 0f), Quaternion.Euler(8f, -90f + yaw, 0f));
    }

    public static string Field(eSwingType bowler)
    {
        Main.Instance.swingType = bowler;
        // The captain draws his plan at random: the same one every time (seed 1 gives spin its slip,
        // silly point and short leg).
        Random.InitState(FieldSets.IsSpin(bowler) ? 1 : 7);
        var captain = Object.FindFirstObjectByType<FieldCaptain>();
        typeof(FieldCaptain).GetMethod("Set", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Invoke(captain, new object[] { true, true });
        // The keeper up or back for him, as the HUD puts him.
        typeof(HUD).GetMethod("UpdateKeeperPosition", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .Invoke(HUD.Instance, null);
        var s = new StringBuilder($"{bowler} {captain.CurrentAggression}:");
        foreach (AnimatedFielder f in AnimatedFielder.All)
            s.Append($" {captain.PositionName(f)} ({f.StartPosition.x:F0},{f.StartPosition.z:F0});");
        return s.ToString();
    }

    /// The venue for the next load, and the match scene loaded again.
    public static void Load(eVenue venue)
    {
        MatchSetup.Venue = venue;
        UnityEngine.SceneManagement.SceneManager.LoadScene("CricketVR");
    }

    /// The people as they were drawn before 2026-12-07, on the same frame, for the "before" count:
    /// by distance alone, three meshes, lashes casting, the keeper's body never swapped. PersonLod
    /// is left off; switch it on again (Now) afterwards.
    public static void Before()
    {
        Object.FindFirstObjectByType<PersonLod>().enabled = false;
        var table = Resources.Load<PersonLodTable>(PersonLodTable.ResourceName);
        foreach (SkinnedMeshRenderer r in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
        {
            if (r.sharedMesh.name.EndsWith("Eyelashes") && r.transform.root.name != "Replay Stage")
                r.shadowCastingMode = ShadowCastingMode.On;
            int i = table.Find(r.sharedMesh);
            if (i < 0)
                continue;
            float d = Vector3.Distance(Camera.main.transform.position, r.bounds.center);
            r.sharedMesh = d <= PersonLod.MidBeyond || table.full[i].name.EndsWith("NoHands") ? table.full[i]
                         : d <= PersonLod.FarBeyond ? table.mid[i] : table.far[i];
        }
    }

    public static void Now() => Object.FindFirstObjectByType<PersonLod>(FindObjectsInactive.Include).enabled = true;

    /// Count(), and the picture of it.
    public static string Shot(string name)
    {
        Transform eye = Camera.main.transform;
        SceneSnap.Render(eye.position, eye.position + eye.forward, Fov, $"Captures/perf/{name}.png", 1440, 1440);
        return $"{name}: {Count()}";
    }

    public static string Count()
    {
        Camera cam = Camera.main;
        Plane[] view = GeometryUtility.CalculateFrustumPlanes(cam);
        var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        float reach = pipeline.shadowDistance;
        long tris = 0, shadowTris = 0, skinned = 0;
        int draws = 0, shadowDraws = 0, casters = 0;
        var materials = new System.Collections.Generic.HashSet<Material>();
        foreach (Renderer r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || r.forceRenderingOff)
                continue;
            Mesh mesh = r is SkinnedMeshRenderer skin ? skin.sharedMesh : r.TryGetComponent(out MeshFilter f) ? f.sharedMesh : null;
            if (mesh == null)
                continue;
            long t = 0;
            for (int i = 0; i < mesh.subMeshCount; i++)
                t += mesh.GetIndexCount(i) / 3;
            bool seen = (cam.cullingMask & (1 << r.gameObject.layer)) != 0 && GeometryUtility.TestPlanesAABB(view, r.bounds);
            bool casts = r.shadowCastingMode != ShadowCastingMode.Off && r.bounds.SqrDistance(cam.transform.position) < reach * reach;
            if (seen)
            {
                tris += t;
                draws += mesh.subMeshCount;
                foreach (Material m in r.sharedMaterials)
                    materials.Add(m);
            }
            if (casts)
            {
                casters++;
                shadowTris += t;
                shadowDraws += mesh.subMeshCount;
            }
            if (r is SkinnedMeshRenderer && (seen || casts))
                skinned += mesh.vertexCount;
        }
        return $"view {tris / 1000f:F0}k tris, {draws} draws, {materials.Count} materials; " +
               $"shadow {casters} casters, {shadowTris / 1000f:F0}k tris, {shadowDraws} draws; skinned {skinned / 1000f:F0}k verts";
    }
}
