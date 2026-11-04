using System.Collections.Generic;
using Ofuda.Core;
using Ofuda.Stages;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ofuda.UI
{
    /// <summary>
    /// 행낭 (inventory) and shrine menu (prototype bag.ts), Hollow Knight's layout: tabs on top,
    /// lists on the left, the selected name on the right; the map tab shows the minimap instead.
    /// State and actions live in <c>CampaignDirector</c> (Bag, BagColumns, BagAct, SlotUse);
    /// this view only shows them and turns keys into those calls. Layout is QHD (2x the
    /// prototype's 1280x720) inside a centred 2560x1440 content rect.
    /// </summary>
    public class BagScreen : MonoBehaviour
    {
        public GameObject panel;

        [Header("Tabs")]
        [Tooltip("One text per tab slot (up to 4). Positioned around the centre by code.")]
        public TMP_Text[] tabs = new TMP_Text[4];
        public float centreX = 1280f, tabSpacing = 300f;
        public float tabY = 104f, tabYOff = 116f, tabSize = 60f, tabSizeOff = 42f;
        public Color tabColor = Color.white, tabColorOff = UiUtil.Hex(0x9d9488);
        public TMP_Text prevHint, nextHint;
        public float hintGap = 100f;
        public TMP_Text shrineLabel, souls;

        [Header("Seal tab header")]
        public GameObject sealHeader;
        public SlotDot slotTemplate;
        public float slotStep = 52f;
        public TMP_Text slotHint;
        [Tooltip("Slot hint x = this + slots * slotStep.")]
        public float slotHintX = 400f;
        public Color slotHintOn = UiUtil.Hex(0xc9bca8), slotHintOff = UiUtil.Hex(0x9d9488);

        [Header("Shop tab header")]
        public GameObject shopHeader;

        [Header("Columns")]
        public TMP_Text[] columnTitles = new TMP_Text[2];
        public BagRow rowTemplate;
        public float colX = 180f, colW = 660f, rowTop = 340f, rowTopSeal = 392f, rowH = 100f;

        [Header("Selected item")]
        public TMP_Text descName, descSub;
        public Vector2 descPos = new(1600, 320), descPosMap = new(900, 1096);
        public float descNameSize = 60f, descNameSizeMap = 44f;
        public float descGap = 100f, descGapMap = 68f;
        public Color costColor = UiUtil.Hex(0xffd27a), costShortColor = UiUtil.Hex(0xc07070);
        public Color sealSubColor = UiUtil.Hex(0xc9bca8), sealSubEquipped = UiUtil.Hex(0xff9a9a);

        [Header("Map tab")]
        public MapTab map;

        [Header("Footer")]
        public TMP_Text footer;

        UiPool<BagRow> rows;
        UiPool<SlotDot> dots;
        Vector2 slot0;
        string lastTab;
        bool wasOpen;

        static readonly Dictionary<string, string> TabName = new() { { "map", "지도" }, { "bag", "행낭" }, { "seal", "인장" }, { "shop", "공양" } };

        void Awake() => Init();

        void Init()
        {
            if (rows != null) return;
            rows = new UiPool<BagRow>(rowTemplate);
            dots = new UiPool<SlotDot>(slotTemplate);
            if (slotTemplate) slot0 = slotTemplate.Rect.anchoredPosition;
        }

        public void Hide()
        {
            UiUtil.Show(panel, false);
            wasOpen = false;
        }

        // ------------------------------------------------------------ keys
        /// <summary>Keys while the bag is open (prototype BagUI.key). Tab/Esc closing is handled by the HUD.</summary>
        public void HandleInput(CampaignDirector ctl)
        {
            var b = ctl.Bag;
            if (b == null || b.tabs == null || b.tabs.Count == 0) return;
            float now = GameClock.Now;
            int n = b.tabs.Count;
            var cols = ctl.BagColumns(b.tabs[b.tab]);
            if (cols == null || cols.Count == 0) return;
            b.col = Mathf.Clamp(b.col, 0, cols.Count - 1);
            void ClampRow() => b.row = Mathf.Max(0, Mathf.Min(cols[b.col].items.Count - 1, b.row));

            if (GameInput.Take(Act.PrevTab, now) || GameInput.DebugKeyDown(Key.PageUp)) { b.tab = (b.tab + n - 1) % n; b.col = 0; b.row = 0; Sfx.Ui(); }
            else if (GameInput.Take(Act.NextTab, now) || GameInput.DebugKeyDown(Key.PageDown)) { b.tab = (b.tab + 1) % n; b.col = 0; b.row = 0; Sfx.Ui(); }
            else if (GameInput.Take(Act.Up, now)) { b.row--; ClampRow(); Sfx.Ui(); }
            else if (GameInput.Take(Act.Down, now)) { b.row++; ClampRow(); Sfx.Ui(); }
            else if (GameInput.Take(Act.Left, now)) { b.col = Mathf.Max(0, b.col - 1); ClampRow(); Sfx.Ui(); }
            else if (GameInput.Take(Act.Right, now)) { b.col = Mathf.Min(cols.Count - 1, b.col + 1); ClampRow(); Sfx.Ui(); }
            else if (GameInput.Take(Act.Confirm, now) || GameInput.DebugKeyDown(Key.Space))
            {
                var items = cols[b.col].items;
                if (b.row >= 0 && b.row < items.Count) ctl.BagAct(items[b.row]);
            }
            else if (GameInput.DebugKeyDown(Key.Backspace))
            {
                ctl.CloseBag();
                GameInput.ClearPresses();
                StageFlow.QuitToTitle();
            }
        }

        // ------------------------------------------------------------ drawing
        public void Tick(CampaignDirector ctl)
        {
            Init();
            var b = ctl.Bag;
            if (b == null || b.tabs == null || b.tabs.Count == 0) { Hide(); return; }
            UiUtil.Show(panel, true);
            b.tab = Mathf.Clamp(b.tab, 0, b.tabs.Count - 1);
            string tab = b.tabs[b.tab];
            bool isMap = tab == "map", isSeal = tab == "seal", isShop = tab == "shop";
            int n = b.tabs.Count;

            // tabs and their hints
            for (int i = 0; i < tabs.Length; i++)
            {
                var t = tabs[i];
                if (!t) continue;
                bool used = i < n;
                UiUtil.Show(t, used);
                if (!used) continue;
                bool on = i == b.tab;
                t.text = TabName.TryGetValue(b.tabs[i], out var nm) ? nm : b.tabs[i];
                t.fontSize = on ? tabSize : tabSizeOff;
                t.color = on ? tabColor : tabColorOff;
                t.rectTransform.anchoredPosition = new Vector2(centreX + (i - (n - 1) / 2f) * tabSpacing, -(on ? tabY : tabYOff));
            }
            if (prevHint) prevHint.rectTransform.anchoredPosition = new Vector2(centreX - n / 2f * tabSpacing - hintGap, prevHint.rectTransform.anchoredPosition.y);
            if (nextHint) nextHint.rectTransform.anchoredPosition = new Vector2(centreX + n / 2f * tabSpacing + hintGap, nextHint.rectTransform.anchoredPosition.y);
            UiUtil.Show(shrineLabel, !string.IsNullOrEmpty(b.shrine));
            UiUtil.Text(shrineLabel, b.shrine == "big" ? "사당" : "작은 사당");
            UiUtil.Text(souls, $"魂 {RunState.Souls}");

            var cols = ctl.BagColumns(tab) ?? new List<BagColumn>();
            BagItem sel = null;
            if (cols.Count > 0)
            {
                b.col = Mathf.Clamp(b.col, 0, cols.Count - 1);
                var its = cols[b.col].items;
                b.row = Mathf.Min(b.row, its.Count - 1);
                if (b.row >= 0 && b.row < its.Count) sel = its[b.row];
            }

            // seal slots
            UiUtil.Show(sealHeader, isSeal);
            if (isSeal)
            {
                int usedSlots = ctl.SlotUse();
                for (int i = 0; i < RunState.Slots; i++)
                {
                    var d = dots.Get(i);
                    if (!d) break;
                    d.Rect.anchoredPosition = slot0 + new Vector2(i * slotStep, 0);
                    d.Set(i < usedSlots);
                }
                dots.HideFrom(RunState.Slots);
                if (slotHint)
                {
                    bool shrine = !string.IsNullOrEmpty(b.shrine);
                    slotHint.text = shrine ? "Enter로 끼우고 뺍니다" : "사당에서만 바꿀 수 있습니다";
                    slotHint.color = shrine ? slotHintOn : slotHintOff;
                    var p = slotHint.rectTransform.anchoredPosition;
                    slotHint.rectTransform.anchoredPosition = new Vector2(slotHintX + RunState.Slots * slotStep, p.y);
                }
            }
            UiUtil.Show(shopHeader, isShop);

            // columns of rows
            int k = 0;
            float y0 = isSeal ? rowTopSeal : rowTop;
            for (int ci = 0; ci < columnTitles.Length; ci++)
            {
                var ct = columnTitles[ci];
                if (!ct) continue;
                string title = ci < cols.Count ? cols[ci].title : null;
                UiUtil.Show(ct, !string.IsNullOrEmpty(title));
                ct.text = title ?? "";
                ct.rectTransform.anchoredPosition = new Vector2(colX + ci * colW, ct.rectTransform.anchoredPosition.y);
            }
            for (int ci = 0; ci < cols.Count; ci++)
            {
                var items = cols[ci].items;
                for (int ri = 0; ri < items.Count; ri++)
                {
                    var row = rows.Get(k++);
                    if (!row) break;
                    row.Rect.anchoredPosition = new Vector2(colX + ci * colW, -(y0 + ri * rowH));
                    row.Set(items[ri], ci == b.col && ri == b.row);
                }
            }
            rows.HideFrom(k);

            // map panel
            if (map)
            {
                UiUtil.Show(map, isMap);
                if (isMap)
                {
                    if (!wasOpen || lastTab != tab) map.Build(ctl.Map);
                    map.Tick();
                }
            }

            // selected item name and cost / slot line
            DrawSelected(sel, tab, isMap);

            // footer
            if (footer)
            {
                string act = isSeal ? (!string.IsNullOrEmpty(b.shrine) ? "Enter 끼우기/빼기" : "") : isShop ? "Enter 바치기" : tab == "bag" ? "Enter 특수 부적 고르기" : "";
                var parts = new List<string> { "방향키 고르기" };
                if (act.Length > 0) parts.Add(act);
                parts.Add("Q E 탭"); parts.Add("Tab/Esc 닫기"); parts.Add("Backspace 타이틀로");
                footer.text = string.Join("   ·   ", parts);
            }

            lastTab = tab;
            wasOpen = true;
        }

        void DrawSelected(BagItem sel, string tab, bool isMap)
        {
            UiUtil.Show(descName, sel != null);
            if (sel == null) { UiUtil.Show(descSub, false); return; }
            var pos = isMap ? descPosMap : descPos;
            if (descName)
            {
                descName.text = sel.name == "?" ? "???" : sel.name;
                descName.fontSize = isMap ? descNameSizeMap : descNameSize;
                descName.rectTransform.anchoredPosition = new Vector2(pos.x, -pos.y);
            }
            float yy = pos.y + (isMap ? descGapMap : descGap);
            string sub = null; Color subColor = sealSubColor;
            if (tab == "shop" && sel.cost > 0)
            {
                sub = sel.state == "sold" ? "이미 바쳤습니다" : $"魂 {sel.cost}" + (RunState.Souls < sel.cost ? "  (모자람)" : "");
                subColor = sel.state == "locked" ? costShortColor : costColor;
            }
            else if (tab == "seal" && sel.state != "locked")
            {
                sub = $"{sel.tag}{(sel.state == "equipped" ? "  ·  끼움" : "")}";
                subColor = sel.state == "equipped" ? sealSubEquipped : sealSubColor;
            }
            UiUtil.Show(descSub, sub != null);
            if (sub != null && descSub)
            {
                descSub.text = sub;
                descSub.color = subColor;
                descSub.rectTransform.anchoredPosition = new Vector2(pos.x, -yy);
            }
        }
    }
}
