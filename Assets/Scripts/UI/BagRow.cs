using Game.Stages;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// One list row on the bag's paper sheet: the item icon (PNG from IconSet, _locked variant when
    /// locked), a red ink disc behind equipped items plus a red stamp on the icon's corner, the name
    /// in ink and the right-hand tag.
    /// The selected row gets a blood-red brush stroke (a sliced sprite, so its ragged ends keep their
    /// size) that grows in from the left and pokes out past the row; its text turns white.
    /// <see cref="BagScreen"/> sets where the stroke starts and ends and where the tag sits.
    /// Locked names use the sans font, others the serif.
    /// </summary>
    public class BagRow : MonoBehaviour
    {
        public Image stroke, icon, ring;
        [Tooltip("Red stamp on the icon's corner for equipped items (끼움 on seals, O on the thrown talisman, 여기 on the current stage).")]
        public RectTransform badge;
        public TMP_Text badgeText;
        public TMP_Text nameText, tagText;
        public TMP_FontAsset serif, sans;
        [Tooltip("Seconds the selection stroke takes to paint in.")]
        public float strokeIn = 0.12f;
        [Tooltip("The stroke starts this wide (fraction of its full width) and grows to full.")]
        public float strokeFrom = 0.35f;
        [HideInInspector] public float strokeX = -150f, strokeW = 810f;

        [Header("Name colours by state (on paper)")]
        public Color owned = UiUtil.Hex(0x211c17);
        public Color equipped = UiUtil.Hex(0x8a1c26);
        public Color locked = UiUtil.Hex(0xa39a8c);
        public Color sold = UiUtil.Hex(0x9d9488);
        public Color selectedText = UiUtil.Hex(0xfbf6ee);
        [Header("Tag colours")]
        public Color tagNormal = UiUtil.Hex(0x6f675d);
        public Color tagEquipped = UiUtil.Hex(0x8a1c26);
        public Color tagSelected = UiUtil.Hex(0xf3d9d9);

        bool wasSelected;
        float selectedAt;

        public RectTransform Rect => (RectTransform)transform;

        /// <summary>Where the selection stroke runs (row coordinates) and where the tag's right edge sits; the row (and its mouse area) reaches just past the tag.</summary>
        public void Layout(float strokeLeft, float strokeRight, float tagRight)
        {
            strokeX = strokeLeft; strokeW = strokeRight - strokeLeft;
            var r = Rect;
            if (!Mathf.Approximately(r.sizeDelta.x, tagRight + 30f)) r.sizeDelta = new Vector2(tagRight + 30f, r.sizeDelta.y);
            if (tagText)
            {
                var rt = tagText.rectTransform;
                if (!Mathf.Approximately(rt.anchoredPosition.x, tagRight)) rt.anchoredPosition = new Vector2(tagRight, rt.anchoredPosition.y);
            }
        }

        public void Set(BagItem it, bool selected, string badgeLabel = null)
        {
            string state = string.IsNullOrEmpty(it.state) ? "owned" : it.state;
            bool isLocked = state == "locked", isEquipped = state == "equipped";
            float now = Time.unscaledTime;
            if (selected && !wasSelected) selectedAt = now;
            wasSelected = selected;

            UiUtil.Show(stroke, selected);
            if (selected && stroke)
            {
                float t = strokeIn > 0 ? Mathf.Clamp01((now - selectedAt) / strokeIn) : 1f;
                float e = 1f - (1f - t) * (1f - t);
                var rt = stroke.rectTransform;
                rt.anchoredPosition = new Vector2(strokeX, rt.anchoredPosition.y);
                rt.sizeDelta = new Vector2(strokeW * Mathf.Lerp(strokeFrom, 1f, e), rt.sizeDelta.y);
            }
            if (icon)
            {
                var s = UiUtil.Icon(it.icon, isLocked);
                if (icon.sprite != s) icon.sprite = s;
            }
            UiUtil.Show(ring, isEquipped);
            bool stamp = isEquipped && !string.IsNullOrEmpty(badgeLabel);
            UiUtil.Show(badge, stamp);
            if (stamp && badgeText && badgeText.text != badgeLabel) badgeText.text = badgeLabel;
            if (nameText)
            {
                nameText.text = it.name ?? "";
                var f = isLocked ? (sans ? sans : UiFonts.Sans) : (serif ? serif : UiFonts.Serif);
                if (f && nameText.font != f) nameText.font = f;
                nameText.color = selected ? selectedText : isLocked ? locked : state == "sold" ? sold : isEquipped ? equipped : owned;
            }
            if (tagText)
            {
                tagText.text = it.tag ?? "";
                tagText.color = selected ? tagSelected : isEquipped ? tagEquipped : tagNormal;
            }
        }
    }
}
