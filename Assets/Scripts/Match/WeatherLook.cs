using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// How the weather looks over the match (MatchSetup.Weather; what it does to the ball is PitchWear's):
/// under cloud the sun is weaker and softer and the light greyer, with a grey sky behind heavier, darker
/// clouds (ProceduralClouds); in a drizzle, fine rain falls round the player as well. Placed under the
/// match scene's Systems, with its rain (switched off) and grey sky, by CricketVR > Scene Objects >
/// Build Weather. StadiumConditions applies it after the light for the time of day. At night the
/// floodlights are as bright as ever; only the rain and the clouds show.
/// </summary>
public class WeatherLook : MonoBehaviour
{
    [Tooltip("The rain, saved switched off. It falls in a box that follows the player's head.")]
    [SerializeField] private ParticleSystem rain;
    [Tooltip("The sky by day under cloud.")]
    [SerializeField] private Material greySky;
    [SerializeField] private Color ambientSky = new Color(0.60f, 0.64f, 0.70f);
    [SerializeField] private Color ambientEquator = new Color(0.52f, 0.54f, 0.56f);
    [SerializeField] private Color ambientGround = new Color(0.24f, 0.25f, 0.23f);
    [Tooltip("The sun's strength and its shadows' under cloud, against a clear day's.")]
    [SerializeField, Range(0f, 1f)] private float sun = 0.5f, shadows = 0.45f;
    [Tooltip("The rain's box is this far over the player's head (m).")]
    [SerializeField] private float above = 7f;

    private Transform eye;

    public void Apply(eWeather w, eTimeOfDay time)
    {
        bool raining = w == eWeather.Drizzle;
        if (rain != null)
            rain.gameObject.SetActive(raining);
        enabled = raining;
        if (w == eWeather.Sunny || time == eTimeOfDay.Night)
            return;
        // The scene is loaded fresh for each match, so nothing needs putting back.
        Light key = RenderSettings.sun;
        if (key != null)
        {
            key.intensity *= sun;
            key.shadowStrength *= shadows;
            key.color = Color.Lerp(key.color, new Color(0.88f, 0.92f, 1f), 0.6f);
        }
        float dim = time == eTimeOfDay.Evening ? 0.75f : 1f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambientSky * dim;
        RenderSettings.ambientEquatorColor = ambientEquator * dim;
        RenderSettings.ambientGroundColor = ambientGround * dim;
        RenderSettings.reflectionIntensity *= 0.6f;
        if (greySky != null)
            RenderSettings.skybox = greySky;
    }

    private void LateUpdate()
    {
        if (rain == null)
            return;
        if (eye == null)
        {
            if (Camera.main == null) return;
            eye = Camera.main.transform;
        }
        rain.transform.position = eye.position + Vector3.up * above;
    }
}
