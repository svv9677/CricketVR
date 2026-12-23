using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ball tracking's three answers, one under another: PITCHING, IMPACT, WICKETS. Each is dark until it is
/// known, then green (out), red (not out) or amber (umpire's call). On the replay's overlay in the headset
/// and on the bowler's laptop. Made by ReviewScreenBuilder.
/// </summary>
public class TrackingPanel : MonoBehaviour
{
    private static readonly string[] Names = { "PITCHING", "IMPACT", "WICKETS" };
    private static readonly Color Dark = new Color(0.04f, 0.06f, 0.12f, 0.88f), Green = new Color(0.10f, 0.55f, 0.25f, 0.95f),
                                  Red = new Color(0.78f, 0.13f, 0.16f, 0.95f), Amber = new Color(0.85f, 0.50f, 0.08f, 0.95f);

    [SerializeField] private Image[] rows = new Image[3];
    [SerializeField] private TMP_Text[] texts = new TMP_Text[3];

    private int shown = -1;

    public void Hide()
    {
        shown = -1;
        if (gameObject.activeSelf)
            gameObject.SetActive(false);
    }

    public void Show(in BallTracking read, bool pitching, bool impact, bool wickets)
    {
        int now = (pitching ? 1 : 0) + (impact ? 2 : 0) + (wickets ? 4 : 0);
        if (now == shown)
            return;
        shown = now;
        gameObject.SetActive(true);
        Row(0, pitching, read.pitching, read.pitchingText);
        Row(1, impact, read.impact, read.impactText);
        Row(2, wickets, read.wickets, read.wicketsText);
    }

    private void Row(int i, bool known, eTracking answer, string text)
    {
        rows[i].color = !known ? Dark : answer == eTracking.Yes ? Green : answer == eTracking.No ? Red : Amber;
        texts[i].text = known ? $"<size=70%>{Names[i]}</size>\n<b>{text}</b>" : $"<size=70%>{Names[i]}</size>";
    }
}
