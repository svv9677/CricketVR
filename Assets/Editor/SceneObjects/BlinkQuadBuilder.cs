using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Puts the "Blink" quad on the XR camera in Assets/Prefabs/Scene/Controllers.prefab: a black quad
/// just past the near plane that ViewBlack fades for the change of ends (EndChange, NonStrikerView).
/// Its mesh and material are saved under Assets/Art/Generated/Blink. The quad is switched off
/// (inactive) in the prefab. Until 2026-11-15 ViewBlack made the quad, mesh and material on the
/// camera in code the first time a blink ran. Run again to put it back to these settings.
/// </summary>
public static class BlinkQuadBuilder
{
    private const string RigPrefab = "Assets/Prefabs/Scene/Controllers.prefab";
    private const string Folder = SceneObjectAssets.GeneratedFolder + "/Blink";

    [MenuItem("CricketVR/Scene Objects/Place Blink Quad")]
    public static void Place()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(RigPrefab);
        try
        {
            Camera cam = MainCamera(root);
            if (cam == null)
            {
                Debug.LogError("[BlinkQuadBuilder] No camera under " + RigPrefab);
                return;
            }
            Transform quad = cam.transform.Find(ViewBlack.ChildName);
            if (quad == null)
            {
                quad = new GameObject(ViewBlack.ChildName).transform;
                quad.SetParent(cam.transform, false);
            }
            quad.gameObject.layer = FirstLayer(cam.cullingMask);
            // Just past the near plane, and wide enough to fill any headset's view from there.
            float z = Mathf.Max(cam.nearClipPlane * 1.5f, 0.02f);
            quad.localPosition = new Vector3(0f, 0f, z);
            quad.localRotation = Quaternion.identity;
            quad.localScale = Vector3.one * (z * 6f);
            (SceneObjectAssets.Ensure<MeshFilter>(quad.gameObject)).sharedMesh =
                SceneObjectAssets.Save(QuadMesh(), Folder + "/Blink.asset");
            var r = SceneObjectAssets.Ensure<MeshRenderer>(quad.gameObject);
            r.sharedMaterial = BlinkMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            quad.gameObject.SetActive(false);
            PlaceVignette(cam.transform, quad.gameObject.layer, r.sharedMaterial);
            PrefabUtility.SaveAsPrefabAsset(root, RigPrefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[BlinkQuadBuilder] Controllers prefab: Blink quad placed.");
    }

    /// The dark edges for a moving view (RunView), 1 m off so both eyes see the hole in the same place:
    /// clear to InnerDegrees off the middle, black from OuterDegrees on.
    private static void PlaceVignette(Transform cam, int layer, Material material)
    {
        Transform ring = cam.Find(ViewBlack.VignetteName);
        if (ring == null)
        {
            ring = new GameObject(ViewBlack.VignetteName).transform;
            ring.SetParent(cam, false);
        }
        ring.gameObject.layer = layer;
        ring.localPosition = Vector3.forward;
        ring.localRotation = Quaternion.identity;
        ring.localScale = Vector3.one;
        SceneObjectAssets.Ensure<MeshFilter>(ring.gameObject).sharedMesh = SceneObjectAssets.Save(RingMesh(), Folder + "/Vignette.asset");
        var r = SceneObjectAssets.Ensure<MeshRenderer>(ring.gameObject);
        r.sharedMaterial = material;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        ring.gameObject.SetActive(false);
    }

    private const float InnerDegrees = 22f, OuterDegrees = 36f;

    private static Mesh RingMesh()
    {
        const int around = 48;
        float[] radii = { Mathf.Tan(InnerDegrees * Mathf.Deg2Rad), Mathf.Tan(OuterDegrees * Mathf.Deg2Rad), 6f };
        var at = new Vector3[around * 3];
        var colors = new Color[around * 3];
        var triangles = new int[around * 12];
        for (int i = 0; i < around; i++)
        {
            float a = i * Mathf.PI * 2f / around;
            for (int k = 0; k < 3; k++)
            {
                at[i * 3 + k] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * radii[k];
                colors[i * 3 + k] = new Color(1f, 1f, 1f, k == 0 ? 0f : 1f);
            }
            int next = (i + 1) % around;
            for (int k = 0; k < 2; k++)
            {
                int p = i * 3 + k, q = next * 3 + k, t = i * 12 + k * 6;
                triangles[t] = p; triangles[t + 1] = q; triangles[t + 2] = p + 1;
                triangles[t + 3] = q; triangles[t + 4] = q + 1; triangles[t + 5] = p + 1;
            }
        }
        return new Mesh { name = "Vignette", vertices = at, colors = colors, uv = new Vector2[at.Length], triangles = triangles };
    }

    /// The camera the game finds as Camera.main: the one tagged MainCamera, else the first.
    private static Camera MainCamera(GameObject root)
    {
        Camera first = null;
        foreach (Camera c in root.GetComponentsInChildren<Camera>(true))
        {
            if (c.CompareTag("MainCamera"))
                return c;
            if (first == null)
                first = c;
        }
        return first;
    }

    /// Both shaders are in the build's always-included shaders; UI/Default's depth test can be switched off.
    private static Material BlinkMaterial()
    {
        Shader shader = SceneObjectAssets.Or(Shader.Find("UI/Default"), Shader.Find("Sprites/Default"));
        var mat = new Material(shader) { name = "Blink", renderQueue = 5000, color = new Color(0f, 0f, 0f, 0f) };
        mat.SetFloat("unity_GUIZTestMode", (float)CompareFunction.Always);
        return SceneObjectAssets.SaveMaterial(mat, Folder + "/Blink.mat");
    }

    /// Unit quad facing the camera, white vertex colours (both shaders multiply by them).
    private static Mesh QuadMesh()
    {
        var mesh = new Mesh { name = "Blink" };
        mesh.vertices = new[] { new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f), new Vector3(-1f, 1f, 0f), new Vector3(1f, 1f, 0f) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.colors = new[] { Color.white, Color.white, Color.white, Color.white };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        return mesh;
    }

    private static int FirstLayer(int mask)
    {
        for (int layer = 0; layer < 32; layer++)
            if ((mask & (1 << layer)) != 0)
                return layer;
        return 0;
    }
}
