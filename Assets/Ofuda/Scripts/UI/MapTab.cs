using Ofuda.Core;
using Ofuda.Stages;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Ofuda.UI
{
    /// <summary>
    /// The map tab's minimap (prototype bag.ts drawMap): the current level scaled into the panel
    /// as Images built from <c>CampaignDirector.Map</c>. Solid ground, platforms (thin lines),
    /// switch blocks (the gate in red), secret covers not found yet (drawn solid so hidden rooms
    /// stay hidden), checkpoints (lit once reached), the big shrine, the oath duel ring while it
    /// is not won, the exit marker and the blinking player dot. Every mark is a copy of a
    /// template Image in the prefab, so its sprite and colour can be restyled there.
    /// </summary>
    public class MapTab : MonoBehaviour
    {
        [Tooltip("Panel the level is fitted into (pivot top-left). Its background Image is the panel colour.")]
        public RectTransform area;
        [Tooltip("Margin inside the panel (UI px each side).")]
        public float pad = 20f;

        [Header("Templates (hidden, copied per mark)")]
        public Image boxTemplate;
        public Image dotTemplate;
        public Image ringTemplate;
        public Image exitMarker;
        public Image playerDot;
        public TMP_Text legend;

        [Header("Sizes (UI px)")]
        public float platThickness = 8f, minBox = 2f, checkSize = 20f, shrineSize = 24f, ringSize = 24f, playerSize = 24f;
        [Tooltip("Marks sit this far above the feet (units): prototype 20 px for shrines, 50 px for the player.")]
        public float markLift = 0.2f, playerLift = 0.5f;

        [Header("Colours")]
        public Color levelBack = UiUtil.Hex(0x2a2620);
        public Color solid = UiUtil.Hex(0xb9ad98);
        public Color plat = UiUtil.Hex(0xe9dfcf);
        public Color block = UiUtil.Hex(0x8f8470);
        public Color gate = UiUtil.Hex(0xd8233a);
        public Color cover = UiUtil.Hex(0xb9ad98);
        public Color checkOn = UiUtil.Hex(0xffd27a), checkOff = UiUtil.Hex(0x6f675d);
        public Color shrine = UiUtil.Hex(0xffd27a);
        public Color oath = UiUtil.Hex(0xd8233a);
        public Color player = Color.white;

        UiPool<Image> boxes, dots, rings;
        int nb, nd, nr;
        Box level;
        float s, ox, oy;
        bool built;

        void Awake() => Init();

        void Init()
        {
            if (boxes != null) return;
            boxes = new UiPool<Image>(boxTemplate);
            dots = new UiPool<Image>(dotTemplate);
            rings = new UiPool<Image>(ringTemplate);
        }

        /// <summary>Lay out every mark from the map data. Called when the map tab opens.</summary>
        public void Build(MapData m)
        {
            Init();
            nb = nd = nr = 0;
            built = m != null && area;
            if (!built) { Finish(); return; }

            level = m.level;
            var size = area.rect.size;
            float lw = Mathf.Max(0.01f, level.Width), lh = Mathf.Max(0.01f, level.Height);
            s = Mathf.Min((size.x - pad * 2) / lw, (size.y - pad * 2) / lh);
            ox = (size.x - lw * s) / 2; oy = (size.y - lh * s) / 2;

            AddBox(level, levelBack);
            if (m.solids != null) foreach (var b in m.solids) AddBox(b, solid);
            if (m.plats != null) foreach (var b in m.plats) AddLine(b, plat);
            if (m.blocks != null)
                foreach (var b in m.blocks)
                {
                    if (!b.on) continue;
                    var c = b.gate ? gate : block;
                    if (b.oneWay) AddLine(b.box, c); else AddBox(b.box, c);
                }
            if (m.covers != null) foreach (var b in m.covers) AddBox(b, cover);
            if (m.checks != null)
                foreach (var c in m.checks) AddDot(c.pos + Vector2.up * markLift, checkSize, c.reached ? checkOn : checkOff);
            if (m.shrine.HasValue) AddDot(m.shrine.Value + Vector2.up * markLift, shrineSize, shrine);
            if (m.oath.HasValue)
            {
                var r = rings.Get(nr++);
                if (r) Place(r, m.oath.Value + Vector2.up * markLift, ringSize, oath);
            }
            bool exit = m.exitX.HasValue && m.exitX.Value < level.xMax;
            UiUtil.Show(exitMarker, exit);
            if (exit && exitMarker) exitMarker.rectTransform.anchoredPosition = UiPos(new Vector2(m.exitX.Value, level.Center.y));
            Finish();
        }

        void Finish()
        {
            boxes.HideFrom(nb); dots.HideFrom(nd); rings.HideFrom(nr);
            if (!built) { UiUtil.Show(exitMarker, false); UiUtil.Show(playerDot, false); }
        }

        /// <summary>Move and blink the player dot (every frame while the tab is open).</summary>
        public void Tick()
        {
            var p = World.Player;
            bool on = built && p;
            UiUtil.Show(playerDot, on);
            if (!on || !playerDot) return;
            playerDot.rectTransform.anchoredPosition = UiPos(p.Feet + Vector2.up * playerLift);
            playerDot.rectTransform.sizeDelta = new Vector2(playerSize, playerSize);
            UiUtil.Tint(playerDot, player, 0.6f + Mathf.Sin(GameClock.Real * 6) * 0.4f);
        }

        // world point -> panel position (pivot top-left, y down as negative)
        Vector2 UiPos(Vector2 w) => new(ox + (w.x - level.xMin) * s, -(oy + (level.yMax - w.y) * s));

        void AddBox(Box b, Color c)
        {
            var img = boxes.Get(nb++);
            if (!img) return;
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = UiPos(new Vector2(b.xMin, b.yMax));
            rt.sizeDelta = new Vector2(Mathf.Max(minBox, b.Width * s), Mathf.Max(minBox, b.Height * s));
            img.color = c;
        }

        // one-way platforms: their top edge as a fixed-thickness line
        void AddLine(Box b, Color c)
        {
            var img = boxes.Get(nb++);
            if (!img) return;
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = UiPos(new Vector2(b.xMin, b.yMax));
            rt.sizeDelta = new Vector2(Mathf.Max(minBox, b.Width * s), platThickness);
            img.color = c;
        }

        void AddDot(Vector2 w, float size, Color c)
        {
            var img = dots.Get(nd++);
            if (img) Place(img, w, size, c);
        }

        void Place(Image img, Vector2 w, float size, Color c)
        {
            var rt = img.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = UiPos(w);
            rt.sizeDelta = new Vector2(size, size);
            img.color = c;
        }
    }
}
