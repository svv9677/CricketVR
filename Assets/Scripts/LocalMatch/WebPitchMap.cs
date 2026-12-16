using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Interactive top-down cricket pitch spot picker viewed from the bowler's perspective
    /// looking UP toward the batsman (matching the BroadcastCamera view):
    /// - Top (+Y) = Batsman's stumps (Yorker / Full); Bottom (-Y) = Short / Bouncer.
    /// - Left (-X) = +Z (OFF side for Right-Hander, LEG side for Left-Hander).
    /// - Right (+X) = -Z (LEG side for Right-Hander, OFF side for Left-Hander).
    /// </summary>
    public sealed class WebPitchMap : MonoBehaviour, IPointerDownHandler, IDragHandler
    {
        public const float PitchXBottom = -2.5f;    // Short / Bouncer (closer to bowler)
        public const float PitchXTop = 9.0f;        // Yorker (just inside batsman's popping crease)
        public const float LineMin = -0.95f;        // Down leg side (batter frame)
        public const float LineMax = 1.05f;         // Wide outside off (batter frame)

        [SerializeField] private RectTransform mapRect;
        [SerializeField] private RectTransform targetMarker;
        [SerializeField] private RectTransform lastBallMarker;
        [SerializeField] private TextMeshProUGUI spotLabel;
        [SerializeField] private TextMeshProUGUI leftSideLabel;
        [SerializeField] private TextMeshProUGUI rightSideLabel;

        public float TargetPitchX { get; private set; } = 3.8f;     // Good length default
        public float TargetLineZ { get; private set; } = 0.22f;     // Outside off channel
        public bool Interactable { get; set; } = true;
        public bool LeftHandedBatter { get; private set; }

        public event Action<float, float> SpotChanged;

        private void Awake()
        {
            if (mapRect == null)
                mapRect = transform as RectTransform;
            if (lastBallMarker != null)
                lastBallMarker.gameObject.SetActive(false);
            SetBattingHand(false);
        }

        public void SetBattingHand(bool leftHanded)
        {
            LeftHandedBatter = leftHanded;
            // Looking from bowler UP toward batsman:
            // Right-hander: OFF is LEFT, LEG is RIGHT (standard TV broadcast).
            // Left-hander:  LEG is LEFT, OFF is RIGHT.
            if (leftSideLabel != null) leftSideLabel.text = leftHanded ? "LEG" : "OFF";
            if (rightSideLabel != null) rightSideLabel.text = leftHanded ? "OFF" : "LEG";
            RefreshVisuals();
        }

        public void ShowLastBall(float actualPitchX, float actualLineZ)
        {
            if (lastBallMarker == null || mapRect == null) return;
            lastBallMarker.gameObject.SetActive(true);
            PositionMarker(lastBallMarker, actualPitchX, actualLineZ);
        }

        public void HideLastBall()
        {
            if (lastBallMarker != null)
                lastBallMarker.gameObject.SetActive(false);
        }

        public void OnPointerDown(PointerEventData eventData) => UpdateFromPointer(eventData);
        public void OnDrag(PointerEventData eventData) => UpdateFromPointer(eventData);

        private void UpdateFromPointer(PointerEventData eventData)
        {
            if (!Interactable || mapRect == null)
                return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(mapRect, eventData.position, eventData.pressEventCamera, out Vector2 local))
                return;

            Rect r = mapRect.rect;
            float u = Mathf.Clamp01((local.x - r.xMin) / Mathf.Max(1f, r.width));
            float v = Mathf.Clamp01((local.y - r.yMin) / Mathf.Max(1f, r.height));

            // RHB: left (u=0) = +off (LineMax), right (u=1) = leg (LineMin).
            // LHB: left (u=0) = leg (LineMin), right (u=1) = +off (LineMax).
            float offU = LeftHandedBatter ? u : (1f - u);
            TargetPitchX = Mathf.Lerp(PitchXBottom, PitchXTop, v);
            TargetLineZ = Mathf.Lerp(LineMin, LineMax, offU);

            RefreshVisuals();
            SpotChanged?.Invoke(TargetPitchX, TargetLineZ);
        }

        private void RefreshVisuals()
        {
            if (targetMarker != null && mapRect != null)
                PositionMarker(targetMarker, TargetPitchX, TargetLineZ);
            if (spotLabel != null)
                spotLabel.text = $"{DescribeLength(TargetPitchX)} · {DescribeLine(TargetLineZ)}";
        }

        private void PositionMarker(RectTransform marker, float pitchX, float lineZ)
        {
            Rect r = mapRect.rect;
            float v = Mathf.InverseLerp(PitchXBottom, PitchXTop, pitchX);
            float offU = Mathf.InverseLerp(LineMin, LineMax, lineZ);
            float u = LeftHandedBatter ? offU : (1f - offU);
            marker.anchoredPosition = new Vector2(
                Mathf.Lerp(r.xMin, r.xMax, u),
                Mathf.Lerp(r.yMin, r.yMax, v));
        }

        public static string DescribeLength(float pitchX)
        {
            float dist = BallDelivery.BatsmanStumpsX - pitchX;
            if (dist < 2.2f) return "Yorker";
            if (dist < 5.0f) return "Full";
            if (dist < 7.8f) return "Good";
            if (dist < 10.5f) return "Short";
            return "Bouncer";
        }

        public static string DescribeLine(float lineZ)
        {
            if (lineZ > 0.65f) return "Wide Off";
            if (lineZ > 0.20f) return "Outside Off";
            if (lineZ >= -0.12f) return "Stumps";
            if (lineZ >= -0.45f) return "Leg Stump";
            return "Down Leg";
        }
    }
}
