using UnityEngine;

/// <summary>
/// The call: the fielder who will take it shouts for it - "Mine!", or "Keeper's!" from the keeper -
/// when it is a catch, or a ground ball two of them are going for (CallDecision). Clips are in
/// Resources/Sounds/Calls (mine_*, keeper_*), made by Tools/voices/build_calls.py (Chatterbox).
/// </summary>
public static class FieldingCalls
{
    private static AudioClip[] mine, keeper;

    public static void Call(IFielder who)
    {
        if (who is not Component c)
            return;
        if (mine == null)
        {
            AudioClip[] all = Resources.LoadAll<AudioClip>("Sounds/Calls");
            mine = System.Array.FindAll(all, a => a.name.StartsWith("mine_"));
            keeper = System.Array.FindAll(all, a => a.name.StartsWith("keeper_"));
        }
        AudioClip[] takes = who.IsKeeper && keeper.Length > 0 ? keeper : mine;
        if (takes.Length == 0)
            return;
        // Rare - one call a shot - so a one-off source is fine. At head height, where a voice is.
        GameAudio.PlayAt(takes[Random.Range(0, takes.Length)], c.transform.position + Vector3.up * 1.6f, GameAudio.Channel.Fielders,
                         who.IsKeeper ? SoundRange.KeeperTrim : 1f, SoundRange.VoiceWithin, SoundRange.VoiceSpread);
    }
}
