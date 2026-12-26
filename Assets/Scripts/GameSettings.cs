using System;
using UnityEngine;

/// What the player sees while the batters run (RunView): the view gliding back, cut back in a blink, or
/// left where he stands.
public enum eRunCamera { Glide, Blink, Stay }

/// <summary>
/// The settings the player chooses, and the only thing the settings UI edits. Backed by
/// PlayerPrefs under the existing Constants.PP_* keys, so settings saved by older builds are
/// picked up unchanged.
///
/// Main used to read these straight from PlayerPrefs in Start and own them from then on, which
/// meant the settings panel could only work in a scene that had a Main. Now Main reads this on
/// Start and re-applies whenever Changed fires, so the same settings screen works in Splash -
/// where there is no Main at all - as in a match.
///
/// Every default here is the one Main already used, so a fresh install behaves exactly as
/// before: difficulty Easy, batting right-handed, bat power realistic.
///
/// Plain static C# on purpose: no MonoBehaviour, no scene, so it is unit-testable.
/// </summary>
public static class GameSettings
{
    public const int MinOvers = 1;
    public const int MaxOvers = 50;   // a 50-over ODI (MatchFormat); was 20
    public const int DefaultOvers = 5;

    /// Raised after any value actually changes. Never raised for a set to the same value:
    /// Main re-applies everything on this, and doing so mid-over is visible to the player.
    public static event Action Changed;

    private static bool loaded;
    private static int overs;
    private static float batPower;
    private static eDifficulty difficulty;
    private static eBattingStyle battingStyle;
    private static eSwingType bowlerType;
    private static bool overlayVisible;
    private static int batController;

    // ---- Values -------------------------------------------------------------------------------

    public static int Overs
    {
        get { Load(); return overs; }
        set
        {
            Load();
            int clamped = Mathf.Clamp(value, MinOvers, MaxOvers);
            if (clamped == overs) return;
            overs = clamped;
            PlayerPrefs.SetInt(Constants.PP_Overs, clamped);
            Save();
        }
    }

    public static float BatPower
    {
        get { Load(); return batPower; }
        set
        {
            Load();
            if (Mathf.Approximately(value, batPower)) return;
            batPower = value;
            PlayerPrefs.SetFloat(Constants.PP_BatPower, value);
            Save();
        }
    }

    public static eDifficulty Difficulty
    {
        get { Load(); return difficulty; }
        set
        {
            Load();
            if (value == difficulty) return;
            difficulty = value;
            PlayerPrefs.SetInt(Constants.PP_Difficulty, (int)value);
            Save();
        }
    }

    public static eBattingStyle BattingStyle
    {
        get { Load(); return battingStyle; }
        set
        {
            Load();
            if (value == battingStyle) return;
            battingStyle = value;
            PlayerPrefs.SetInt(Constants.PP_BattingStyle, (int)value);
            Save();
        }
    }

    public static eSwingType BowlerType
    {
        get { Load(); return bowlerType; }
        set
        {
            Load();
            if (value == bowlerType) return;
            bowlerType = value;
            PlayerPrefs.SetInt(Constants.PP_BowlerType, (int)value);
            Save();
        }
    }

    /// Which controller holds the bat, apart from the stance (2026-11-07: "allow me to switch the
    /// controller for batting... Sometimes I might want to use the left side"). Never chosen, it
    /// follows the stance as it always did: a left-hander's bat in the left controller. Each
    /// controller keeps its own grip calibration (BatGripCalibration).
    public const int FollowStance = -1, LeftController = 0, RightController = 1;
    private const string PP_BatController = "bat_controller";

    /// LeftController, RightController, or FollowStance when it has never been chosen.
    public static int BatController
    {
        get { Load(); return batController; }
        set
        {
            Load();
            if (value == batController) return;
            batController = value;
            PlayerPrefs.SetInt(PP_BatController, value);
            Save();
        }
    }

    /// Whether the bat is in the left controller for a batter of `stance`.
    public static bool BatInLeftHand(eBattingStyle stance) =>
        BatController == FollowStance ? stance == eBattingStyle.LeftHanded : BatController == LeftController;

    private const string PP_AutoRun = "auto_run";

    /// The batters run for themselves, only what is safe (RunPlay); off, the player calls every run.
    public static bool AutoRun
    {
        get { Load(); return autoRun; }
        set
        {
            Load();
            if (value == autoRun) return;
            autoRun = value;
            PlayerPrefs.SetInt(PP_AutoRun, value ? 1 : 0);
            Save();
        }
    }
    private static bool autoRun;

