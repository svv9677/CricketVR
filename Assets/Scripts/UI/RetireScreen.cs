using TMPro;
using UnityEngine;

/// <summary>
/// Handing the headset over in the middle of an innings (2026-12-23), from the pause card between balls:
/// the batter on strike retires, hurt (no wicket, and he may bat again after the last man) or out (a
/// wicket), and the next person's own grip, height and handicap go in for the next batter. In Quick Play
/// and a Local Match only; HUD.Retire keeps the book.
/// </summary>
public class RetireScreen : MenuScreen
{
    [SerializeField] private TMP_Text batter;
    [SerializeField] private TMP_Text next;
    [Tooltip("Hidden with only one person in the headset.")]
    [SerializeField] private GameObject nextRow;
    [Tooltip("Hidden when a wicket would end the innings.")]
    [SerializeField] private GameObject outButton;

    private int chosen;

    /// Between balls, in a match this belongs to, with somebody still to come in.
    public static bool Offered
    {
        get
        {
            Main main = Main.Instance;
            return main != null && HUD.Instance != null && ModeMenus.Current == ePlayMode.QuickPlay && !MatchFlow.Over &&
                   main.gameState == eGameState.InGame_Ready && HUD.Instance.CanRetire(true);
        }
    }

    public override void OnShow()
    {
        // The next person round the list, as at the innings break.
        chosen = (FamilyProfiles.CurrentIndex + 1) % FamilyProfiles.Count;
        Refresh();
    }

    private void Refresh()
    {
        HUD hud = HUD.Instance;
        if (hud == null)
            return;
        batter.text = $"{hud.CurrentBatsman.Name}  {HUD.RunsAndBalls(hud.CurrentBatsman)}  goes off";
        nextRow.SetActive(FamilyProfiles.Count > 1);
        FamilyMember m = FamilyProfiles.Get(chosen);
        next.text = m != null ? m.name : "";
        outButton.SetActive(hud.CanRetire(false));
    }

    public void OnNext(int step)
    {
        chosen = (chosen + step + FamilyProfiles.Count) % FamilyProfiles.Count;
        Refresh();
    }

    public void OnHurt() => Retire(true);
    public void OnOut() => Retire(false);

    private void Retire(bool hurt)
    {
        if (!Offered)
            return;
        // Whoever it is first: the innings may be told of the new batter's hand.
        FamilyProfiles.Select(chosen);
        HUD.Instance.Retire(hurt);
        Time.timeScale = 1f;
        if (Root != null)
            Root.Close();
    }
}
