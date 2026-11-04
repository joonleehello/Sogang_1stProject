using Ofuda.Stages;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ofuda.UI
{
    /// <summary>
    /// One list row in the bag (prototype bag.ts): selection wash with a red edge, the item icon
    /// (PNG from IconSet, _locked variant when locked), a ring behind equipped items, the name and
    /// the right-hand tag. Locked names use the sans font, others the serif.
    /// </summary>
    public class BagRow : MonoBehaviour
    {
        public Image highlight, bar, icon, ring;
        public TMP_Text nameText, tagText;
        public TMP_FontAsset serif, sans;

        [Header("Name colours by state")]
        public Color owned = UiUtil.Hex(0xf4efe6);
        public Color equipped = UiUtil.Hex(0xffd9d9);
        public Color locked = UiUtil.Hex(0x6f675d);
        public Color sold = UiUtil.Hex(0x8a8174);
        [Header("Tag colours")]
        public Color tagNormal = UiUtil.Hex(0xa89e90);
        public Color tagEquipped = UiUtil.Hex(0xff9a9a);

        public RectTransform Rect => (RectTransform)transform;

        public void Set(BagItem it, bool selected)
        {
            string state = string.IsNullOrEmpty(it.state) ? "owned" : it.state;
            bool isLocked = state == "locked", isEquipped = state == "equipped";
            UiUtil.Show(highlight, selected);
            UiUtil.Show(bar, selected);
            if (icon)
            {
                var s = UiUtil.Icon(it.icon, isLocked);
                if (icon.sprite != s) icon.sprite = s;
            }
            UiUtil.Show(ring, isEquipped);
            if (nameText)
            {
                nameText.text = it.name ?? "";
                var f = isLocked ? (sans ? sans : UiFonts.Sans) : (serif ? serif : UiFonts.Serif);
                if (f && nameText.font != f) nameText.font = f;
                nameText.color = isLocked ? locked : state == "sold" ? sold : isEquipped ? equipped : owned;
            }
            if (tagText)
            {
                tagText.text = it.tag ?? "";
                tagText.color = isEquipped ? tagEquipped : tagNormal;
            }
        }
    }
}
