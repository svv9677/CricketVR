using System;
using System.Collections.Generic;
using UnityEngine;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// The bowler's own fields (G3), four of them, kept on this device: in the browser for the laptop page,
    /// in the headset for a bowler in one. Written down as for a right-hander and turned round for a
    /// left-hander, and brought within the fielding limits of the over they are used in.
    /// </summary>
    public static class SavedFields
    {
        public const int Slots = 4;
        public const string PrefKey = "CricketVR_LocalFields";

        [Serializable]
        private class Kept { public float[] xs = new float[0], zs = new float[0]; public string name = ""; }

        [Serializable]
        private class Store { public Kept[] fields = new Kept[Slots]; }

        private static Store store;

        private static Store Loaded
        {
            get
            {
                if (store != null)
                    return store;
                try { store = JsonUtility.FromJson<Store>(PlayerPrefs.GetString(PrefKey, "")); }
                catch (ArgumentException) { store = null; }
                store ??= new Store();
                if (store.fields == null || store.fields.Length != Slots)
                    Array.Resize(ref store.fields, Slots);
                for (int i = 0; i < Slots; i++)
                    store.fields[i] ??= new Kept();
                return store;
            }
        }

        /// Read again from the device (tests).
        public static void Forget() => store = null;

        public static bool Has(int slot) => slot >= 0 && slot < Slots && Loaded.fields[slot].xs.Length == LocalFieldRules.FielderCount
                                            && Loaded.fields[slot].zs.Length == LocalFieldRules.FielderCount;

        /// "2 close, 4 out"; "Empty".
        public static string Name(int slot) => Has(slot) ? Loaded.fields[slot].name : "Empty";

        public static void Save(int slot, IList<Vector3> places, FieldSets.Ground g)
        {
            if (slot < 0 || slot >= Slots || places == null || places.Count != LocalFieldRules.FielderCount)
                return;
            var k = new Kept { xs = new float[places.Count], zs = new float[places.Count], name = Describe(places, g) };
            for (int i = 0; i < places.Count; i++)
            {
                k.xs[i] = places[i].x;
                k.zs[i] = places[i].z * g.offSign;
            }
            Loaded.fields[slot] = k;
            PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(Loaded));
            PlayerPrefs.Save();
        }

        /// For this batter and over; `moved` men had to be moved to keep it legal. Null: nothing saved there.
        public static Vector3[] Load(int slot, FieldSets.Ground g, out int moved)
        {
            moved = 0;
            if (!Has(slot))
                return null;
            Kept k = Loaded.fields[slot];
            var places = new Vector3[LocalFieldRules.FielderCount];
            for (int i = 0; i < places.Length; i++)
                places[i] = LocalFieldRules.ClampOnField(new Vector3(k.xs[i], 0f, k.zs[i] * g.offSign), g.boundary);
            moved = Fit(places, g);
            return places;
        }

        private static float ToStriker(Vector3 p, FieldSets.Ground g) => new Vector2(p.x - g.strikerX, p.z).magnitude;

        public static string Describe(IList<Vector3> places, FieldSets.Ground g)
        {
            int close = 0;
            foreach (Vector3 p in places)
                if (ToStriker(p, g) < 16f) close++;
            FieldSets.Count(places, g, out int outside, out _, out _);
            return $"{close} close, {outside} out";
        }

        private static readonly float[] Shifts = { 0f, 12f, -12f, 24f, -24f, 36f, -32f };

        /// Men moved until the field keeps the limits: the nearest to the circle comes into it, one behind
        /// square leg comes in front of it, one too many on the leg side goes to the off side. How many moved.
        public static int Fit(Vector3[] places, FieldSets.Ground g)
        {
            var moved = new HashSet<int>();
            for (int guard = 0; guard < 40; guard++)
            {
                FieldSets.Count(places, g, out int outside, out int behindLeg, out int leg);
                int man = -1;
                float angle = 0f;
                if (outside > g.MaxOutsideNow)
                {
                    man = Nearest(places, g, p => !FieldSets.InsideRing(p, g));
                    if (man >= 0) angle = FieldSets.AngleOf(places[man], g);
                }
                else if (behindLeg > FieldSets.MaxBehindSquareLeg)
                {
                    man = Nearest(places, g, p => FieldSets.BehindSquareLeg(p, g));
                    angle = -52f;   // in front of square, however far he is shifted for room
                }
                else if (leg > FieldSets.MaxLegSide)
                {
                    man = Nearest(places, g, p => FieldSets.LegSide(p, g));
                    angle = 72f;
                }
                if (man < 0)
                    break;
                foreach (float shift in Shifts)
                {
                    places[man] = FieldSets.Place(new FieldSets.Position("", FieldSets.Kind.Ring, angle + shift), g);
                    if (Room(places, man))
                        break;
                }
                moved.Add(man);
            }
            return moved.Count;
        }

        private static bool Room(Vector3[] places, int man)
        {
            for (int i = 0; i < places.Length; i++)
                if (i != man && Vector3.Distance(places[i], places[man]) < 4f)
                    return false;
            return true;
        }

        private static int Nearest(Vector3[] places, FieldSets.Ground g, Predicate<Vector3> which)
        {
            int best = -1;
            float least = float.MaxValue;
            for (int i = 0; i < places.Length; i++)
            {
                float d = ToStriker(places[i], g);
                if (which(places[i]) && d < least) { best = i; least = d; }
            }
            return best;
        }
    }
}
