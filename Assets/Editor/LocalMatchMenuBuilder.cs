using CricketVR.LocalMatch;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Builds the VR "Local Match" join screen (4-digit laser keypad, batting hand toggle,
/// room summary, Join / Enter Stadium) inside MenuRoot.prefab via MenuPrefabBuilder.
/// </summary>
public static class LocalMatchMenuBuilder
{
    public static MenuScreen Build(Transform parent)
    {
        GameObject go = new GameObject("LocalMatchJoinScreen");
        go.transform.SetParent(parent, false);
        go.AddComponent<RectTransform>();
        VerticalLayoutGroup layout = go.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        LocalMatchJoinScreen screen = go.AddComponent<LocalMatchJoinScreen>();
        var sso = new SerializedObject(screen);
        sso.FindProperty("screenName").stringValue = "local_match";
        sso.ApplyModifiedProperties();

        Transform col = go.transform;
        WorldPanelBuilder.Text(col, "Local Match", UIStyle.TitleSize, FontStyles.Bold, UIStyle.Text, 54f);
        TextMeshProUGUI summary = WorldPanelBuilder.Text(
            col, "The bowler makes the room, on the laptop page or in a second headset, and gets the code.",
            UIStyle.HintSize, FontStyles.Normal, UIStyle.TextMuted, 52f);

        TextMeshProUGUI codeDisplay = WorldPanelBuilder.Line(
            col, "_  _  _  _", 48f, FontStyles.Bold, UIStyle.Accent, 60f, TextAlignmentOptions.Center);

        // 4x3 compact keypad (fits comfortably inside MenuRoot's 696px width & height budget).
        BuildKeypadRow(col, screen, new[] { 1, 2, 3, 4, 5 });
        BuildKeypadRow(col, screen, new[] { 6, 7, 8, 9, 0 });

        Transform editRow = WorldPanelBuilder.Column(col, false, UIStyle.Gap);
        UIControls.ActionButton(editRow, "Clear", screen.OnClear, false);
        UIControls.ActionButton(editRow, "Backspace", screen.OnBackspace, false);

        TextMeshProUGUI batter = CareerMenuBuilder.StepperRow(col, "Who's batting", screen.OnBatter, false, out _);
        SegmentedControl hand = UIControls.Segmented(col, new[] { "Right-handed", "Left-handed" }, screen.OnHand);

        TextMeshProUGUI status = WorldPanelBuilder.Line(
            col, "Enter the 4-digit code the bowler sees.", UIStyle.HintSize, FontStyles.Normal,
            UIStyle.Text, 34f, TextAlignmentOptions.Center);
        TextMeshProUGUI server = WorldPanelBuilder.Line(
            col, "Server: ws://localhost:8080", 20f, FontStyles.Normal,
            UIStyle.TextMuted, 26f, TextAlignmentOptions.Center);

        UIControls.ActionButton(col, "Bowl from this headset instead", screen.OnBowlHere, false);
        UIControls.Divider(col);
        Transform actions = WorldPanelBuilder.Column(col, false, UIStyle.Gap);
        UIControls.ActionButton(actions, "Back", screen.OnBack, false);
        Button joinBtn = UIControls.ActionButton(actions, "Join Room", screen.OnJoinOrEnter, true);
        joinBtn.colors = UIStyle.MenuColors(true);
        TextMeshProUGUI joinLabel = joinBtn.GetComponentInChildren<TextMeshProUGUI>(true);

        var so = new SerializedObject(screen);
        so.FindProperty("codeDisplay").objectReferenceValue = codeDisplay;
        so.FindProperty("statusText").objectReferenceValue = status;
        so.FindProperty("summaryText").objectReferenceValue = summary;
        so.FindProperty("batterLabel").objectReferenceValue = batter;
        so.FindProperty("handControl").objectReferenceValue = hand;
        so.FindProperty("joinButton").objectReferenceValue = joinBtn;
        so.FindProperty("joinButtonLabel").objectReferenceValue = joinLabel;
        so.FindProperty("serverLabel").objectReferenceValue = server;
        so.ApplyModifiedProperties();

        return screen;
    }

    private static void BuildKeypadRow(Transform parent, LocalMatchJoinScreen screen, int[] digits)
    {
        Transform row = WorldPanelBuilder.Column(parent, false, 8f);
        foreach (int d in digits)
        {
            Button btn = UIControls.ActionButton(row, d.ToString(), null, false);
            LayoutElement le = btn.GetComponent<LayoutElement>();
            if (le != null)
                le.preferredHeight = 52f;
            UnityEventTools.AddIntPersistentListener(btn.onClick, screen.OnDigit, d);
        }
    }
}
