using TMPro;
using UnityEngine;

/// <summary>
/// The Bowling page's open-nets rows (built by SettingsPanelBuilder; the page itself is shown only
/// in free nets, ModeMenus.ShowsMatchTuning): "‹ value ›" steppers for OpenNets' action, delivery
/// and wicket. The delivery list is the bowler on's repertoire, so it follows a change of bowler.
/// </summary>
public class OpenNetsPanel : MonoBehaviour
{
    public TextMeshProUGUI action, delivery, wicket;
    private eBowlerKind shownKind = (eBowlerKind)(-1);

    private void OnEnable() => Show();

    private void Update()
    {
        if (Kind() != shownKind)
            Show();
    }

    public void OnActionStep(int step)
    {
        var list = OpenNets.Actions();
        OpenNets.Action = list[OpenNets.Step(Mathf.Max(0, list.IndexOf(OpenNets.Action)), step, list.Count)];
        OpenNets.Log();
        Show();
    }

    public void OnDeliveryStep(int step)
    {
        var list = OpenNets.DeliveryChoices(Kind());
        int at = Mathf.Max(0, list.IndexOf(OpenNets.DeliveryFor(Kind())));
        OpenNets.Delivery = list[OpenNets.Step(at, step, list.Count)];
        OpenNets.Log();
        Show();
    }

    public void OnWicketStep(int step)
    {
        OpenNets.Wicket = (OpenNets.eWicket)OpenNets.Step((int)OpenNets.Wicket, step, 3);
        OpenNets.Log();
        Show();
    }

    private static eBowlerKind Kind()
    {
        HUD hud = HUD.Instance;
        return hud != null && hud.CurrentBowler != null ? hud.CurrentBowler.Kind : eBowlerKind.Fast;
    }

    private void Show()
    {
        shownKind = Kind();
        if (action != null)
            action.text = OpenNets.ActionLabel(OpenNets.Action);
        if (delivery != null)
            delivery.text = OpenNets.DeliveryLabel(OpenNets.DeliveryFor(shownKind), shownKind);
        if (wicket != null)
            wicket.text = OpenNets.WicketLabel(OpenNets.Wicket);
    }
}
