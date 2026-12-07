using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// The very slight echo of an open ground (2026-12-07), longer at the stadium than at the village
/// ground. One reverb for the whole game: the Echo group of GameMixer, which the Bat, Stumps and
/// Fielders groups send to (built by Tools > CricketVR > Add Outdoor Echo). The crowd recordings
/// carry their own air and are not sent, and there is no echo in the menus or the nets.
/// </summary>
public static class OutdoorEcho
{
    public const string Level = "EchoLevel", Decay = "EchoDecay", Delay = "EchoDelay";

    public struct Setting
    {
        /// The echo's level (dB), how long it rings (s) and how late it starts (s).
        public float db, decay, delay;
    }

    public static readonly Setting Off = new Setting { db = -80f, decay = 0.8f, delay = 0.12f };
    public static readonly Setting Village = new Setting { db = -15f, decay = 0.8f, delay = 0.12f };
    public static readonly Setting Stadium = new Setting { db = -12f, decay = 1.6f, delay = 0.2f };

    public static void Apply(Setting s)
    {
        var mixer = Resources.Load<AudioMixer>("Audio/GameMixer");
        if (mixer == null)
            return;
        if (!mixer.SetFloat(Level, s.db) || !mixer.SetFloat(Decay, s.decay) || !mixer.SetFloat(Delay, s.delay))
            Debug.LogWarning("[OutdoorEcho] GameMixer has no echo - run Tools > CricketVR > Add Outdoor Echo.");
    }
}
