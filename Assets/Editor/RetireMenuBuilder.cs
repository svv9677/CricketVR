using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// The pause card's "Swap batter" and the screen behind it (RetireScreen), in MenuRoot.prefab.
/// Tools > CricketVR > Add Swap Batter Menu puts both into the prefab as it is, without building the rest
/// again; the scenes' own screen lists are then refreshed by MenuSceneBuilder.
/// </summary>
public static class RetireMenuBuilder
{
    private const string Prefab = "Assets/Resources/Prefabs/UI/MenuRoot.prefab";

    [MenuItem("Tools/CricketVR/Add Swap Batter Menu")]
    public static void AddToPrefab()
    {
        UIStyle.EnsureSprites();
        GameObject root = PrefabUtility.LoadPrefabContents(Prefab);
        try
        {
            var so = new SerializedObject(root.GetComponent<MenuRoot>());
            SerializedProperty list = so.FindProperty("screens");
            var pause = root.GetComponentInChildren<PauseScreen>(true);
            var old = root.GetComponentInChildren<RetireScreen>(true);
            MenuScreen made = Build(pause.transform.parent);
            made.gameObject.SetActive(false);
            int at = -1;
            for (int i = 0; i < list.arraySize && old != null; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == old)
                    at = i;
            if (at < 0)
                at = list.arraySize++;
            list.GetArrayElementAtIndex(at).objectReferenceValue = made;
            if (old != null)
                Object.DestroyImmediate(old.gameObject);
            so.ApplyModifiedProperties();
            AddButton(pause);
            PrefabUtility.SaveAsPrefabAsset(root, Prefab);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[RetireMenuBuilder] Swap batter added to " + Prefab);
    }

    /// Under Resume, on the pause card.
    public static void AddButton(PauseScreen pause)
    {
        var so = new SerializedObject(pause);
        var row = (GameObject)so.FindProperty("actionRow").objectReferenceValue;
        Transform old = row.transform.Find("Swap batter");
        if (old != null)
            Object.DestroyImmediate(old.gameObject);
        Button swap = UIControls.ActionButton(row.transform, "Swap batter", pause.OnSwapBatter, false);
        swap.transform.SetSiblingIndex(1);
        so.FindProperty("swapButton").objectReferenceValue = swap.gameObject;
        so.ApplyModifiedProperties();
    }

    public static MenuScreen Build(Transform parent)
    {
        Transform column = MenuPrefabBuilder.ScreenColumn(parent, "RetireScreen", out GameObject go);
        RetireScreen screen = go.AddComponent<RetireScreen>();
        MenuPrefabBuilder.SetScreenName(screen, "retire");
        WorldPanelBuilder.Text(column, "Swap batter", UIStyle.TitleSize, FontStyles.Bold, UIStyle.Text, 58f);
        TextMeshProUGUI batter = WorldPanelBuilder.Text(column, "", UIStyle.HintSize, FontStyles.Normal, UIStyle.TextMuted, 30f);
        UIControls.Divider(column);
        TextMeshProUGUI next = CareerMenuBuilder.StepperRow(column, "Next in", screen.OnNext, false, out _);
        Button hurt = UIControls.ActionButton(column, "Retired hurt", screen.OnHurt, true);
        hurt.colors = UIStyle.MenuColors(true);
        WorldPanelBuilder.Text(column, "No wicket. Can bat again after the last man.", UIStyle.HintSize, FontStyles.Normal, UIStyle.TextMuted, 30f);
        Button gone = UIControls.ActionButton(column, "Retired out", screen.OnOut, false);
        WorldPanelBuilder.Text(column, "Retired out is a wicket.", UIStyle.HintSize, FontStyles.Normal, UIStyle.TextMuted, 30f);
        UIControls.Divider(column);
        UIControls.ActionButton(column, "Back", screen.OnBack, false);

        var so = new SerializedObject(screen);
        so.FindProperty("batter").objectReferenceValue = batter;
        so.FindProperty("next").objectReferenceValue = next;
        so.FindProperty("nextRow").objectReferenceValue = RowOf(next.transform, column);
        so.FindProperty("outButton").objectReferenceValue = gone.gameObject;
        so.ApplyModifiedProperties();
        return screen;
    }

    /// The whole row a stepper's text sits in: the column's own child.
    private static GameObject RowOf(Transform inside, Transform column)
    {
        while (inside.parent != column)
            inside = inside.parent;
        return inside.gameObject;
    }
}
