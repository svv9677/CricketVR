using System.Collections.Generic;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Which person in the headset (FamilyProfiles) each of the laptop's two players is, so the
    /// grip, height, bat and pace change with the batter. The laptop only knows two names: a
    /// person with the same name is picked, otherwise the one chosen in the headset is remembered
    /// for the rest of the match (a Super Over and a rematch come back to him).
    /// </summary>
    public static class LocalBatters
    {
        private static readonly Dictionary<string, FamilyMember> who = new Dictionary<string, FamilyMember>();

        public static void Clear() => who.Clear();

        /// `player` is about to bat: put his person on, if it is known who that is. Joining, the
        /// person already chosen in the headset is taken for him unless the names say otherwise;
        /// after a swap with only two people in the headset it is the other one.
        public static void Pick(string player, bool swapped)
        {
            if (string.IsNullOrEmpty(player))
                return;
            int i = who.TryGetValue(player, out FamilyMember known) ? IndexOf(known) : -1;
            if (i < 0)
                i = FamilyProfiles.IndexOf(player);
            if (i < 0 && swapped && FamilyProfiles.Count == 2 && who.ContainsValue(FamilyProfiles.Current))
                i = 1 - FamilyProfiles.CurrentIndex;
            FamilyProfiles.Select(i);   // -1: nobody known, whoever is chosen stays
            Confirm(player);
        }

        /// Whoever is chosen now is this player.
        public static void Confirm(string player)
        {
            if (!string.IsNullOrEmpty(player))
                who[player] = FamilyProfiles.Current;
        }

        private static int IndexOf(FamilyMember m)
        {
            for (int i = 0; i < FamilyProfiles.Count; i++)
                if (FamilyProfiles.Get(i) == m)
                    return i;
            return -1;
        }
    }
}
