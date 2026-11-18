using System.Collections.Generic;
using Game.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Korean TextMeshPro fonts from Resources: Fonts/Serif SDF (NanumMyeongjo, the dialogue font).
    /// The game uses this one font for all text (2026-11-08), so <see cref="Sans"/> also returns it;
    /// Fonts/Sans SDF (NanumGothic) stays in the project but is no longer used. Falls back to the TMP default font.
    /// </summary>
    public static class UiFonts
    {
        /// <summary>
        /// The game's text look: no outline, a faint soft drop shadow down and to the right. Used for every
        /// text that used to carry an outline (HUD, title, prompts), so it reads on bright art without a rim.
        /// </summary>
        public static void SoftShadow(Material m)
        {
            if (!m) return;
            m.DisableKeyword(ShaderUtilities.Keyword_Outline);
            if (m.HasProperty("_OutlineWidth")) m.SetFloat("_OutlineWidth", 0f);
            if (m.HasProperty(ShaderUtilities.ID_FaceDilate)) m.SetFloat(ShaderUtilities.ID_FaceDilate, 0f);
            m.EnableKeyword(ShaderUtilities.Keyword_Underlay);
            if (m.HasProperty(ShaderUtilities.ID_UnderlayColor)) m.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.55f));
            if (m.HasProperty(ShaderUtilities.ID_UnderlayOffsetX)) m.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.45f);
            if (m.HasProperty(ShaderUtilities.ID_UnderlayOffsetY)) m.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.55f);
            if (m.HasProperty(ShaderUtilities.ID_UnderlayDilate)) m.SetFloat(ShaderUtilities.ID_UnderlayDilate, 0.1f);
            if (m.HasProperty(ShaderUtilities.ID_UnderlaySoftness)) m.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.55f);
        }

        public const string SerifPath = "Fonts/Serif SDF", SansPath = "Fonts/Sans SDF";
        static TMP_FontAsset serif;
        public static TMP_FontAsset Serif => serif ? serif : serif = Load(SerifPath);
        public static TMP_FontAsset Sans => Serif;

        static TMP_FontAsset Load(string path)
        {
            var f = Resources.Load<TMP_FontAsset>(path);
            return f ? f : TMP_Settings.defaultFontAsset;
        }
    }

    /// <summary>Small helpers shared by the HUD views: alpha, visibility and icon lookup.</summary>
    public static class UiUtil
    {
        public static Color Hex(uint rgb, float a = 1f) => Palette.Hex(rgb, a);

        public static void Alpha(Graphic g, float a)
        {
            if (!g) return;
            var c = g.color; c.a = a; g.color = c;
        }

        /// <summary>Set the colour but keep a separate alpha.</summary>
        public static void Tint(Graphic g, Color c, float a)
        {
            if (!g) return;
            c.a = a; g.color = c;
        }

        public static void Show(Component c, bool on) { if (c) Show(c.gameObject, on); }

        public static void Show(GameObject go, bool on) { if (go && go.activeSelf != on) go.SetActive(on); }

        public static void Text(TMP_Text t, string s) { if (t) t.text = s ?? ""; }

        /// <summary>The 엽전 picture inside a TMP text (Resources/Sprite Assets/Coin, tinted with the text colour).</summary>
        public const string Coin = "<sprite=\"Coin\" name=\"coin\" tint=1>";

        /// <summary>Prototype drawIcon names to IconSet ids ('tal_fire' -> talisman_fire, 'bundle' -> pouch).</summary>
        public static string IconId(string icon)
        {
            if (string.IsNullOrEmpty(icon)) return "seal";
            if (icon.StartsWith("tal_")) return "talisman_" + icon.Substring(4);
            if (icon == "bundle") return "pouch";
            return icon;
        }

        /// <summary>The PNG for an item icon; the _locked variant when locked, the plain one if that is missing.</summary>
        public static Sprite Icon(string icon, bool locked)
        {
            var id = IconId(icon);
            var s = locked ? IconSet.Sprite(id + "_locked") : null;
            if (!s) s = IconSet.Sprite(id);
            // a seal without its own picture yet uses the shared seal icon
            if (!s && id.StartsWith("seal_")) return Icon("seal", locked);
            return s;
        }
    }

    /// <summary>
    /// Copies of a template child made on demand (gourds, talisman slips, bag rows, map boxes).
    /// The template stays hidden; copies past the count in use are hidden, never destroyed.
    /// </summary>
    public class UiPool<T> where T : Component
    {
        readonly T template;
        readonly List<T> items = new();

        public UiPool(T template)
        {
            this.template = template;
            if (template) template.gameObject.SetActive(false);
        }

        public bool Valid => template;
        public T Template => template;

        public T Get(int i)
        {
            if (!template) return null;
            while (items.Count <= i)
            {
                var c = Object.Instantiate(template, template.transform.parent);
                c.name = template.name + " " + items.Count;
                // keep copies next to the template so the drawing order set in the prefab holds
                var prev = items.Count > 0 ? items[items.Count - 1].transform : template.transform;
                c.transform.SetSiblingIndex(prev.GetSiblingIndex() + 1);
                items.Add(c);
            }
            var it = items[i];
            if (!it.gameObject.activeSelf) it.gameObject.SetActive(true);
            return it;
        }

        public void HideFrom(int n)
        {
            for (int i = n; i < items.Count; i++)
                if (items[i] && items[i].gameObject.activeSelf) items[i].gameObject.SetActive(false);
        }
    }
}
