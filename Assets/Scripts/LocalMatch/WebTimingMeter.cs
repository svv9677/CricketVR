using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Interactive timing/accuracy bar for locking a delivery on the laptop.
    /// First click starts the moving needle; second click (or Spacebar) locks the grade.
    /// </summary>
    public sealed class WebTimingMeter : MonoBehaviour
    {
        [SerializeField] private RectTransform barTrack;
        [SerializeField] private RectTransform yellowZone;
        [SerializeField] private RectTransform greenZone;
        [SerializeField] private RectTransform cursorMarker;
        [SerializeField] private TextMeshProUGUI gradeLabel;
        [SerializeField] private Image cursorImage;

        public bool IsRunning { get; private set; }
        public eTimingDifficulty Difficulty { get; private set; } = eTimingDifficulty.Medium;

        /// How wide the green is for the man bowling: tired or rattled it is narrower (BowlerSpell).
        public float GreenScale
        {
            get => greenScale;
            set
            {
                if (Mathf.Approximately(greenScale, value)) return;
                greenScale = value;
                DrawGreen();
            }
        }
        private float greenScale = 1f;

        public event Action<TimingMeter.Outcome> Locked;

        private float elapsed;
        private float currentCursor;

        public void Configure(eTimingDifficulty difficulty)
        {
            Difficulty = difficulty;
            TimingMeter.ZoneBounds(difficulty, out _, out float yellowHalf, out _, out _);
            if (yellowZone != null)
            {
                yellowZone.anchorMin = new Vector2(0.5f - yellowHalf * 0.5f, 0f);
                yellowZone.anchorMax = new Vector2(0.5f + yellowHalf * 0.5f, 1f);
                yellowZone.offsetMin = Vector2.zero;
                yellowZone.offsetMax = Vector2.zero;
            }
            DrawGreen();
            ResetMeter();
        }

        private float GreenHalf()
        {
            TimingMeter.ZoneBounds(Difficulty, out float green, out float yellow, out _, out _);
            return TimingMeter.Green(green, yellow, greenScale);
        }

        private void DrawGreen()
        {
            if (greenZone == null) return;
            float half = GreenHalf();
            greenZone.anchorMin = new Vector2(0.5f - half * 0.5f, 0f);
            greenZone.anchorMax = new Vector2(0.5f + half * 0.5f, 1f);
            greenZone.offsetMin = Vector2.zero;
            greenZone.offsetMax = Vector2.zero;
        }

        public void ResetMeter()
        {
            IsRunning = false;
            elapsed = 0f;
            currentCursor = 0f;
            UpdateCursorVisual();
            if (gradeLabel != null)
                gradeLabel.text = "Click Bowl to start timing";
        }

        public void Begin()
        {
            elapsed = UnityEngine.Random.Range(0f, 0.35f);
            IsRunning = true;
            if (gradeLabel != null)
                gradeLabel.text = "Press Bowl / Space on GREEN!";
        }

        public TimingMeter.Outcome LockNow()
        {
            IsRunning = false;
            TimingMeter.Outcome outcome = TimingMeter.Evaluate(
                currentCursor, Difficulty,
                UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value, greenScale);

            if (gradeLabel != null)
            {
                gradeLabel.text = outcome.grade == eTimingGrade.Green
                    ? "<color=#22C55E>PERFECT TIMING — Pinpoint!</color>"
                    : outcome.grade == eTimingGrade.Yellow
                        ? "<color=#F59E0B>GOOD — Slight scatter</color>"
                        : outcome.isNoBall
                            ? "<color=#EF4444>OVERSTEPPED — NO BALL!</color>"
                            : "<color=#EF4444>LOOSE — Heavy scatter</color>";
            }
            Locked?.Invoke(outcome);
            return outcome;
        }

        private void Update()
        {
            if (!IsRunning)
                return;
            elapsed += Time.unscaledDeltaTime;
            currentCursor = TimingMeter.CursorAt(elapsed, Difficulty);
            UpdateCursorVisual();
        }

        private void UpdateCursorVisual()
        {
            if (cursorMarker == null || barTrack == null)
                return;
            float norm = (currentCursor + 1f) * 0.5f;
            Rect r = barTrack.rect;
            cursorMarker.anchoredPosition = new Vector2(Mathf.Lerp(r.xMin, r.xMax, norm), 0f);
            if (cursorImage != null)
            {
                TimingMeter.ZoneBounds(Difficulty, out _, out float y, out _, out _);
                float g = GreenHalf();
                float abs = Mathf.Abs(currentCursor);
                cursorImage.color = abs <= g ? new Color(0.13f, 0.77f, 0.37f)
                                  : abs <= y ? new Color(0.96f, 0.62f, 0.04f)
                                             : new Color(0.94f, 0.27f, 0.27f);
            }
        }
    }
}
