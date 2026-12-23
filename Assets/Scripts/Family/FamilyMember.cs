using System;
using UnityEngine;

/// The pace a person faces, on top of the bowling level: part of his handicap.
public enum eFacedPace { Gentle, Normal, Quick }

/// How a bat sits in one controller, as BatGripCalibration keeps it.
[Serializable]
public class SavedGrip
{
    public bool saved;
    public Vector3 position, euler;
    /// The size of the bat it was made on (0: made before that was kept).
    public float scale;
}

/// <summary>
/// One person who bats in this headset (2026-12-23, family play): how he bats, how he holds it, how
/// tall he is, and his handicap - the width of his bat and the pace he faces. FamilyProfiles keeps
/// the list and puts one of them on.
/// </summary>
[Serializable]
public class FamilyMember
{
    public string name = "";
    public int hand = (int)eBattingStyle.RightHanded;
    public int batController = GameSettings.FollowStance;
    public int bat = (int)eDifficulty.Easy;
    public int pace = (int)eFacedPace.Normal;
    public bool autoRun;
    /// His view while the batters run (eRunCamera), and whether its edges stay clear as it moves.
    public int runCamera;
    public bool noVignette;
    /// Metres added to the headset's own eye height (GameSettings.CameraHeight).
    public float height;
    public SavedGrip left = new SavedGrip(), right = new SavedGrip();

    public bool LeftHanded => hand == (int)eBattingStyle.LeftHanded;
    public bool HasGrip => left.saved || right.saved;
    public eFacedPace Pace => (eFacedPace)Mathf.Clamp(pace, 0, 2);

    /// "Right-handed · Wide bat · Gentle pace".
    public string Summary => $"{(LeftHanded ? "Left" : "Right")}-handed  ·  {BatName((eDifficulty)bat)}  ·  {Pace} pace";

    public static string BatName(eDifficulty d) =>
        d == eDifficulty.Easy ? "Wide bat" : d == eDifficulty.Medium ? "Medium bat" : "Real bat";
}

/// <summary>
/// The pace handicap of whoever is batting: in Quick Play and a Local Match only. A career and the
/// nets bowl as they are set, and the laptop does not know who is batting.
/// </summary>
public static class FacedPace
{
    public const float GentleSpeed = 0.85f, QuickSpeed = 1.12f;
    /// How far back the keeper stands to a gentle quick, as a share of where he would: the ball
    /// drops sooner.
    public const float GentleKeeperBack = 0.62f;

    public static eFacedPace Current =>
        !CricketVR.LocalMatch.LocalMatchSession.IsWebClient && ModeMenus.Current == ePlayMode.QuickPlay
            ? FamilyProfiles.Current.Pace : eFacedPace.Normal;

    public static float Speed(eFacedPace p) => p == eFacedPace.Gentle ? GentleSpeed : p == eFacedPace.Quick ? QuickSpeed : 1f;

    public static float KeeperX(eFacedPace p, eSwingType bowler, float x) =>
        p != eFacedPace.Gentle || DeliveryPicker.IsSpin(bowler) ? x
            : BallDelivery.BatsmanStumpsX + (x - BallDelivery.BatsmanStumpsX) * GentleKeeperBack;
}
