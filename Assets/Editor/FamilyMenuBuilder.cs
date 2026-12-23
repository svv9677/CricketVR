using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The family's screens for MenuPrefabBuilder: "Who's batting?" (FamilyScreen, a row for each of
/// FamilyProfiles.Max people), a person's page (FamilyEditScreen) and the name keyboard
/// (FamilyNameScreen), in the career screens' look (CareerMenuBuilder).
/// </summary>
public static class FamilyMenuBuilder
{
    public static MenuScreen BuildList(Transform parent)
    {
        Transform column = MenuPrefabBuilder.ScreenColumn(parent, "FamilyScreen", out GameObject go);
        FamilyScreen screen = go.AddComponent<FamilyScreen>();
        MenuPrefabBuilder.SetScreenName(screen, "family");
        MenuPrefabBuilder.Title(column, "Who's batting?", "Everyone keeps their own grip, height, bat and pace.");

        var so = new SerializedObject(screen);
        SerializedProperty rows = so.FindProperty("rows");
        rows.arraySize = FamilyProfiles.Max;
        for (int i = 0; i < FamilyProfiles.Max; i++)
            Tile(column, screen, i, rows.GetArrayElementAtIndex(i));

        UIControls.Divider(column);
        Transform actions = WorldPanelBuilder.Column(column, false, UIStyle.Gap);
        UIControls.ActionButton(actions, "Back", screen.OnBack, false);
        Button add = UIControls.ActionButton(actions, "Add someone", screen.OnAdd, true);
        add.colors = UIStyle.MenuColors(true);
        so.FindProperty("addButton").objectReferenceValue = add.gameObject;
        so.ApplyModifiedProperties();
        return screen;
    }

    private static void Tile(Transform column, FamilyScreen screen, int i, SerializedProperty row)
    {
        Transform tile = CareerMenuBuilder.Row(column, UIStyle.Unit);
        tile.name = $"Person{i + 1}";
        tile.GetComponent<HorizontalLayoutGroup>().padding = new RectOffset(20, 12, 8, 8);
        Image well = tile.gameObject.AddComponent<Image>();
        UIStyle.RoundedImage(well, UIStyle.Well, UIStyle.ControlCorners);
        well.raycastTarget = false;
        Transform info = WorldPanelBuilder.Column(tile, true, 0f);
        info.GetComponent<LayoutElement>().preferredWidth = 0f;
        TextMeshProUGUI title = WorldPanelBuilder.Line(info, "Name", UIStyle.LabelSize + 2f, FontStyles.Bold, UIStyle.Text, 34f,
                                                       TextAlignmentOptions.Left);
        TextMeshProUGUI detail = WorldPanelBuilder.Line(info, "", UIStyle.HintSize, FontStyles.Normal, UIStyle.TextMuted, 28f,
                                                        TextAlignmentOptions.Left);
        Button bat = CareerMenuBuilder.IntButton(tile, "Bat", screen.OnBat, i, 100f);
        bat.colors = UIStyle.MenuColors(true);
        CareerMenuBuilder.IntButton(tile, "Edit", screen.OnEdit, i, 100f);

        row.FindPropertyRelative("tile").objectReferenceValue = tile.gameObject;
        row.FindPropertyRelative("title").objectReferenceValue = title;
        row.FindPropertyRelative("detail").objectReferenceValue = detail;
        row.FindPropertyRelative("bat").objectReferenceValue = bat.gameObject;
        tile.gameObject.SetActive(i == 0);
    }

