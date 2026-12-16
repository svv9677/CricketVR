using UnityEngine;
using UnityEngine.Audio;

/// <summary>
/// What a ground gives back (2026-12-07: "it should simulate natural echo and natural sound
/// physics"). Out of doors there is no room to ring: the sky takes nearly everything. All that comes
/// back is from far surfaces, so late, quiet and dull. At the village ground that is a faint one off
/// the pavilion (50-60 m, ~0.3 s); at the stadium a soft diffuse wash off the stands all round
/// (60-90 m, 0.3-0.5 s), their crowd soaking up the top. One reverb for the whole game: the Echo
/// group of GameMixer, which the Bat, Stumps and Fielders groups send to (Tools > CricketVR > Add
/// Outdoor Echo). The crowd recordings carry their own air and are not sent; none in menus or nets.
/// </summary>
public static class OutdoorEcho
{
    public const string Level = "EchoLevel", Decay = "EchoDecay", Delay = "EchoDelay";

    public struct Setting
    {
        /// The echo's level (dB), how long it rings (s) and how late it starts (s).
        public float db, decay, delay;
    }

    public static readonly Setting Off = new Setting { db = -80f, decay = 0.3f, delay = 0.3f };
    public static readonly Setting Village = new Setting { db = -32f, decay = 0.3f, delay = 0.3f };
    public static readonly Setting Stadium = new Setting { db = -24f, decay = 1.1f, delay = 0.3f };

    public static void Apply(Setting s)
    {
        var mixer = Resources.Load<AudioMixer>("Audio/GameMixer");
        if (mixer == null)
            return;
        if (!mixer.SetFloat(Level, s.db) || !mixer.SetFloat(Decay, s.decay) || !mixer.SetFloat(Delay, s.delay))
            Debug.LogWarning("[OutdoorEcho] GameMixer has no echo - run Tools > CricketVR > Add Outdoor Echo.");
    }
}
