using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>The first step of Quick Play's New Game, the two teams (TeamsScreen), for MenuPrefabBuilder.</summary>
public static class TeamsMenuBuilder
{
    private const float RowHeight = 116f, SquadHeight = 176f;

    public static MenuScreen Build(Transform parent)
    {
        Transform column = MenuPrefabBuilder.ScreenColumn(parent, "TeamsScreen", out GameObject go);
        TeamsScreen screen = go.AddComponent<TeamsScreen>();
        MenuPrefabBuilder.SetScreenName(screen, "teams");
        TextMeshProUGUI title = WorldPanelBuilder.Text(column, "New match", UIStyle.TitleSize, FontStyles.Bold, UIStyle.Text, 58f);
        WorldPanelBuilder.Text(column, "Step 1 of 3: the teams", UIStyle.HintSize, FontStyles.Normal, UIStyle.TextMuted, 30f);
        UIControls.Divider(column);

        SegmentedControl set = UIControls.Segmented(column, new[] { "IPL", "International" }, screen.OnSet);
        WorldPanelBuilder.Section(column, "Your team");
        TeamCarousel yours = TeamCarouselBuilder.Build(column, "Your team", 5, RowHeight);
        WorldPanelBuilder.Section(column, "Against");
        TeamCarousel theirs = TeamCarouselBuilder.Build(column, "Against", 5, RowHeight);

        TextMeshProUGUI squadTitle = WorldPanelBuilder.Line(column, "", UIStyle.HintSize, FontStyles.Bold, UIStyle.Text, 28f, TextAlignmentOptions.Left);
        Transform squad = WorldPanelBuilder.Column(column, false, UIStyle.Gap);
        var columns = new TextMeshProUGUI[2];
        for (int i = 0; i < columns.Length; i++)
        {
            columns[i] = WorldPanelBuilder.Line(squad, "", 15f, FontStyles.Normal, UIStyle.Text, SquadHeight, TextAlignmentOptions.TopLeft);
            columns[i].GetComponent<LayoutElement>().preferredWidth = 0f;
            columns[i].lineSpacing = 12f;
        }

        UIControls.Divider(column);
        Transform actions = WorldPanelBuilder.Column(column, false, UIStyle.Gap);
        UIControls.ActionButton(actions, "Back", screen.OnBack, false);
        Button next = UIControls.ActionButton(actions, "Next", screen.OnNext, true);
        next.colors = UIStyle.MenuColors(true);

        var so = new SerializedObject(screen);
        so.FindProperty("stepTitle").objectReferenceValue = title;
        so.FindProperty("set").objectReferenceValue = set;
        so.FindProperty("yours").objectReferenceValue = yours;
        so.FindProperty("theirs").objectReferenceValue = theirs;
        so.FindProperty("squadTitle").objectReferenceValue = squadTitle;
        SerializedProperty list = so.FindProperty("squadColumns");
        list.arraySize = columns.Length;
        for (int i = 0; i < columns.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = columns[i];
        so.ApplyModifiedProperties();
        return screen;
    }
}