    public static MenuScreen BuildEdit(Transform parent)
    {
        Transform column = MenuPrefabBuilder.ScreenColumn(parent, "FamilyEditScreen", out GameObject go);
        FamilyEditScreen screen = go.AddComponent<FamilyEditScreen>();
        MenuPrefabBuilder.SetScreenName(screen, "familyEdit");
        TextMeshProUGUI title = WorldPanelBuilder.Text(column, "Name", UIStyle.TitleSize, FontStyles.Bold, UIStyle.Text, 58f);
        TextMeshProUGUI note = WorldPanelBuilder.Text(column, "", UIStyle.HintSize, FontStyles.Normal, UIStyle.TextMuted, 30f);
        UIControls.Divider(column);

        SegmentedControl hand = UIControls.Segmented(CareerMenuBuilder.LabelledRow(column, "Bats"), new[] { "Right", "Left" }, screen.OnHand);
        SegmentedControl controller = UIControls.Segmented(CareerMenuBuilder.LabelledRow(column, "Bat held in"), new[] { "Right", "Left" }, screen.OnController);
        SegmentedControl bat = UIControls.Segmented(CareerMenuBuilder.LabelledRow(column, "Bat"), new[] { "Wide", "Medium", "Real" }, screen.OnBat);
        SegmentedControl pace = UIControls.Segmented(CareerMenuBuilder.LabelledRow(column, "Pace faced"), new[] { "Gentle", "Normal", "Quick" }, screen.OnPace);
        SegmentedControl running = UIControls.Segmented(CareerMenuBuilder.LabelledRow(column, "Running"), new[] { "I call", "Automatic" }, screen.OnRunning);
        TextMeshProUGUI height = CareerMenuBuilder.StepperRow(column, "Eye height", screen.OnHeight, false, out _);

        UIControls.Divider(column);
        Transform actions = WorldPanelBuilder.Column(column, false, UIStyle.Gap);
        Button delete = UIControls.ActionButton(actions, "Delete", screen.OnDelete, false);
        UIControls.ActionButton(actions, "Rename", screen.OnRename, false);
        Button done = UIControls.ActionButton(actions, "Done", screen.OnBack, true);
        done.colors = UIStyle.MenuColors(true);

        Transform confirm = WorldPanelBuilder.Column(column, true, UIStyle.Gap);
        TextMeshProUGUI question = WorldPanelBuilder.Text(confirm, "", UIStyle.LabelSize, FontStyles.Normal, UIStyle.Text, 44f);
        Transform confirmRow = WorldPanelBuilder.Column(confirm, false, UIStyle.Gap);
        Button yes = UIControls.ActionButton(confirmRow, "Delete", screen.OnConfirmDelete, true);
        yes.colors = UIStyle.MenuColors(false);
        UIControls.ActionButton(confirmRow, "Keep", screen.OnKeep, false);
        confirm.gameObject.SetActive(false);

        var so = new SerializedObject(screen);
        so.FindProperty("title").objectReferenceValue = title;
        so.FindProperty("note").objectReferenceValue = note;
        so.FindProperty("height").objectReferenceValue = height;
        so.FindProperty("hand").objectReferenceValue = hand;
        so.FindProperty("controller").objectReferenceValue = controller;
        so.FindProperty("bat").objectReferenceValue = bat;
        so.FindProperty("pace").objectReferenceValue = pace;
        so.FindProperty("running").objectReferenceValue = running;
        so.FindProperty("normalRow").objectReferenceValue = actions.gameObject;
        so.FindProperty("confirmRow").objectReferenceValue = confirm.gameObject;
        so.FindProperty("deleteButton").objectReferenceValue = delete.gameObject;
        so.FindProperty("question").objectReferenceValue = question;
        so.ApplyModifiedProperties();
        return screen;
    }

    public static MenuScreen BuildName(Transform parent)
    {
        Transform column = MenuPrefabBuilder.ScreenColumn(parent, "FamilyNameScreen", out GameObject go);
        FamilyNameScreen screen = go.AddComponent<FamilyNameScreen>();
        MenuPrefabBuilder.SetScreenName(screen, "familyName");
        TextMeshProUGUI heading = WorldPanelBuilder.Text(column, "Who else is playing?", UIStyle.TitleSize, FontStyles.Bold, UIStyle.Text, 58f);
        UIControls.Divider(column);
        TextMeshProUGUI nameLine = WorldPanelBuilder.Text(column, "", UIStyle.TitleSize - 2f, FontStyles.Normal, UIStyle.Text, 64f);
        TextMeshProUGUI hint = WorldPanelBuilder.Text(column, "", UIStyle.HintSize, FontStyles.Normal, UIStyle.TextMuted, 30f);
        CareerMenuBuilder.Keyboard(column, screen.OnKey, screen.OnBackspace);
        UIControls.Divider(column);
        Transform actions = WorldPanelBuilder.Column(column, false, UIStyle.Gap);
        UIControls.ActionButton(actions, "Back", screen.OnBack, false);
        Button done = UIControls.ActionButton(actions, "Done", screen.OnDone, true);
        done.colors = UIStyle.MenuColors(true);

        var so = new SerializedObject(screen);
        so.FindProperty("heading").objectReferenceValue = heading;
        so.FindProperty("nameLine").objectReferenceValue = nameLine;
        so.FindProperty("hint").objectReferenceValue = hint;
        so.ApplyModifiedProperties();
        return screen;
    }
}
