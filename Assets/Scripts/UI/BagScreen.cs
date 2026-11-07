using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Stages;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// 행낭 (inventory) and shrine menu in the ink style of the pause menu, laid out like a game
    /// screen rather than a page: the game shows dimly through, ink-wash mountains along the bottom.
    /// The current tab's name is written large on a black brush stroke at the top left, overlapping
    /// the sheet; the tabs are ink discs hanging on the sheet's top edge (the current one red, like a
    /// seal stamp) between Q and E key badges. The lists sit on a tilted sheet of hanji, the selected
    /// row marked by a blood-red brush stroke. On the right, over a faint red sun: the name on a black
    /// brush stroke that runs off the screen edge, the icon on a hanji disc inside a brush circle,
    /// the cost or slot line, an optional description and the Enter action as an ink button. The map tab shows the stage list on the sheet and the minimap on the right instead.
    /// State and actions live in <c>CampaignDirector</c> (Bag, BagColumns, BagAct, SlotUse);
    /// this view only shows them and turns keys and the mouse into those calls. Layout is QHD
    /// inside a centred 2560x1440 content rect.
    /// </summary>
    public class BagScreen : MonoBehaviour
    {
        public GameObject panel;
        [Tooltip("Fades the whole screen in when the bag opens.")]
        public CanvasGroup group;
        public float openTime = 0.18f;

        [Header("Header")]
        public TMP_Text title;
        public TMP_Text shrineLabel, souls;
        [Tooltip("HUD groups hidden while the bag is open (the health cluster, the controls legend), shown again when it closes.")]
        public GameObject[] hideWhileOpen = new GameObject[0];

        [Header("Tabs (ink discs)")]
        public Image[] tabDiscs = new Image[4];
        [Tooltip("The tab name written inside each disc.")]
        public TMP_Text[] tabGlyphs = new TMP_Text[4];
        public float centreX = 1220f, tabY = 290f, tabSpacing = 200f;
        public float tabSize = 170f, tabSizeOff = 124f, glyphSize = 44f, glyphSizeOff = 32f;
        public Color discOn = UiUtil.Hex(0x8a1c26), discOff = UiUtil.Hex(0x2b2724);
        public Color glyphOn = UiUtil.Hex(0xfbf6ee), glyphOff = UiUtil.Hex(0x9d9488);
        [Tooltip("Q and E key badges either side of the tabs.")]
        public RectTransform prevKey, nextKey;
        public float hintGap = 60f;

        [Header("Paper sheet")]
        public RectTransform sheet;
        [Tooltip("Sheet width for one list column and for two.")]
        public float sheetW1 = 960f, sheetW2 = 1440f;
        [Tooltip("The sheet slides in from this far left when the bag opens.")]
        public float sheetSlide = 70f;

        [Header("Seal tab header (on the sheet)")]
        public GameObject sealHeader;
        public SlotDot slotTemplate;
        public float slotStep = 60f;
        public TMP_Text slotHint;
        [Tooltip("Slot hint x = this + slots * slotStep.")]
        public float slotHintX = 330f;
        public Color slotHintOn = UiUtil.Hex(0x5a4e44), slotHintOff = UiUtil.Hex(0x9d9488);

        [Header("Shop tab header (on the sheet)")]
        public GameObject shopHeader;

        [Header("Columns (on the sheet)")]
        public TMP_Text[] columnTitles = new TMP_Text[2];
        public BagRow rowTemplate;
        public float colX = 110f, colW = 680f, rowTop = 196f, rowH = 118f;
        [Tooltip("Selection stroke, in row coordinates: the first column's starts further left so it pokes out past the paper.")]
        public float strokeLeftFirst = -150f, strokeLeft = -40f;
        [Tooltip("Where the stroke ends and where the tag's right edge sits, for two-column tabs and for one-column tabs.")]
        public float strokeRight2 = 660f, tagRight2 = 540f, strokeRight1 = 880f, tagRight1 = 760f;

        [Header("Selected item (right side)")]
        public GameObject detail;
        public TMP_Text descName, descSub, descText;
        public RectTransform bigDisc;
        public Image bigIcon;
        public float popTime = 0.14f, popFrom = 0.9f;
        public Color costColor = UiUtil.Hex(0xffd27a), costShortColor = UiUtil.Hex(0xc07070);
        public Color sealSubColor = UiUtil.Hex(0xc9bca8), sealSubEquipped = UiUtil.Hex(0xff9a9a);

        [Header("Action button (Enter badge and the verb)")]
        public RectTransform actionButton;
        public TMP_Text actionLabel;
        public TMP_Text actionNote;

        [Header("Map tab")]
        public MapTab map;

        [Header("Key hints along the bottom")]
        public TMP_Text footer;

        UiPool<BagRow> rows;
        UiPool<SlotDot> dots;
        // rows on screen this frame, for the mouse: (column, row, rect)
        readonly List<(int col, int row, RectTransform rt)> shown = new();
        Vector2 slot0, sheet0;
        string lastTab, lastSel;
        bool wasOpen, actionLive, hidOthers;
        float openedAt, selAt;

        static readonly Dictionary<string, string> TabName = new() { { "map", "지도" }, { "bag", "행낭" }, { "seal", "인장" }, { "shop", "공양" } };

        void Awake() => Init();

        void Init()
        {
            if (rows != null) return;
            rows = new UiPool<BagRow>(rowTemplate);
            dots = new UiPool<SlotDot>(slotTemplate);
            if (slotTemplate) slot0 = slotTemplate.Rect.anchoredPosition;
            if (sheet) sheet0 = sheet.anchoredPosition;
        }

        public void Hide()
        {
            UiUtil.Show(panel, false);
            wasOpen = false;
            if (hidOthers)
            {
                foreach (var go in hideWhileOpen) UiUtil.Show(go, true);
                hidOthers = false;
            }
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

            // mouse: click a tab disc to switch; hover a row to select it, click it or the action button to use it
            if (UiPointer.Clicked)
            {
                int ti = TabUnderMouse(n);
                if (ti >= 0 && ti != b.tab) { b.tab = ti; b.col = 0; b.row = 0; Sfx.Ui(); return; }
                if (actionLive && UiPointer.Over(actionButton))
                {
                    var its = cols[b.col].items;
                    if (b.row >= 0 && b.row < its.Count) ctl.BagAct(its[b.row]);
                    return;
                }
            }
            foreach (var (hc, hr, hrt) in shown)
            {
                if (!UiPointer.Over(hrt)) continue;
                if ((UiPointer.Moved || UiPointer.Clicked) && (hc != b.col || hr != b.row)) { b.col = hc; b.row = hr; Sfx.Ui(); }
                if (UiPointer.Clicked && hc < cols.Count && hr < cols[hc].items.Count) { ctl.BagAct(cols[hc].items[hr]); return; }
                break;
            }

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

        /// <summary>Tab slot whose disc is under the mouse, or -1.</summary>
        int TabUnderMouse(int n)
        {
            for (int i = 0; i < n && i < tabDiscs.Length; i++)
                if (tabDiscs[i] && UiPointer.Over(tabDiscs[i].rectTransform)) return i;
            return -1;
        }

        // ------------------------------------------------------------ drawing
        public void Tick(CampaignDirector ctl)
        {
            Init();
            var b = ctl.Bag;
            if (b == null || b.tabs == null || b.tabs.Count == 0) { Hide(); return; }
            UiUtil.Show(panel, true);
            if (!hidOthers)
            {
                foreach (var go in hideWhileOpen) UiUtil.Show(go, false);
                hidOthers = true;
            }
            float now = Time.unscaledTime;
            if (!wasOpen) openedAt = now;
            b.tab = Mathf.Clamp(b.tab, 0, b.tabs.Count - 1);
            string tab = b.tabs[b.tab];
            bool isMap = tab == "map", isSeal = tab == "seal", isShop = tab == "shop";
            bool shrine = !string.IsNullOrEmpty(b.shrine);
            int n = b.tabs.Count;

            // open: fade in, the sheet slides in from the left
            float o = openTime > 0 ? Mathf.Clamp01((now - openedAt) / openTime) : 1f;
            float oe = 1f - (1f - o) * (1f - o);
            if (group) group.alpha = oe;

            // header and tabs
            UiUtil.Text(title, TabName.TryGetValue(tab, out var tn) ? tn : tab);
            UiUtil.Show(shrineLabel, shrine);
            UiUtil.Text(shrineLabel, b.shrine == "big" ? "사당" : "작은 사당");
            UiUtil.Text(souls, $"魂 {RunState.Souls}");
            for (int i = 0; i < tabDiscs.Length; i++)
            {
                var d = tabDiscs[i];
                if (!d) continue;
                bool used = i < n;
                UiUtil.Show(d, used);
                if (!used) continue;
                bool on = i == b.tab;
                float x = centreX + (i - (n - 1) / 2f) * tabSpacing;
                var rt = d.rectTransform;
                rt.anchoredPosition = new Vector2(x, -tabY);
                float sz = on ? tabSize : tabSizeOff;
                rt.sizeDelta = new Vector2(sz, sz);
                d.color = on ? discOn : discOff;
                var g = i < tabGlyphs.Length ? tabGlyphs[i] : null;
                if (g)
                {
                    g.text = TabName.TryGetValue(b.tabs[i], out var gl) ? gl : b.tabs[i];
                    g.fontSize = on ? glyphSize : glyphSizeOff;
                    g.color = on ? glyphOn : glyphOff;
                }
            }
            float edge = (n - 1) / 2f * tabSpacing + tabSize / 2 + hintGap;
            if (prevKey) prevKey.anchoredPosition = new Vector2(centreX - edge, -tabY);
            if (nextKey) nextKey.anchoredPosition = new Vector2(centreX + edge, -tabY);

            var cols = ctl.BagColumns(tab) ?? new List<BagColumn>();
            BagItem sel = null;
            if (cols.Count > 0)
            {
                b.col = Mathf.Clamp(b.col, 0, cols.Count - 1);
                var its = cols[b.col].items;
                b.row = Mathf.Min(b.row, its.Count - 1);
                if (b.row >= 0 && b.row < its.Count) sel = its[b.row];
            }

            // the paper sheet: one or two columns wide
            if (sheet)
            {
                sheet.sizeDelta = new Vector2(cols.Count >= 2 ? sheetW2 : sheetW1, sheet.sizeDelta.y);
                sheet.anchoredPosition = sheet0 + new Vector2(-sheetSlide * (1f - oe), 0);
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
                    slotHint.text = shrine ? "Enter로 끼우고 뺍니다" : "사당에서만 바꿀 수 있습니다";
                    slotHint.color = shrine ? slotHintOn : slotHintOff;
                    var p = slotHint.rectTransform.anchoredPosition;
                    slotHint.rectTransform.anchoredPosition = new Vector2(slotHintX + RunState.Slots * slotStep, p.y);
                }
            }
            UiUtil.Show(shopHeader, isShop);

            // columns of rows
            int k = 0;
            shown.Clear();
            for (int ci = 0; ci < columnTitles.Length; ci++)
            {
                var ct = columnTitles[ci];
                if (!ct) continue;
                string ttl = ci < cols.Count ? cols[ci].title : null;
                UiUtil.Show(ct, !string.IsNullOrEmpty(ttl));
                ct.text = ttl ?? "";
                ct.rectTransform.anchoredPosition = new Vector2(colX + ci * colW, ct.rectTransform.anchoredPosition.y);
            }
            for (int ci = 0; ci < cols.Count; ci++)
            {
                var items = cols[ci].items;
                for (int ri = 0; ri < items.Count; ri++)
                {
                    var row = rows.Get(k++);
                    if (!row) break;
                    row.Rect.anchoredPosition = new Vector2(colX + ci * colW, -(rowTop + ri * rowH));
                    bool two = cols.Count >= 2;
                    row.Layout(ci == 0 ? strokeLeftFirst : strokeLeft, two ? strokeRight2 : strokeRight1, two ? tagRight2 : tagRight1);
                    row.Set(items[ri], ci == b.col && ri == b.row);
                    shown.Add((ci, ri, row.Rect));
                }
            }
            rows.HideFrom(k);

            // map panel replaces the right side on the map tab
            if (map)
            {
                UiUtil.Show(map, isMap);
                if (isMap)
                {
                    if (!wasOpen || lastTab != tab) map.Build(ctl.Map);
                    map.Tick();
                }
            }

            string selKey = sel == null ? null : $"{tab}/{b.col}/{b.row}";
            if (selKey != lastSel) selAt = now;
            lastSel = selKey;
            DrawSelected(ctl, sel, tab, isMap, shrine, now);

            lastTab = tab;
            wasOpen = true;
        }

        void DrawSelected(CampaignDirector ctl, BagItem sel, string tab, bool isMap, bool shrine, float now)
        {
            bool on = sel != null && !isMap;
            UiUtil.Show(detail, on);
            actionLive = false;
            if (!on) return;

            if (descName) descName.text = sel.name == "?" ? "???" : sel.name;

            // the big disc pops a little when the selection changes
            if (bigDisc)
            {
                float t = popTime > 0 ? Mathf.Clamp01((now - selAt) / popTime) : 1f;
                float s = Mathf.Lerp(popFrom, 1f, 1f - (1f - t) * (1f - t));
                bigDisc.localScale = new Vector3(s, s, 1);
            }
            if (bigIcon)
            {
                var sp = UiUtil.Icon(sel.icon, sel.state == "locked");
                if (bigIcon.sprite != sp) bigIcon.sprite = sp;
            }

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
            else if (tab == "bag" && !string.IsNullOrEmpty(sel.tag)) sub = sel.tag;
            UiUtil.Show(descSub, sub != null);
            if (sub != null && descSub) { descSub.text = sub; descSub.color = subColor; }

            UiUtil.Show(descText, !string.IsNullOrEmpty(sel.desc));
            UiUtil.Text(descText, sel.desc);

            // the Enter action as a button, or a note when there is nothing to do
            var (label, note) = Action(ctl, sel, tab, shrine);
            actionLive = label != null;
            UiUtil.Show(actionButton, actionLive);
            if (actionLive && actionLabel) actionLabel.text = label;
            UiUtil.Show(actionNote, note != null);
            if (note != null) UiUtil.Text(actionNote, note);
        }

        static (string label, string note) Action(CampaignDirector ctl, BagItem sel, string tab, bool shrine)
        {
            bool locked = sel.state == "locked";
            if (tab == "seal")
            {
                if (locked) return (null, "아직 얻지 못했습니다");
                if (!shrine) return (null, "사당에서만 바꿀 수 있습니다");
                if (sel.state == "equipped") return ("빼기", null);
                var s = Seals.ById(sel.id);
                if (s != null && ctl.SlotUse() + s.cost > RunState.Slots) return ("끼우기", "칸이 모자랍니다");
                return ("끼우기", null);
            }
            if (tab == "shop")
            {
                if (sel.state == "sold") return (null, null);
                return ("바치기", null);
            }
            if (tab == "bag" && (sel.id == "fire" || sel.id == "bind" || sel.id == "wind"))
            {
                if (locked) return (null, "아직 얻지 못했습니다");
                if (sel.state == "equipped") return (null, "O로 던지는 부적입니다");
                return ("O에 걸기", null);
            }
            return (null, null);
        }
    }
}
