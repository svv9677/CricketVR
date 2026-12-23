using TMPro;
using UnityEngine;

/// <summary>
/// One person's page (FamilyProfiles): hand, controller, bat width, the pace he faces, height and
/// running. Every change is kept at once, and is in force at once if he is batting. The grip is not
/// set here, there is no bat in the menu: it says whose it is and where to calibrate it.
/// </summary>
public class FamilyEditScreen : MenuScreen
{
    private const float HeightStep = 0.05f;

    /// Whose page: set before it is pushed.
    public static int Editing;

    [SerializeField] private TextMeshProUGUI title, height, note;
    [SerializeField] private SegmentedControl hand, controller, bat, pace, running;
    [SerializeField] private GameObject normalRow, confirmRow, deleteButton;
    [SerializeField] private TextMeshProUGUI question;

    private FamilyMember Member => FamilyProfiles.Get(Editing) ?? FamilyProfiles.Current;

    public override void OnShow()
    {
        FamilyProfiles.Remember();
        Asking(false);
        Refresh();
    }

    private void Refresh()
    {
        FamilyMember m = Member;
        if (title != null) title.text = m.name;
        if (hand != null) hand.SetValueWithoutNotify(m.LeftHanded ? 1 : 0);
        bool left = m.batController == GameSettings.FollowStance ? m.LeftHanded : m.batController == GameSettings.LeftController;
        if (controller != null) controller.SetValueWithoutNotify(left ? 1 : 0);
        if (bat != null) bat.SetValueWithoutNotify(Mathf.Clamp(m.bat - (int)eDifficulty.Easy, 0, 2));
        if (pace != null) pace.SetValueWithoutNotify((int)m.Pace);
        if (running != null) running.SetValueWithoutNotify(m.autoRun ? 1 : 0);
        if (height != null) height.text = HeightText(m.height);
        if (note != null)
            note.text = m.HasGrip ? "Has their own bat grip."
                                  : "No bat grip yet: choose Bat, then Settings > Batting > Calibrate.";
        if (deleteButton != null) deleteButton.SetActive(FamilyProfiles.Count > 1);
    }

    public static string HeightText(float metres) =>
        Mathf.Abs(metres) < 0.005f ? "As the headset" : $"{metres * 100f:+0;-0} cm";

    private void Changed()
    {
        FamilyProfiles.Edited(Member);
        Refresh();
    }

    private void Asking(bool on)
    {
        if (normalRow != null) normalRow.SetActive(!on);
        if (confirmRow != null) confirmRow.SetActive(on);
        if (on && question != null) question.text = $"Delete {Member.name}?";
    }

    // ---- Wired in the prefab ------------------------------------------------------------------

    public void OnHand(int i) { Member.hand = (int)(i == 1 ? eBattingStyle.LeftHanded : eBattingStyle.RightHanded); Changed(); }
    public void OnController(int i) { Member.batController = i == 1 ? GameSettings.LeftController : GameSettings.RightController; Changed(); }
    public void OnBat(int i) { Member.bat = (int)eDifficulty.Easy + i; Changed(); }
    public void OnPace(int i) { Member.pace = i; Changed(); }
    public void OnRunning(int i) { Member.autoRun = i == 1; Changed(); }

    public void OnHeight(int step)
    {
        float to = Mathf.Round((Member.height + step * HeightStep) * 100f) / 100f;
        Member.height = Mathf.Clamp(to, GameSettings.MinCameraHeight, GameSettings.MaxCameraHeight);
        Changed();
    }

    public void OnRename()
    {
        FamilyNameScreen.Renaming = Editing;
        if (Root != null)
            Root.Push("familyName");
    }

    public void OnDelete() => Asking(true);
    public void OnKeep() => Asking(false);

    public void OnConfirmDelete()
    {
        FamilyProfiles.Remove(Editing);
        OnBack();
    }
}
