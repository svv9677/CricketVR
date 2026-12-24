using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Teams side by side in a row that slides: the chosen one in the middle, larger, with its neighbours
/// either side and round from the last to the first. The arrows, a click on any card and a drag all move
/// it. In the headset's menu (TeamsScreen) and on the laptop's setup panel. The cards are made by
/// TeamCarouselBuilder; one more than shows waits at each end, to slide in.
/// </summary>
public class TeamCarousel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [System.Serializable]
    public class Card
    {
        public RectTransform root;
        public CanvasGroup group;
        public Image frame, shirt, trim;
        public TextMeshProUGUI code, label;
    }

    [SerializeField] private RectTransform strip;
    [SerializeField] private Card[] cards = new Card[0];
    [Tooltip("From one card's middle to the next.")]
    [SerializeField] private float pitch = 118f;

    private const float SlideTime = 0.18f, SideScale = 0.86f, SideAlpha = 0.55f;
    private static readonly Color Chosen = new Color(0.95f, 0.96f, 0.97f), Other = new Color(1f, 1f, 1f, 0.12f);

    private IReadOnlyList<SquadTeam> teams = new SquadTeam[0];
    private int selected;
    private float offset, dragFrom;

    /// Another team has been picked here.
    public event System.Action<SquadTeam> Changed;
    public SquadTeam Selected => teams.Count > 0 ? teams[selected] : null;

    public void Show(IReadOnlyList<SquadTeam> of, string id)
    {
        teams = of;
        selected = 0;
        for (int i = 0; i < teams.Count; i++)
            if (teams[i].id == id) selected = i;
        offset = 0f;
        Refresh();
    }

    /// Wired to the arrows (-1, +1) and to each card (how far it is from the middle).
    public void OnStep(int by)
    {
        if (teams.Count == 0 || by == 0)
            return;
        selected = Wrap(selected + by, teams.Count);
        offset += by * pitch;      // where they were, to slide from
        Refresh();
        Changed?.Invoke(Selected);
    }

    public static int Wrap(int i, int n) => ((i % n) + n) % n;

    /// How many cards a drag of `across` moves it: to the left brings on the next.
    public static int Steps(float across, float pitch) => Mathf.RoundToInt(-across / pitch);

    private void Refresh()
    {
        int middle = cards.Length / 2;
        for (int i = 0; i < cards.Length; i++)
        {
            Card c = cards[i];
            bool any = teams.Count > 0;
            c.root.gameObject.SetActive(any);
            if (!any) continue;
            SquadTeam t = teams[Wrap(selected + i - middle, teams.Count)];
            c.shirt.color = t.shirt;
            c.trim.color = t.trim;
            c.code.text = t.code;
            c.code.color = Ink(t.shirt);
            c.label.text = t.name;
            c.frame.color = i == middle ? Chosen : Other;
        }
        Place();
    }

    /// Black or white, whichever reads on this shirt.
    public static Color Ink(Color shirt) =>
        0.299f * shirt.r + 0.587f * shirt.g + 0.114f * shirt.b > 0.6f ? new Color(0.06f, 0.07f, 0.09f) : Color.white;

    private void Place()
    {
        int middle = cards.Length / 2;
        for (int i = 0; i < cards.Length; i++)
        {
            float x = (i - middle) * pitch + offset;
            float near = Mathf.Clamp01(1f - Mathf.Abs(x) / pitch);
            cards[i].root.anchoredPosition = new Vector2(x, 0f);
            cards[i].root.localScale = Vector3.one * Mathf.Lerp(SideScale, 1f, near);
            cards[i].group.alpha = Mathf.Lerp(SideAlpha, 1f, near);
        }
    }

    private bool dragging;

    private void Update()
    {
        if (dragging || offset == 0f)
            return;
        offset = Mathf.MoveTowards(offset, 0f, Mathf.Max(Mathf.Abs(offset), pitch * 0.2f) * Time.unscaledDeltaTime / SlideTime * 2f);
        Place();
    }

    private bool Along(PointerEventData e, out float x)
    {
        bool ok = RectTransformUtility.ScreenPointToLocalPointInRectangle(strip, e.position, e.pressEventCamera, out Vector2 at);
        x = at.x;
        return ok;
    }

    public void OnBeginDrag(PointerEventData e)
    {
        dragging = Along(e, out dragFrom);
        dragFrom -= offset;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging || !Along(e, out float x))
            return;
        offset = Mathf.Clamp(x - dragFrom, -pitch, pitch);
        Place();
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging)
            return;
        dragging = false;
        int by = Steps(offset, pitch);
        if (by != 0)
            OnStep(by);
    }

    private void OnDisable()
    {
        dragging = false;
        offset = 0f;
    }
}
