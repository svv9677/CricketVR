using UnityEngine;

/// <summary>
/// The air off the bat as it is swung (2026-11-08: "if I swing the bat hard, it should make a
/// sound... at different speeds, it should sound louder or softer, like how it would actually sound
/// in real life"). Not a sample played per swing: a bed of air noise that runs all the time from
/// the blade's sweet spot, its loudness, pitch and brightness following how fast the blade is
/// moving through the air this frame - so a slow lift is silent, a firm push a soft hush, and a
/// full swing a real whoosh that sweeps past the ear with the bat.
///
/// How it scales: noise from air flowing past a body grows as a high power of its speed, but at
/// that slope the sound only arrived at the top of a swing and read as late (2026-12-07: "choppy
/// and delayed"), so amplitude here is speed to the 1.6: it starts with the swing and builds.
/// The band moves up with speed (low-pass, high-pass and pitch all rise).
///
/// No steps: the volume is ramped sample by sample on the audio thread (WhooshGain), and the speed
/// is taken just before rendering, after the bat has been posed for the frame.
///
/// The noise is made, not recorded (pink-ish, 2 s, seamless loop, so there is no recording to
/// license): BatAudioMarksBuilder writes it to Assets/Art/Generated/Bat/Bat Air.wav and puts it on the
/// Whoosh Voice child of the bat prefab's sweet spot.
/// Played through the Bat channel; doppler off (the bat is half a metre from the ear, and the rig's
/// blinks between ends would have warbled it).
/// </summary>
[DisallowMultipleComponent]
public class BatWhoosh : MonoBehaviour
{
    /// Sweet-spot speed (m/s) below which the bat is silent, and at which it is at full volume.
    public const float SilentBelow = 3f, FullAt = 30f;
    /// Loudness grows as speed to this power (see above).
    public const float Exponent = 1.6f;
    /// Volume at FullAt (the Bat channel lifts it a further 4 dB). 3 dB under the first 0.75, and the
    /// band an eighth higher (2026-12-07: "slightly softer and a little higher pitched"; then higher again, a further seventh).
    private const float MaxVolume = 0.53f;
    /// A jump bigger than this in one frame is the rig moving (an end change, a recentre), not a swing.
    private const float TeleportMetres = 0.8f;
    /// The speed follows quickly as a swing starts and eases off a little slower as it ends.
    private const float AttackSeconds = 0.012f, ReleaseSeconds = 0.07f;

    [Tooltip("The Whoosh Voice child of the sweet spot (AudioSource with the noise loop, low-pass and high-pass filters).")]
    [SerializeField] private AudioSource voice;

    private Transform spot;
    private AudioSource source;
    private AudioLowPassFilter low;
    private AudioHighPassFilter high;
    private WhooshGain gain;
    private Vector3 lastPosition;
    private bool havePosition;
    private float speed;

    /// The blade's speed through the air this frame, smoothed (m/s): for checks.
    public float Speed => speed;

    private void Start()
    {
        var geometry = GetComponent<BatGeometry>();
        spot = geometry != null && geometry.sweetSpot != null ? geometry.sweetSpot : transform;
        source = voice;
        low = voice != null ? voice.GetComponent<AudioLowPassFilter>() : null;
        high = voice != null ? voice.GetComponent<AudioHighPassFilter>() : null;
        gain = voice != null ? voice.GetComponent<WhooshGain>() : null;
        if (source == null || source.clip == null || low == null || high == null || gain == null)
        {
            Debug.LogError("BatWhoosh has no Whoosh Voice - run CricketVR > Scene Objects > Place Bat Audio And Marks.", this);
            enabled = false;
            return;
        }
        GameAudio.Route(source, GameAudio.Channel.Bat);
        // Full source volume, so it is never the one virtualised while the bat is still; the
        // loudness is WhooshGain's.
        source.volume = 1f;
        source.timeSamples = Random.Range(0, source.clip.samples);
        source.Play();
        AudioSettings.OnAudioConfigurationChanged += Restart;
    }

    private void OnDestroy() => AudioSettings.OnAudioConfigurationChanged -= Restart;

    /// A headset sleeping or headphones going in stops every source.
    private void Restart(bool deviceWasChanged)
    {
        if (source != null && source.isActiveAndEnabled && !source.isPlaying)
            source.Play();
    }

    private void OnEnable()
    {
        havePosition = false;
        speed = 0f;
        Application.onBeforeRender += Sample;
        Restart(false);
    }

    private void OnDisable()
    {
        Application.onBeforeRender -= Sample;
        if (gain != null)
            gain.target = 0f;
    }

    /// After Bat.PoseForRender (order 0), so it is this frame's blade that is measured.
    [BeforeRenderOrder(100)]
    private void Sample()
    {
        if (source == null || gain == null)
            return;
        float dt = Time.unscaledDeltaTime;
        Vector3 p = spot.position;
        float now = 0f;
        if (havePosition && dt > 1e-4f)
        {
            float moved = (p - lastPosition).magnitude;
            now = moved > TeleportMetres ? 0f : moved / dt;
        }
        lastPosition = p;
        havePosition = true;
        float tau = now > speed ? AttackSeconds : ReleaseSeconds;
        speed += (now - speed) * (1f - Mathf.Exp(-dt / tau));
        Apply(speed);
    }

    private void Apply(float s)
    {
        gain.target = Loudness(s) * MaxVolume;
        source.pitch = Mathf.Lerp(1.03f, 1.67f, Mathf.InverseLerp(SilentBelow, FullAt, s));
        low.cutoffFrequency = Mathf.Clamp(640f + 195f * s, 770f, 9000f);
        high.cutoffFrequency = Mathf.Clamp(103f + 18f * s, 128f, 770f);
    }

    /// 0 to 1: how loud the air off a blade moving at `s` m/s is, against a full swing.
    public static float Loudness(float s)
    {
        if (s <= SilentBelow)
            return 0f;
        // Faded in over the first 3 m/s above the floor, so it never clicks on.
        float gate = Mathf.Clamp01((s - SilentBelow) / 3f);
        return gate * Mathf.Clamp01(Mathf.Pow(s / FullAt, Exponent));
    }
}