    private const string PP_RunCamera = "run_camera", PP_Vignette = "vignette";

    /// The view while the batters run, for a player whom moving makes unwell.
    public static eRunCamera RunCamera
    {
        get { Load(); return runCamera; }
        set
        {
            Load();
            if (value == runCamera) return;
            runCamera = value;
            PlayerPrefs.SetInt(PP_RunCamera, (int)value);
            Save();
        }
    }
    private static eRunCamera runCamera;

    /// The edges of the view darkened while it moves.
    public static bool Vignette
    {
        get { Load(); return vignette; }
        set
        {
            Load();
            if (value == vignette) return;
            vignette = value;
            PlayerPrefs.SetInt(PP_Vignette, value ? 1 : 0);
            Save();
        }
    }
    private static bool vignette = true;

    /// What the commentator says, written over the far stumps (Commentator).
    public static bool Captions
    {
        get { Load(); return captions; }
        set
        {
            Load();
            if (value == captions) return;
            captions = value;
            PlayerPrefs.SetInt(PP_Captions, value ? 1 : 0);
            Save();
        }
    }
    private static bool captions = true;
    private const string PP_Captions = "commentary_captions";

    public static bool OverlayVisible
    {
        get { Load(); return overlayVisible; }
        set
        {
            Load();
            if (value == overlayVisible) return;
            overlayVisible = value;
            PlayerPrefs.SetInt(Constants.PP_Overlay, value ? 1 : 0);
            Save();
        }
    }

    public const float MinCameraHeight = -0.5f, MaxCameraHeight = 0.5f;

    /// Metres added to the player's eye height, for a player shorter or taller than their
    /// headset thinks, or sitting down. Saved, and kept with each person (FamilyProfiles;
    /// 2026-12-23: it used to last only until the game was closed). XRRigSetup applies it every frame.
    public static float CameraHeight
    {
        get { Load(); return cameraHeight; }
        set
        {
            Load();
            float clamped = Mathf.Clamp(value, MinCameraHeight, MaxCameraHeight);
            if (Mathf.Approximately(clamped, cameraHeight)) return;
            cameraHeight = clamped;
            PlayerPrefs.SetFloat(PP_CameraHeight, clamped);
            PlayerPrefs.Save();
        }
    }
    private const string PP_CameraHeight = "camera_height";
    private static float cameraHeight;

    // ---- Persistence --------------------------------------------------------------------------

    private static void Load()
    {
        if (loaded) return;
        loaded = true;   // set first: the reads below must not recurse
        overs = Mathf.Clamp(PlayerPrefs.GetInt(Constants.PP_Overs, DefaultOvers), MinOvers, MaxOvers);
        batPower = PlayerPrefs.GetFloat(Constants.PP_BatPower, Constants.BatPowerRealistic);
        difficulty = (eDifficulty)PlayerPrefs.GetInt(Constants.PP_Difficulty, (int)eDifficulty.Easy);
        battingStyle = (eBattingStyle)PlayerPrefs.GetInt(Constants.PP_BattingStyle, (int)eBattingStyle.RightHanded);
        bowlerType = (eSwingType)PlayerPrefs.GetInt(Constants.PP_BowlerType, (int)eSwingType.Pace);
        overlayVisible = PlayerPrefs.GetInt(Constants.PP_Overlay, 0) == 1;
        autoRun = PlayerPrefs.GetInt(PP_AutoRun, 0) == 1;
        runCamera = (eRunCamera)Mathf.Clamp(PlayerPrefs.GetInt(PP_RunCamera, 0), 0, 2);
        vignette = PlayerPrefs.GetInt(PP_Vignette, 1) == 1;
        captions = PlayerPrefs.GetInt(PP_Captions, 1) == 1;
        batController = PlayerPrefs.GetInt(PP_BatController, FollowStance);
        cameraHeight = Mathf.Clamp(PlayerPrefs.GetFloat(PP_CameraHeight, 0f), MinCameraHeight, MaxCameraHeight);
    }

    private static void Save()
    {
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    /// Drop the cache and re-read PlayerPrefs. For tests, and for anything that changes prefs
    /// behind this class's back.
    public static void ReloadForTests()
    {
        loaded = false;
        Load();
    }
}
