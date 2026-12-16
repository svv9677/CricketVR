using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Builds the stadium's dugout (Stadium > Dugout: one static mesh, three unlit materials, no shadows
/// or colliders) and takes the one hoarding that stood there out of a copy of its board mesh. The
/// stadium FBX is not changed.
/// </summary>
public static class DugoutBuilder
{
    private const string Folder = SceneObjectAssets.GeneratedFolder + "/Dugout";
    private const string Boards = "NMD_stD_ASP_paint_0";
    /// Boards whose middle is within this many degrees of the dugout's bearing are taken out.
    private const float CutWithin = 5f;

    [MenuItem("CricketVR/Scene Objects/Build Dugout")]
    public static void Build()
    {
        Scene scene = SceneObjectAssets.Open(StadiumBuilderUtil.MatchScene);
        GameObject stadium = SceneObjectAssets.Root(scene, "Stadium");
        CutBoard(stadium);
        CutReplayBoard(stadium);
        Transform old = stadium.transform.Find(Dugout.ObjectName);
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        var go = new GameObject(Dugout.ObjectName);
        go.transform.SetParent(stadium.transform, false);
        go.transform.SetPositionAndRotation(Dugout.Out * Dugout.BenchRadius + Vector3.up * BallFlight.OutfieldY,
                                            Quaternion.LookRotation(-Dugout.Out, Vector3.up));
        // Built in metres: the Stadium root is scaled.
        Vector3 scale = stadium.transform.lossyScale;
        go.transform.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
        go.AddComponent<MeshFilter>().sharedMesh = SceneObjectAssets.Save(Shape(), Folder + "/Dugout.asset");
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = new[]
        {
            Flat("Dugout Roof", new Color(0.06f, 0.12f, 0.3f)),
            Flat("Dugout Wall", new Color(0.07f, 0.08f, 0.11f)),
            Flat("Dugout Bench", new Color(0.33f, 0.35f, 0.4f)),
        };
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        renderer.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        // Not Batching Static: it turns with the ground at the change of ends (EndChange).
        GameObjectUtility.SetStaticEditorFlags(go, 0);
        SceneObjectAssets.Save(scene);
        Debug.Log($"[DugoutBuilder] Dugout built at bearing {Dugout.Bearing}.");
    }

    /// The brown backing the replay screen used to stand on: its own 20 triangles of the banner mesh,
    /// high on the stand, taken out of a copy of it.
    private static void CutReplayBoard(GameObject stadium)
    {
        var where = new Bounds(new Vector3(32.4f, 31.8f, -71.5f), new Vector3(21f, 10.5f, 11f));
        foreach (MeshFilter filter in stadium.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name != "NMD_stD_banner_0")
                continue;
            MeshFilter source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(filter);
            Mesh original = source != null ? source.sharedMesh : filter.sharedMesh;
            Mesh cut = Object.Instantiate(original);
            Vector3[] v = original.vertices;
            int[] t = original.triangles;
            var keep = new List<int>();
            // Where it stands with the ground not turned (the builder runs on the saved scene).
            for (int i = 0; i < t.Length; i += 3)
                if (!(where.Contains(filter.transform.TransformPoint(v[t[i]])) &&
                      where.Contains(filter.transform.TransformPoint(v[t[i + 1]])) &&
                      where.Contains(filter.transform.TransformPoint(v[t[i + 2]]))))
                    keep.AddRange(new[] { t[i], t[i + 1], t[i + 2] });
            cut.triangles = keep.ToArray();
            cut.name = "StadiumBannerCut";
            Debug.Log($"[DugoutBuilder] Took {(t.Length - keep.Count) / 3} triangles of replay board out.");
            filter.sharedMesh = SceneObjectAssets.Save(cut, Folder + "/StadiumBannerCut.asset");
        }
    }

    private static Material Flat(string name, Color colour)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { name = name };
        m.SetColor("_BaseColor", colour);
        return SceneObjectAssets.SaveMaterial(m, $"{Folder}/{name}.mat");
    }

    /// In its own frame: z toward the middle of the ground, the bench's front edge at z = +0.1.
    private static Mesh Shape()
    {
        var parts = new[] { new List<CombineInstance>(), new List<CombineInstance>(), new List<CombineInstance>() };
        Mesh cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        void Box(int material, Vector3 centre, Vector3 size, float pitch = 0f) =>
            parts[material].Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(centre, Quaternion.Euler(pitch, 0f, 0f), size) });
        float w = Dugout.Width, half = w * 0.5f;
        Box(0, new Vector3(0f, 2.2f, 0.35f), new Vector3(w + 0.3f, 0.12f, 2.35f), 4f);          // roof, falling to the back
        Box(0, new Vector3(0f, 2.06f, 1.5f), new Vector3(w + 0.3f, 0.22f, 0.06f));              // fascia
        Box(1, new Vector3(0f, 1.05f, -0.75f), new Vector3(w, 2.1f, 0.1f));                     // back wall
        foreach (float side in new[] { -half, half })
        {
            Box(1, new Vector3(side, 1.05f, -0.1f), new Vector3(0.1f, 2.1f, 1.4f));             // end walls
            Box(0, new Vector3(side, 1.05f, 1.45f), new Vector3(0.09f, 2.1f, 0.09f));           // front posts
        }
        Box(1, new Vector3(0f, 0.015f, 0.35f), new Vector3(w, 0.03f, 2.3f));                    // floor
        Box(2, new Vector3(0f, Dugout.SeatHeight - 0.04f, -0.14f), new Vector3(w - 0.4f, 0.08f, 0.46f)); // seat
        Box(2, new Vector3(0f, 0.85f, -0.43f), new Vector3(w - 0.4f, 0.4f, 0.07f), -6f);        // backrest
        Box(1, new Vector3(0f, 0.19f, -0.22f), new Vector3(w - 0.6f, 0.38f, 0.2f));             // plinth

        var all = new CombineInstance[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            var one = new Mesh();
            one.CombineMeshes(parts[i].ToArray(), true, true);
            all[i] = new CombineInstance { mesh = one, transform = Matrix4x4.identity };
        }
        var mesh = new Mesh { name = "Dugout" };
        mesh.CombineMeshes(all, false, false);
        foreach (CombineInstance c in all)
            Object.DestroyImmediate(c.mesh);
        return mesh;
    }

    private static void CutBoard(GameObject stadium)
    {
        foreach (MeshFilter filter in stadium.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.name != Boards)
                continue;
            // From the FBX's own mesh each time, so running again never cuts a cut.
            MeshFilter source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(filter);
            Mesh original = source != null ? source.sharedMesh : filter.sharedMesh;
            Mesh cut = Object.Instantiate(original);
            Vector3[] v = original.vertices;
            int[] t = original.triangles;
            var keep = new List<int>();
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 c = filter.transform.TransformPoint((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f);
                if (Mathf.Abs(Mathf.DeltaAngle(Mathf.Atan2(c.z, c.x) * Mathf.Rad2Deg, Dugout.Bearing)) > CutWithin)
                    keep.AddRange(new[] { t[i], t[i + 1], t[i + 2] });
            }
            cut.triangles = keep.ToArray();
            cut.name = "StadiumBoardsAspCut";
            Debug.Log($"[DugoutBuilder] Took {(t.Length - keep.Count) / 3} triangles of hoarding out.");
            filter.sharedMesh = SceneObjectAssets.Save(cut, Folder + "/StadiumBoardsAspCut.asset");
        }
    }
}
