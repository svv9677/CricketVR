using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Places the weather (WeatherLook) under the match scene's Systems: the rain's particle system, switched
/// off, and the grey sky, a copy of the scene's own. Materials are saved under
/// Assets/Art/Generated/Weather. Run again: rebuilt in place.
/// </summary>
public static class WeatherBuilder
{
    private const string Folder = SceneObjectAssets.GeneratedFolder + "/Weather";
    /// The rain falls in a box this wide round the player: near enough to be seen, few enough drops for
    /// a headset (about 280 alive).
    private const float Box = 14f, Fall = 8.5f, PerSecond = 260f, Life = 1.05f;

    [MenuItem("CricketVR/Scene Objects/Build Weather")]
    public static void Build()
    {
        Scene scene = SceneObjectAssets.Open(StadiumBuilderUtil.MatchScene);
        GameObject go = StadiumBuilderUtil.SystemsChild(scene, "Weather");
        WeatherLook look = StadiumBuilderUtil.Ensure<WeatherLook>(go);
        Transform old = go.transform.Find("Rain");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        StadiumBuilderUtil.SetRef(look, "rain", Rain(go.transform));
        StadiumBuilderUtil.SetRef(look, "greySky", GreySky());
        SceneObjectAssets.Save(scene);
        Debug.Log("[WeatherBuilder] Weather placed in " + StadiumBuilderUtil.MatchScene);
    }

    private static ParticleSystem Rain(Transform parent)
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(parent, false);
        go.SetActive(false);
        var ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = Life;
        main.startSpeed = 0f;
        main.startSize = 0.006f;
        main.startColor = new Color(0.86f, 0.90f, 0.96f, 0.32f);
        main.maxParticles = 400;
        main.prewarm = true;
        main.loop = true;
        main.scalingMode = ParticleSystemScalingMode.Local;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = PerSecond;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(Box, 0.5f, Box);
        ParticleSystem.VelocityOverLifetimeModule v = ps.velocityOverLifetime;
        v.enabled = true;
        v.space = ParticleSystemSimulationSpace.World;
        v.x = 0.5f;
        v.y = -Fall;
        v.z = 0.3f;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.velocityScale = 0.028f;
        r.lengthScale = 1f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.sharedMaterial = RainMaterial();
        return ps;
    }

    private static Material RainMaterial()
    {
        var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "Rain" };
        mat.SetColor("_BaseColor", Color.white);
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = 3050;
        return SceneObjectAssets.SaveMaterial(mat, Folder + "/Rain.mat");
    }

    private static Material GreySky()
    {
        Material source = RenderSettings.skybox;
        if (source == null)
            return null;
        var sky = new Material(source) { name = "Grey Sky" };
        // The procedural sky turns the tint into how each colour scatters: this one evens them out, to grey.
        sky.SetColor("_SkyTint", new Color(0.86f, 0.68f, 0.42f));
        sky.SetFloat("_AtmosphereThickness", 0.8f);
        sky.SetFloat("_Exposure", 2.4f);
        sky.SetFloat("_SunSize", 0f);
        return SceneObjectAssets.SaveMaterial(sky, Folder + "/Grey Sky.mat");
    }
}
