using TMPro;
using UnityEngine;

/// <summary>
/// "Who's batting?" (2026-12-23, family play): everybody who shares the headset (FamilyProfiles),
/// one row each. Bat puts his own grip, height, hand, bat and pace in; Edit opens his page
/// (FamilyEditScreen); Add asks for a name first (FamilyNameScreen). Built by Tools > CricketVR >
/// Build Menu Prefabs with a row for each possible person; the unused ones are hidden.
/// </summary>
public class FamilyScreen : MenuScreen
{
    [System.Serializable]
    public class Row
    {
        public GameObject tile;
        public TextMeshProUGUI title, detail;
        public GameObject bat;
    }

    [SerializeField] private Row[] rows;
    [SerializeField] private GameObject addButton;

    public override void OnShow()
    {
        FamilyProfiles.Remember();   // what was changed in play shows on his row
        Refresh();
    }

    private void Refresh()
    {
        for (int i = 0; rows != null && i < rows.Length; i++)
        {
            FamilyMember m = FamilyProfiles.Get(i);
            Row row = rows[i];
            if (row.tile != null) row.tile.SetActive(m != null);
            if (m == null)
                continue;
            bool batting = i == FamilyProfiles.CurrentIndex;
            if (row.title != null)
                row.title.text = batting ? $"{m.name}  <size=75%><color=#22C55E>Batting</color></size>" : m.name;
            if (row.detail != null) row.detail.text = m.Summary;
            if (row.bat != null) row.bat.SetActive(!batting);
        }
        if (addButton != null) addButton.SetActive(!FamilyProfiles.IsFull);
    }

    // ---- Wired in the prefab ------------------------------------------------------------------

    public void OnBat(int i)
    {
        FamilyProfiles.Select(i);
        Refresh();
    }

    public void OnEdit(int i)
    {
        FamilyEditScreen.Editing = i;
        if (Root != null)
            Root.Push("familyEdit");
    }

    public void OnAdd()
    {
        FamilyNameScreen.Renaming = -1;
        if (Root != null)
            Root.Push("familyName");
    }
}
