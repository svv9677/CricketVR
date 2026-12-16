using UnityEngine;

/// <summary>
/// The bat whoosh's volume, ramped sample by sample on the audio thread. Set once a frame from
/// AudioSource.volume it moved in steps, and a fast swing sounded choppy (2026-12-07).
/// </summary>
public class WhooshGain : MonoBehaviour
{
    /// Time constant of the ramp (s): short enough not to be heard as lag.
    private const float RampSeconds = 0.006f;

    /// The volume to move to (0-1). Written on the main thread, read on the audio thread.
    [System.NonSerialized] public volatile float target;

    private float current, step;

    private void Awake() => Prepare(false);

    private void OnEnable() => AudioSettings.OnAudioConfigurationChanged += Prepare;

    private void OnDisable() => AudioSettings.OnAudioConfigurationChanged -= Prepare;

    private void Prepare(bool deviceWasChanged) =>
        step = 1f - Mathf.Exp(-1f / (RampSeconds * AudioSettings.outputSampleRate));

    private void OnAudioFilterRead(float[] data, int channels)
    {
        float to = target, g = current, k = step;
        for (int i = 0; i < data.Length; i += channels)
        {
            g += (to - g) * k;
            for (int c = 0; c < channels; c++)
                data[i + c] *= g;
        }
        current = g;
    }
}
