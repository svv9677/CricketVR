using UnityEngine;

/// <summary>
/// The call: the fielder who will take it calls for it - "Mine!", or "Keeper's!" from the keeper -
/// shouted for a high catch, quieter for a flat one, and said softly for a ground ball a team-mate
/// close by is also going for (CallDecision). Clips are in Resources/Sounds/Calls (mine_*, keeper_*,
/// and the calm soft_*), made by Tools/voices/build_calls.py (Chatterbox).
/// </summary>
public static class FieldingCalls
{
    /// Volume, and the distance (m) it is at full within, for each kind of call.
    public static void Level(CallDecision.Shout shout, out float volume, out float within)
    {
        switch (shout)
        {
            case CallDecision.Shout.Loud: volume = 0.9f; within = 6f; return;
            case CallDecision.Shout.Moderate: volume = 0.45f; within = SoundRange.VoiceWithin; return;
            default: volume = 0.25f; within = 3f; return;
        }
    }

    private static AudioClip[] mine, keeper, softMine, softKeeper;

    public static void Call(IFielder who, CallDecision.Shout shout)
    {
        if (shout == CallDecision.Shout.None || who is not Component c)
            return;
        if (mine == null)
        {
            AudioClip[] all = Resources.LoadAll<AudioClip>("Sounds/Calls");
            mine = Named(all, "mine_");
            keeper = Named(all, "keeper_");
            softMine = Named(all, "soft_mine_");
            softKeeper = Named(all, "soft_keeper_");
        }
        bool soft = shout == CallDecision.Shout.Soft;
        AudioClip[] ordinary = soft && softMine.Length > 0 ? softMine : mine;
        AudioClip[] keepers = soft && softKeeper.Length > 0 ? softKeeper : keeper;
        AudioClip[] takes = who.IsKeeper && keepers.Length > 0 ? keepers : ordinary;
        if (takes.Length == 0)
            return;
        Level(shout, out float volume, out float within);
        // Rare - one call a shot - so a one-off source is fine. At head height, where a voice is.
        GameAudio.PlayAt(takes[Random.Range(0, takes.Length)], c.transform.position + Vector3.up * 1.6f, GameAudio.Channel.Fielders,
                         who.IsKeeper ? volume * SoundRange.KeeperTrim : volume, within, SoundRange.VoiceSpread);
    }

    private static AudioClip[] Named(AudioClip[] all, string prefix) =>
        System.Array.FindAll(all, a => a.name.StartsWith(prefix));
}
