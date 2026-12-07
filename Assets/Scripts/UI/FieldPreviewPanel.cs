using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// The field at a glance beside the between-balls dock: a round ground from above, the batter's way
/// up (FieldPreview), with the fielders, keeper and bowler, and a banner when the field has been
/// changed since the last ball was bowled. Nothing to press. It sits on the NextBallMenu root (the
/// view is a child of the dock, so it shows, hides and moves with it) and redraws only when the
/// field, the batting hand or the keeper's depth changes.
///
/// "The last ball's field" is taken as each ball is bowled, so there is none - and no banner - before
/// the first ball, including the first after Continue Match, or at the start of an innings.
/// </summary>
public class FieldPreviewPanel : MonoBehaviour
{
    private const float CheckEvery = 0.4f;

    [SerializeField] private GameObject view;
    [Tooltip("The circle; its radius is the rope.")]
    [SerializeField] private RectTransform ground;
    [Tooltip("The 30-yard circle and pitch, drawn for the default rope and scaled to this one.")]
    [SerializeField] private RectTransform markings;
    [SerializeField] private RectTransform[] fielderDots;
    [SerializeField] private RectTransform keeperDot, bowlerDot, batterDot;
    [SerializeField] private TMP_Text leftSide, rightSide;
    [SerializeField] private GameObject banner;

    private readonly List<Vector3> marks = new List<Vector3>(11);
    private readonly List<Vector3> drawn = new List<Vector3>(11);
    private readonly List<Vector3> bowledTo = new List<Vector3>(11);
    private AnimatedFielderManagement field;
    private eBattingStyle drawnHand;
    private float drawnKeeperX, nextCheck;
    private bool subscribed;

    private void Start()
    {
        if (Main.Instance == null)
            return;
        Main.Instance.onGameStateChanged += OnGameState;
        subscribed = true;
    }

    private void OnDestroy()
    {
        if (subscribed && Main.Instance != null)
            Main.Instance.onGameStateChanged -= OnGameState;
    }

    private void OnGameState()
    {
        if (Main.Instance.gameState != eGameState.InGame_DeliverBall)
            return;
        ReadMarks(bowledTo);
        drawn.Clear();          // redraw next time up: the banner is judged against this ball
    }

    private void LateUpdate()
    {
        if (view == null || !view.activeInHierarchy)
        {
            nextCheck = 0f;
            return;
        }
        Main inst = Main.Instance;
        if (inst == null || Time.unscaledTime < nextCheck)
            return;
        nextCheck = Time.unscaledTime + CheckEvery;
        ReadMarks(marks);
        float keeperX = FieldSets.KeeperX(inst.swingType);
        if (drawn.Count > 0 && inst.BattingStyle == drawnHand && keeperX == drawnKeeperX &&
            !FieldPreview.Changed(drawn, marks, 0.5f))
            return;
        drawn.Clear();
        drawn.AddRange(marks);
        drawnHand = inst.BattingStyle;
        drawnKeeperX = keeperX;
        HUD hud = HUD.Instance;
        bool newInnings = hud != null && hud.Overs == 0 && hud.Balls == 0 && hud.Runs == 0 && hud.Wickets == 0;
        Draw(marks, drawnHand, keeperX, !newInnings && FieldPreview.Changed(bowledTo, marks));
    }

    private static void ReadMarks(List<Vector3> into)
    {
        into.Clear();
        foreach (AnimatedFielder f in AnimatedFielder.All)
            if (f != null && !f.IsBowler && f.isActiveAndEnabled)
                into.Add(f.StartPosition);
    }

    /// Also the editor's preview render.
    public void Draw(IReadOnlyList<Vector3> fielders, eBattingStyle hand, float keeperX, bool changed)
    {
        if (field == null)
            field = FindFirstObjectByType<AnimatedFielderManagement>();
        float boundary = field != null ? field.BoundaryRadius : CricketVR.LocalMatch.LocalFieldRules.DefaultBoundary;
        float radius = ground.rect.width * 0.5f;
        markings.localScale = Vector3.one * (CricketVR.LocalMatch.LocalFieldRules.DefaultBoundary / boundary);

        for (int i = 0; i < fielderDots.Length; i++)
        {
            bool used = i < fielders.Count;
            fielderDots[i].gameObject.SetActive(used);
            if (used)
                fielderDots[i].anchoredPosition = FieldPreview.ToMap(fielders[i], boundary) * radius;
        }
        float off = FieldPreview.OffSide(hand);
        keeperDot.anchoredPosition = FieldPreview.ToMap(new Vector3(keeperX, 0f, 0f), boundary) * radius;
        bowlerDot.anchoredPosition = FieldPreview.ToMap(new Vector3(BallDelivery.BowlerStumpsX, 0f, 0f), boundary) * radius;
        // The batter stands to the leg side of his stumps.
        batterDot.anchoredPosition = FieldPreview.ToMap(new Vector3(BallDelivery.BatsmanStumpsX, 0f, -1.2f * off), boundary) * radius;
        leftSide.text = off > 0f ? "LEG" : "OFF";
        rightSide.text = off > 0f ? "OFF" : "LEG";
        banner.SetActive(changed);
    }
}
