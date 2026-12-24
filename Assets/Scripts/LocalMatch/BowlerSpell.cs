using UnityEngine;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// How tired each of the bowler's men is, and how it is going for them (G5). Kept in the match's state
    /// (LocalMatchState.energy and form) by the headset, ball by ball, for a person bowling:
    ///   * tired, he is up to a tenth slower and the green on the timing meter is narrower. Fast bowling
    ///     tires most, spin hardly at all, and every ball somebody else bowls rests him;
    ///   * wickets and dot balls make the green wider, boundaries and wides narrower.
    /// Everybody starts an innings fresh. Pure.
    /// </summary>
    public static class BowlerSpell
    {
        public const int Men = 8;
        /// One ball's rest, and the most a tired man loses.
        public const float Rest = 0.02f, SlowestPace = 0.9f, NarrowestGreen = 0.62f, FormGreen = 0.2f;

        public static float[] Fresh()
        {
            var e = new float[Men];
            for (int i = 0; i < Men; i++) e[i] = 1f;
            return e;
        }

        /// What one ball takes out of him: 0 the slowest he bowls, 1 flat out.
        public static float Cost(eBowlerKind kind, float speedNorm)
        {
            float flat = kind == eBowlerKind.Fast ? 0.036f : kind == eBowlerKind.Medium ? 0.026f : 0.012f;
            return flat * Mathf.Lerp(0.6f, 1.3f, Mathf.Clamp01(speedNorm));
        }

        public static void Bowled(float[] energy, int man, eBowlerKind kind, float speedNorm)
        {
            if (energy == null)
                return;
            for (int i = 0; i < energy.Length; i++)
                energy[i] = Mathf.Clamp01(energy[i] + (i == man ? -Cost(kind, speedNorm) : Rest));
        }

        public static void Went(float[] form, int man, bool wicket, bool wideOrNoBall, int runs)
        {
            if (form == null || man < 0 || man >= form.Length)
                return;
            float change = wicket ? 0.4f : wideOrNoBall ? -0.1f : runs == 0 ? 0.08f : runs >= 6 ? -0.25f : runs >= 4 ? -0.18f : -0.02f * runs;
            form[man] = Mathf.Clamp(form[man] + change, -1f, 1f);
        }

        private static float At(float[] of, int man, float otherwise) =>
            of != null && man >= 0 && man < of.Length ? of[man] : otherwise;

        /// Of his full speed. The first half of his energy costs him nothing.
        public static float Pace(float[] energy, int man) =>
            Mathf.Lerp(SlowestPace, 1f, Mathf.InverseLerp(0f, 0.5f, At(energy, man, 1f)));

        /// Of the green on the timing meter.
        public static float Green(float[] energy, float[] form, int man) =>
            Mathf.Lerp(NarrowestGreen, 1f, Mathf.InverseLerp(0f, 0.6f, At(energy, man, 1f))) * (1f + FormGreen * At(form, man, 0f));

        /// "|||||" with what is left bright, for his button.
        public static string Bar(float[] energy, int man)
        {
            float e = At(energy, man, 1f);
            int left = Mathf.Clamp(Mathf.CeilToInt(e * 5f), 0, 5);
            string color = e > 0.5f ? "#22C55E" : e > 0.25f ? "#F59E0B" : "#EF4444";
            return $"<b><color={color}>{new string('|', left)}</color><color=#475569>{new string('|', 5 - left)}</color></b>";
        }

        /// "Fresh", "Tiring, on a roll"...
        public static string Words(float[] energy, float[] form, int man)
        {
            float e = At(energy, man, 1f), f = At(form, man, 0f);
            string tired = e > 0.75f ? "Fresh" : e > 0.5f ? "Warm" : e > 0.25f ? "Tiring" : "Spent";
            return tired + (f >= 0.35f ? ", on a roll" : f <= -0.35f ? ", rattled" : "");
        }
    }
}
