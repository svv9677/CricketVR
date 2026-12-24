using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CricketVR.LocalMatch
{
    /// <summary>
    /// Interactive 2D cricket ground radar with drag-and-drop placement for all 9 fielders,
    /// quick presets, and real-time cricket fielding restriction validation via FieldSets.Valid.
    /// </summary>
    public sealed class WebFieldRadar : MonoBehaviour
    {
        [SerializeField] private RectTransform radarRect;
        [SerializeField] private RectTransform[] fielderDots = new RectTransform[LocalFieldRules.FielderCount];
        [SerializeField] private TextMeshProUGUI validationLabel;

        public Vector3[] FieldPositions { get; private set; } = new Vector3[LocalFieldRules.FielderCount];
        public LocalFieldRules.Validation LastValidation { get; private set; }
        public bool IsValid => LastValidation.isValid;
        /// The bowler sets the field (not the computer, bowling for him).
        public bool Interactable { get; set; } = true;

        public event Action<LocalFieldUpdate, Vector3[]> FieldChanged;

        private FieldSets.Ground ground;
        private string activePreset = "Standard";
        private float nextDragSendAt;
        private string limitText = "";
        /// The field of his own that is set (SavedFields), or -1; and how many of its men the limits moved.
        private int savedSlot = -1;
        private int savedMoved;
        public FieldSets.Ground Ground => ground;

        private void Awake()
        {
            // Its panel starts closed, so the match may have told it the over long before this.
            bool told = ground.boundary > 0f;
            if (!told)
                ground = LocalFieldRules.MakeGround(0, 5, eBattingStyle.RightHanded, eSwingType.Pace);
            for (int i = 0; i < fielderDots.Length; i++)
            {
                if (fielderDots[i] == null) continue;
                var drag = fielderDots[i].GetComponent<FielderDotDrag>() ?? fielderDots[i].gameObject.AddComponent<FielderDotDrag>();
                drag.Bind(this, i);
            }
            if (told)
                RevalidateAndRefresh();
            else
                ApplyPreset(LocalFieldRules.Preset.Standard, notify: false);
        }

        public void SetGroundContext(int over, int totalOvers, eBattingStyle hand, eSwingType bowlerType)
        {
            bool first = ground.boundary <= 0f;
            int was = ground.MaxOutsideNow;
            bool otherHand = !first && ground.offSign * (battingLeft(hand) ? -1f : 1f) < 0f;
            ground = LocalFieldRules.MakeGround(over, totalOvers, hand, bowlerType);
            limitText = LocalFieldRules.LimitText(over, totalOvers);
            // Another limit now (the powerplay is over, or a new innings has begun): a preset is set
            // again to make the most of it. A field he placed himself is his to change.
            // The other hand is batting: the field turns round with him.
            bool again = first || otherHand || was != ground.MaxOutsideNow;
            if (again && savedSlot >= 0)
                ApplySaved(savedSlot, notify: !first && Interactable);
            else if (again && Enum.TryParse(activePreset, out LocalFieldRules.Preset preset))
                ApplyPreset(preset, notify: !first && Interactable);
            else if (otherHand)
            {
                for (int i = 0; i < FieldPositions.Length; i++)
                    FieldPositions[i].z = -FieldPositions[i].z;
                RevalidateAndRefresh();
                if (Interactable) EmitFieldUpdate();
            }
            else
                RevalidateAndRefresh();
        }

        private static bool battingLeft(eBattingStyle hand) => hand == eBattingStyle.LeftHanded;

        /// One of his own fields (SavedFields). False: nothing is saved there.
        public bool ApplySaved(int slot, bool notify = true)
        {
            Vector3[] places = SavedFields.Load(slot, ground, out int moved);
            if (places == null)
                return false;
            activePreset = "Custom";
            savedSlot = slot;
            savedMoved = moved;
            for (int i = 0; i < places.Length; i++)
                FieldPositions[i] = places[i];
            RevalidateAndRefresh();
            if (notify)
                EmitFieldUpdate();
            return true;
        }

        public void SaveTo(int slot)
        {
            SavedFields.Save(slot, FieldPositions, ground);
            savedSlot = slot;
            savedMoved = 0;
        }

        public void ApplyPreset(LocalFieldRules.Preset preset, bool notify = true)
        {
            activePreset = preset.ToString();
            savedSlot = -1;
            savedMoved = 0;
            Vector3[] positions = LocalFieldRules.BuildPreset(preset, ground);
            for (int i = 0; i < LocalFieldRules.FielderCount && i < positions.Length; i++)
                FieldPositions[i] = positions[i];
            RevalidateAndRefresh();
            if (notify)
                EmitFieldUpdate();
        }

        public void ApplyPresetIndex(int index) =>
            ApplyPreset((LocalFieldRules.Preset)Mathf.Clamp(index, 0, 4), notify: true);

        public LocalFieldUpdate BuildUpdate()
        {
            var upd = new LocalFieldUpdate
            {
                presetName = activePreset,
                xs = new float[LocalFieldRules.FielderCount],
                zs = new float[LocalFieldRules.FielderCount],
            };
            for (int i = 0; i < LocalFieldRules.FielderCount; i++)
            {
                upd.xs[i] = FieldPositions[i].x;
                upd.zs[i] = FieldPositions[i].z;
            }
            return upd;
        }

        internal void OnDotDragged(int index, PointerEventData eventData, bool finalDrop)
        {
            if (!Interactable || radarRect == null || index < 0 || index >= LocalFieldRules.FielderCount)
                return;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(radarRect, eventData.position, eventData.pressEventCamera, out Vector2 local))
                return;

            float radiusPx = Mathf.Min(radarRect.rect.width, radarRect.rect.height) * 0.5f;
            if (radiusPx < 1f) return;

            Vector2 norm = local / radiusPx;
            if (norm.magnitude > 0.96f)
                norm = norm.normalized * 0.96f;

            activePreset = "Custom";
            savedSlot = -1;
            savedMoved = 0;
            FieldPositions[index] = LocalFieldRules.RadarToWorld(norm, ground.boundary);
            RevalidateAndRefresh();

            if (finalDrop || Time.unscaledTime >= nextDragSendAt)
            {
                nextDragSendAt = Time.unscaledTime + 0.1f;
                EmitFieldUpdate();
            }
        }

        private void EmitFieldUpdate()
        {
            if (!LastValidation.isValid)
                return;
            FieldChanged?.Invoke(BuildUpdate(), FieldPositions);
        }

        private void RevalidateAndRefresh()
        {
            LastValidation = LocalFieldRules.Validate(FieldPositions, ground);
            if (radarRect != null)
            {
                float radiusPx = Mathf.Min(radarRect.rect.width, radarRect.rect.height) * 0.5f;
                for (int i = 0; i < fielderDots.Length && i < FieldPositions.Length; i++)
                {
                    if (fielderDots[i] == null) continue;
                    Vector2 norm = LocalFieldRules.WorldToRadar(FieldPositions[i], ground.boundary);
                    fielderDots[i].anchoredPosition = norm * radiusPx;
                    Image img = fielderDots[i].GetComponent<Image>();
                    if (img != null)
                        img.color = LocalFieldRules.Offends(FieldPositions[i], ground, LastValidation)
                            ? new Color(0.94f, 0.27f, 0.27f)
                            : FieldSets.InsideRing(FieldPositions[i], ground)
                            ? new Color(0.22f, 0.74f, 0.97f)
                            : new Color(0.98f, 0.75f, 0.14f);
                }
            }

            if (validationLabel != null)
            {
                validationLabel.text = (limitText.Length > 0 ? $"<size=86%><color=#F59E0B>{limitText}</color></size>\n<size=86%>" : "") + (LastValidation.isValid
                    ? $"<color=#22C55E>{(savedMoved > 0 ? $"{savedMoved} moved to keep the limits" : "Legal Field")}</color> · Out {LastValidation.outside}/{LastValidation.maxOutside} · Leg {LastValidation.leg}/{LastValidation.maxLeg} · Behind {LastValidation.behindLeg}/{LastValidation.maxBehindLeg}"
                    : $"<color=#EF4444>Illegal: {LastValidation.reason}</color>");
            }
        }
    }

    public sealed class FielderDotDrag : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private WebFieldRadar owner;
        private int index;

        public void Bind(WebFieldRadar radar, int idx)
        {
            owner = radar;
            index = idx;
        }

        public void OnPointerDown(PointerEventData eventData) => owner?.OnDotDragged(index, eventData, false);
        public void OnDrag(PointerEventData eventData) => owner?.OnDotDragged(index, eventData, false);
        public void OnPointerUp(PointerEventData eventData) => owner?.OnDotDragged(index, eventData, true);
    }
}
