using TMPro;
using UnityEngine;

/// <summary>
/// A family member's name, on the same keyboard as a career's (OnScreenKeyboard): a new person's,
/// whose page opens next, or a new name for an old one.
/// </summary>
public class FamilyNameScreen : MenuScreen
{
    private const string DefaultHint = "The same name as on the laptop picks them in a Local Match.";

    /// Who is being renamed (-1: somebody new). Set before it is pushed.
    public static int Renaming = -1;

    [SerializeField] private TextMeshProUGUI heading, nameLine, hint;
    private string typed = "";

    public override void OnShow()
    {
        FamilyMember m = FamilyProfiles.Get(Renaming);
        typed = m != null ? m.name : "";
        // The first person is "Player 1" until he says who he is: nothing worth keeping.
        if (typed == "Player 1") typed = "";
        if (heading != null) heading.text = m != null ? $"Rename {m.name}" : "Who else is playing?";
        Show(DefaultHint);
    }

    private void Show(string message)
    {
        if (nameLine != null)
            nameLine.text = typed.Length == 0 ? "<color=#98A2B3>Name</color>" : typed + "<color=#8AB8FF>|</color>";
        if (hint != null) hint.text = message;
    }

    /// Why this name will not do, or null.
    public static string Problem(string name, int renaming)
    {
        if (!OnScreenKeyboard.IsValid(name))
            return "Type at least two letters.";
        int taken = FamilyProfiles.IndexOf(OnScreenKeyboard.Finish(name));
        return taken >= 0 && taken != renaming ? "Somebody already has that name." : null;
    }

    // ---- Wired in the prefab ------------------------------------------------------------------

    public void OnKey(string key) { typed = OnScreenKeyboard.Type(typed, key); Show(DefaultHint); }
    public void OnBackspace() { typed = OnScreenKeyboard.Backspace(typed); Show(DefaultHint); }

    public void OnDone()
    {
        string problem = Problem(typed, Renaming);
        if (problem != null)
        {
            Show($"<color=#FF6B4A>{problem}</color>");
            return;
        }
        string name = OnScreenKeyboard.Finish(typed);
        FamilyMember m = FamilyProfiles.Get(Renaming);
        if (m != null)
        {
            m.name = name;
            FamilyProfiles.Edited(m);
            OnBack();
            return;
        }
        int added = FamilyProfiles.Add(name);
        OnBack();
        if (added < 0 || Root == null)
            return;
        FamilyEditScreen.Editing = added;
        Root.Push("familyEdit");
    }
}
