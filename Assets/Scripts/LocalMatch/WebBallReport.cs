using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// The last ball, on the bowler's screen (G1): the stumps from his end with where the ball passed them,
    /// or would have, and beside them what it did in words (LocalBallReport).
    /// </summary>
    public sealed class WebBallReport : MonoBehaviour
    {
        /// The picture is this many metres across and high; the stumps are drawn to the same scale.
        public const float Across = 1.6f, High = 1.6f;

        [SerializeField] private TextMeshProUGUI title, words, offSide, legSide;
        [SerializeField] private RectTransform picture, ball;
        [SerializeField] private Image ballImage;

        public void Show(LocalBallReport r, bool leftHanded)
        {
            if (r == null) return;
            gameObject.SetActive(true);
            var rating = (eBallRating)r.rating;
            title.text = r.title;
            title.color = rating == eBallRating.Good ? new Color(0.13f, 0.77f, 0.37f)
                        : rating == eBallRating.Fair ? new Color(0.96f, 0.62f, 0.04f) : new Color(0.94f, 0.27f, 0.27f);
            words.text = $"<b>{r.where}</b>\n{r.stumps}\n{r.batter}" + (string.IsNullOrEmpty(r.tip) ? "" : $"\n<color=#F59E0B>{r.tip}</color>");
            ball.anchoredPosition = Place(r.stumpLine, r.stumpHeight, leftHanded, picture.rect.size);
            ballImage.color = r.wouldHit ? new Color(0.94f, 0.27f, 0.27f) : new Color(0.22f, 0.74f, 0.97f);
            // From the bowler's end a right-hander's off side is on the left.
            offSide.text = leftHanded ? "LEG" : "OFF";
            legSide.text = leftHanded ? "OFF" : "LEG";
        }

        public void Hide() => gameObject.SetActive(false);

        /// From the bottom middle of the picture; a ball further out is drawn at its edge.
        public static Vector2 Place(float line, float height, bool leftHanded, Vector2 size)
        {
            float x = Mathf.Clamp(line * (leftHanded ? 1f : -1f), -Across * 0.47f, Across * 0.47f);
            float y = Mathf.Clamp(height, 0.03f, High * 0.96f);
            return new Vector2(x / Across * size.x, y / High * size.y);
        }
    }
}
