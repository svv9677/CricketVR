using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// The people who share this headset, and which of them is batting (2026-12-23, family play).
///
/// The settings in force stay where they always were - GameSettings, and the grip's own
/// preferences - and everything in the game goes on reading them there. Choosing somebody (Select)
/// writes them down with whoever was batting and puts the new person's in, so a grip calibrated or
/// a height changed while he bats is his. The first person is made from what the headset already had.
///
/// One JSON file under persistentDataPath, written through a .tmp file so a write cut short never
/// leaves half a file (as CareerSaves). One that cannot be read is put aside, not written over.
/// </summary>
public static class FamilyProfiles
{
    public const int Max = 8;
    private const string FileName = "family.json";

    [Serializable]
    private class Store
    {
        public int current;
        public List<FamilyMember> members = new List<FamilyMember>();
    }

    private static Store store;
    private static string testPath;

    private static string FilePath => testPath ?? Path.Combine(Application.persistentDataPath, FileName);

    public static int Count => Loaded.members.Count;
    public static int CurrentIndex => Loaded.current;
    public static FamilyMember Current => Loaded.members[Loaded.current];
    public static bool IsFull => Count >= Max;

    public static FamilyMember Get(int i) => i >= 0 && i < Count ? Loaded.members[i] : null;

    /// Who has this name, or -1. The laptop's own "Player 1" and "Player 2" are nobody's.
    public static int IndexOf(string name)
    {
        string wanted = (name ?? "").Trim();
        if (wanted.Length == 0 || wanted == "Player 1" || wanted == "Player 2")
            return -1;
        return Loaded.members.FindIndex(m => string.Equals(m.name, wanted, StringComparison.OrdinalIgnoreCase));
    }

    /// `i` bats from now on: his settings go in, after the last batter's are written down.
    public static void Select(int i)
    {
        if (i < 0 || i >= Count || i == Loaded.current)
            return;
        Remember();
        Loaded.current = i;
        PutOn(Current);
        Save();
        Debug.Log($"[Family] batting: profile {i + 1} of {Count}, {Current.Summary}, {(Current.HasGrip ? "own grip" : "the game's grip")}");
    }

    /// The next person round the list (the innings break's button).
    public static void SelectNext() => Select((CurrentIndex + 1) % Count);

    /// Somebody new, with the game's own grip and height; he is not batting yet. His index, or -1.
    public static int Add(string name)
    {
        if (IsFull)
            return -1;
        Loaded.members.Add(new FamilyMember { name = name });
        Save();
        return Count - 1;
    }

    /// Forget somebody. The last one stays; if he was batting, the first of the others does.
    public static bool Remove(int i)
    {
        if (i < 0 || i >= Count || Count == 1)
            return false;
        bool wasBatting = i == Loaded.current;
        Loaded.members.RemoveAt(i);
        if (wasBatting)
        {
            Loaded.current = 0;
            PutOn(Current);
        }
        else if (i < Loaded.current)
            Loaded.current--;
        Save();
        return true;
    }

    /// A person's own page changed him: in force at once if he is batting.
    public static void Edited(FamilyMember m)
    {
        if (m == Current)
            PutOn(m);
        Save();
    }

    /// The settings in force, written down with whoever is batting. Before his page is shown, and
    /// before anybody else's go in. A career's own hand and bat (CareerSettingsGuard) are not his.
    public static void Remember()
    {
        FamilyMember m = Current;
        if (!CareerSettingsGuard.Pending)
        {
            if (GameSettings.BattingStyle != eBattingStyle.None) m.hand = (int)GameSettings.BattingStyle;
            if (GameSettings.Difficulty != eDifficulty.None) m.bat = (int)GameSettings.Difficulty;
        }
        m.batController = GameSettings.BatController;
        m.autoRun = GameSettings.AutoRun;
        m.runCamera = (int)GameSettings.RunCamera;
        m.noVignette = !GameSettings.Vignette;
        m.height = GameSettings.CameraHeight;
        m.left = BatGripCalibration.Saved(true);
        m.right = BatGripCalibration.Saved(false);
        Save();
    }

    private static void PutOn(FamilyMember m)
    {
        // The grip first: changing a setting tells the game at once, and it may pick up the bat.
        BatGripCalibration.PutSaved(true, m.left);
        BatGripCalibration.PutSaved(false, m.right);
        GameSettings.CameraHeight = m.height;
        GameSettings.AutoRun = m.autoRun;
        GameSettings.RunCamera = (eRunCamera)Mathf.Clamp(m.runCamera, 0, 2);
        GameSettings.Vignette = !m.noVignette;
        GameSettings.BatController = m.batController;
        if (CareerSettingsGuard.Pending)
            return;
        GameSettings.Difficulty = (eDifficulty)Mathf.Clamp(m.bat, (int)eDifficulty.Easy, (int)eDifficulty.Hard);
        GameSettings.BattingStyle = m.LeftHanded ? eBattingStyle.LeftHanded : eBattingStyle.RightHanded;
    }

    // ---- The file ---------------------------------------------------------------------------

    private static Store Loaded
    {
        get
        {
            if (store != null)
                return store;
            store = Read();
            if (store == null)
            {
                // The first time: whoever has been playing, as he has it set.
                store = new Store();
                store.members.Add(new FamilyMember { name = "Player 1" });
                Remember();
            }
            store.current = Mathf.Clamp(store.current, 0, store.members.Count - 1);
            return store;
        }
    }

    private static Store Read()
    {
        string path = FilePath;
        if (!File.Exists(path))
            return null;
        try
        {
            Store s = JsonUtility.FromJson<Store>(File.ReadAllText(path));
            if (s != null && s.members != null && s.members.Count > 0)
                return s;
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Family] could not read the profiles: {e.Message}");
        }
        try
        {
            File.Copy(path, path + ".bad", true);
        }
        catch (Exception e)
        {
            Debug.LogWarning($"[Family] could not put the unreadable profiles aside: {e.Message}");
        }
        return null;
    }

    private static void Save()
    {
        try
        {
            string path = FilePath, tmp = path + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(store));
            if (File.Exists(path))
                File.Delete(path);
            File.Move(tmp, path);
        }
        catch (Exception e)
        {
            Debug.LogError($"[Family] could not save the profiles: {e.Message}");
        }
    }

    /// Tests: keep the file at `path` (null restores the real place), and read it afresh.
    public static void UseFileForTests(string path)
    {
        testPath = path;
        store = null;
    }
}
