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
    /// screen rather than a page. Opening it turns the game behind to grey ink (the pause menu's
    /// PauseGrey effect) and unfolds the list sheet like a folded Joseon letter, panel by panel.
    /// The current tab's name is written large on a black brush stroke at the top left; the tabs are
    /// ink discs just above the sheet's top edge (the current one red, like a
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
        public float openTime = 0.12f;
        [Tooltip("Seconds the game behind takes to turn to grey ink (the pause menu's PauseGrey effect).")]
        public float greyTime = 0.7f;

        [Header("Header")]
        [Tooltip("The black stroke behind the title; painted in left to right when the bag opens (Filled image).")]
        public Image headerStroke;
        [Tooltip("The title and shrine label; fade in once the stroke is half painted.")]
        public CanvasGroup headerText;
        public float headerTime = 0.2f;
        public TMP_Text title;
        public TMP_Text shrineLabel, souls;
        [Tooltip("HUD groups hidden while the bag is open (the health cluster, the controls legend), shown again when it closes.")]
        public GameObject[] hideWhileOpen = new GameObject[0];

        [Header("Tabs (ink discs)")]
        public Image[] tabDiscs = new Image[4];
        [Tooltip("The tab name written inside each disc.")]
        public TMP_Text[] tabGlyphs = new TMP_Text[4];
        public float centreX = 1330f, tabY = 225f, tabSpacing = 200f;
        public float tabSize = 170f, tabSizeOff = 124f, glyphSize = 44f, glyphSizeOff = 32f;
        public Color discOn = UiUtil.Hex(0x8a1c26), discOff = UiUtil.Hex(0x2b2724);
        public Color glyphOn = UiUtil.Hex(0xfbf6ee), glyphOff = UiUtil.Hex(0x9d9488);
        [Tooltip("Q and E key badges either side of the tabs.")]
        public RectTransform prevKey, nextKey;
        public float hintGap = 60f;
        [Tooltip("When the bag opens the tabs pop in one after another.")]
        public float tabPopDelay = 0.1f, tabPopStep = 0.045f, tabPopTime = 0.18f;

        [Header("Paper sheet (a folded letter that unfolds when the bag opens)")]
        public RectTransform sheet;
        [Tooltip("Sheet width on the map tab (the minimap needs the right side) and on the other tabs.")]
        public float sheetW1 = 960f, sheetW2 = 1440f;
        [Tooltip("Under the paper; as wide as the letter has unfolded so far.")]
        public RectTransform sheetShadow;
        [Tooltip("RectMask2D that uncovers the letter panel by panel. It starts revealPad left of the sheet so the selection stroke can poke out.")]
        public RectTransform reveal;
        [Tooltip("The paper and everything on it, kept at the full sheet size inside the reveal mask.")]
        public RectTransform foldContent;
        [Tooltip("The panels still folded, as one paper panel hinged on its left edge (pivot 0, 0.5) that flips over each fold line.")]
        public RectTransform foldStack;
        public Image foldStackImage;
        [Tooltip("Paper colour of the folded stack seen from the front, and from the back while it is still turning over.")]
        public Color foldFront = UiUtil.Hex(0xebe3d0), foldBack = UiUtil.Hex(0xcfc4ad);
        [Tooltip("Fold lines at the panel boundaries (children of foldContent) and their group.")]
        public RectTransform[] creases = new RectTransform[0];
        public CanvasGroup creaseGroup;
        public int foldPanels = 4;
        [Tooltip("The letter arrives folded to one panel; after foldDelay the stack flips over each fold line in foldStep seconds, foldGap apart.")]
        public float foldDelay = 0.1f, foldStep = 0.11f, foldGap = 0.03f;
        public float revealPad = 220f, revealPadY = 40f;
        [Tooltip("Fold line opacity while unfolding, and the faint marks left once open.")]
        public float creaseOpen = 0.9f, creaseRest = 0.35f;
        [Tooltip("The folded letter drops in from this far above and this many degrees more tilted.")]
        public float sheetDrop = 40f, sheetTilt = 3f;
        [Tooltip("Switching tabs replays the unfold this many times faster, without the drop or the paper sounds.")]
        public float tabFoldSpeed = 1.8f;
        [Tooltip("On a tab switch the new title slides in from this far right, and the chosen disc pops from this scale.")]
        public float titleSlide = 40f, tabPopFrom = 0.78f;

        [Header("Seal tab header (on the sheet)")]
        public GameObject sealHeader;
        public SlotDot slotTemplate;
        public float slotStep = 76f;
        [Tooltip("Extra slots taken by a two-slot seal show its picture this faint.")]
        public float slotExtraAlpha = 0.45f;
        public TMP_Text slotHint;
        [Tooltip("Slot hint x = this + slots * slotStep.")]
        public float slotHintX = 360f;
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
        [Tooltip("One-column tabs other than the map (the offering shop) use the whole sheet width.")]
        public float strokeRightWide = 1330f, tagRightWide = 1230f;

        [Header("Selected item (right side)")]
        public GameObject detail;
        [Tooltip("Fades and slides the right side in once the letter is half open.")]
        public CanvasGroup detailGroup;
        public float detailDelay = 0.26f, detailTime = 0.22f, detailSlide = 80f;
        public TMP_Text descName, descSub, descText;
        public RectTransform bigDisc;
        public Image bigIcon;
        public float popTime = 0.14f, popFrom = 0.9f;
        public Color costColor = UiUtil.Hex(0xffd27a), costShortColor = UiUtil.Hex(0xc07070);
        public Color sealSubColor = UiUtil.Hex(0xc9bca8), sealSubEquipped = UiUtil.Hex(0xff9a9a);

        [Header("Burning picture (fire talisman)")]
        [Tooltip("Material with Game/UIBurn. When the fire talisman is selected its big picture burns away from the bottom and comes back, in a loop.")]
        public Material burnMaterial;
        [Tooltip("Picture that burns: the plain talisman, since the fire talisman's own picture has its flames painted on.")]
        public string burnIcon = "talisman_basic";
        [Tooltip("Seconds of one loop: wait, burn, hold burned, ink the picture back in.")]
        public float burnWait = 0.45f, burnTime = 1.5f, burnHold = 0.35f, burnReturn = 0.4f;

        [Header("Action button (Enter badge and the verb)")]
        public RectTransform actionButton;
        public TMP_Text actionLabel;
        public TMP_Text actionNote;

        [Header("Map tab")]
        public MapTab map;
        public CanvasGroup mapGroup;

        [Header("Key hints along the bottom")]
        public TMP_Text footer;

        UiPool<BagRow> rows;
        UiPool<SlotDot> dots;
        // rows on screen this frame, for the mouse: (column, row, rect)
        readonly List<(int col, int row, RectTransform rt)> shown = new();
        Vector2 slot0, sheet0, detail0, headerText0;
        float sheetRot0;
        string lastTab, lastSel;
        bool wasOpen, actionLive, hidOthers, greyOn;
        float openedAt, selAt, tabAt;
        int foldSnaps;
        Material burnMat;
        float burnAt = -1f;
        bool burnSound;
        static readonly int BurnId = Shader.PropertyToID("_Progress");

        // tab names come from the game text table when they are drawn (not in a static field: Unity forbids loading it that early)
        static string TabName(string tab) => tab switch
        {
            "map" => GameText.Get("bag.tabMap", "지도"),
            "bag" => GameText.Get("bag.tabBag", "행낭"),
            "seal" => GameText.Get("bag.tabSeal", "인장"),
            "shop" => GameText.Get("bag.tabShop", "공양"),
            _ => tab,
        };

        void Awake() => Init();

        void Init()
        {
            if (rows != null) return;
            rows = new UiPool<BagRow>(rowTemplate);
            dots = new UiPool<SlotDot>(slotTemplate);
            if (slotTemplate) slot0 = slotTemplate.Rect.anchoredPosition;
            if (sheet) { sheet0 = sheet.anchoredPosition; sheetRot0 = sheet.localEulerAngles.z; }
            if (detail) detail0 = ((RectTransform)detail.transform).anchoredPosition;
            if (headerText) headerText0 = ((RectTransform)headerText.transform).anchoredPosition;
        }

        static float EaseOut(float t) { t = 1f - t; return 1f - t * t * t; }
        static float BackOut(float t) { const float c = 1.7f; t -= 1f; return 1f + (c + 1f) * t * t * t + c * t * t; }

        public void Hide()
        {
            UiUtil.Show(panel, false);
            wasOpen = false;
            if (hidOthers)
            {
                foreach (var go in hideWhileOpen) UiUtil.Show(go, true);
                hidOthers = false;
            }
            // only undo the grey this screen set, so the pause menu's own grey is left alone
            if (greyOn) { Game.Rendering.PauseGrey.Progress = 0; greyOn = false; }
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
            if (!wasOpen) { openedAt = now; tabAt = now; foldSnaps = 0; }
            float since = now - openedAt;
            b.tab = Mathf.Clamp(b.tab, 0, b.tabs.Count - 1);
            string tab = b.tabs[b.tab];
            // a tab switch replays the unfold (faster) and brings the title and the right side in again
            if (wasOpen && lastTab != null && lastTab != tab) tabAt = now;
            bool switched = tabAt > openedAt;
            float sinceTab = now - tabAt;
            bool isMap = tab == "map", isSeal = tab == "seal", isShop = tab == "shop";
            bool shrine = !string.IsNullOrEmpty(b.shrine);
            int n = b.tabs.Count;

            // open: a quick fade; the game behind turns to grey ink from the edges inward
            if (group) group.alpha = EaseOut(openTime > 0 ? Mathf.Clamp01(since / openTime) : 1f);
            Game.Rendering.PauseGrey.Progress = 1f - Mathf.Pow(1f - Mathf.Clamp01(since / greyTime), 2.2f);
            greyOn = true;
            // header: the black stroke paints in left to right, then the letters appear
            if (headerStroke) headerStroke.fillAmount = EaseOut(Mathf.Clamp01(since / headerTime));
            if (headerText)
            {
                float ha = Mathf.Clamp01((since - headerTime * 0.5f) / (headerTime * 0.6f));
                float hs = switched ? EaseOut(Mathf.Clamp01(sinceTab / 0.16f)) : 1f;
                headerText.alpha = Mathf.Min(ha, hs);
                ((RectTransform)headerText.transform).anchoredPosition = headerText0 + new Vector2(titleSlide * (1f - hs), 0);
            }

            // header and tabs
            UiUtil.Text(title, TabName(tab));
            UiUtil.Show(shrineLabel, shrine);
            UiUtil.Text(shrineLabel, b.shrine == "big" ? GameText.Get("bag.shrineBig", "사당") : GameText.Get("bag.shrineSmall", "작은 사당"));
            UiUtil.Text(souls, $"{UiUtil.Coin} {RunState.Souls}");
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
                float ps = BackOut(Mathf.Clamp01((since - tabPopDelay - i * tabPopStep) / tabPopTime));
                if (on && switched) ps *= Mathf.LerpUnclamped(tabPopFrom, 1f, BackOut(Mathf.Clamp01(sinceTab / tabPopTime)));
                rt.localScale = new Vector3(ps, ps, 1);
                d.color = on ? discOn : discOff;
                var g = i < tabGlyphs.Length ? tabGlyphs[i] : null;
                if (g)
                {
                    g.text = TabName(b.tabs[i]);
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

            // the paper sheet: narrower on the map tab; unfolds like a letter when the bag opens
            if (sheet)
            {
                float sw = isMap ? sheetW1 : sheetW2;
                sheet.sizeDelta = new Vector2(sw, sheet.sizeDelta.y);
                if (switched) Unfold(sinceTab * tabFoldSpeed, sw, sheet.sizeDelta.y, false);
                else Unfold(since, sw, sheet.sizeDelta.y, true);
            }

            // seal slots
            UiUtil.Show(sealHeader, isSeal);
            if (isSeal)
            {
                // each slot shows the seal set in it; a two-slot seal fills its second slot faintly
                int si = 0;
                foreach (var id in RunState.Equipped)
                {
                    var s = Seals.ById(id);
                    if (s == null) continue;
                    var icon = UiUtil.Icon(s.Icon, false);
                    for (int c = 0; c < s.cost && si < RunState.Slots; c++, si++)
                    {
                        var d = dots.Get(si);
                        if (!d) break;
                        d.Rect.anchoredPosition = slot0 + new Vector2(si * slotStep, 0);
                        d.Set(true);
                        if (d.used) { if (icon && d.used.sprite != icon) d.used.sprite = icon; UiUtil.Alpha(d.used, c == 0 ? 1f : slotExtraAlpha); }
                    }
                }
                for (; si < RunState.Slots; si++)
                {
                    var d = dots.Get(si);
                    if (!d) break;
                    d.Rect.anchoredPosition = slot0 + new Vector2(si * slotStep, 0);
                    d.Set(false);
                }
                dots.HideFrom(RunState.Slots);
                if (slotHint)
                {
                    slotHint.text = shrine ? GameText.Get("bag.slotHint", "[확인]로 끼우고 뺍니다") : GameText.Get("bag.onlyShrine", "사당에서만 바꿀 수 있습니다");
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
                    float sr = two ? strokeRight2 : isMap ? strokeRight1 : strokeRightWide;
                    float tr = two ? tagRight2 : isMap ? tagRight1 : tagRightWide;
                    row.Layout(ci == 0 ? strokeLeftFirst : strokeLeft, sr, tr);
                    row.Set(items[ri], ci == b.col && ri == b.row, isSeal ? GameText.Get("bag.equipped", "끼움") : isMap ? GameText.Get("bag.here", "여기") : tab == "bag" ? GameText.Get("bag.specialKey", "[특수부적]") : null);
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

            // the right side (and the minimap) comes in once the letter is half open, and again after a tab switch
            float dk = switched ? EaseOut(Mathf.Clamp01((sinceTab - detailDelay * 0.35f) / detailTime))
                : EaseOut(Mathf.Clamp01((since - detailDelay) / detailTime));
            if (detailGroup) detailGroup.alpha = dk;
            if (detail) ((RectTransform)detail.transform).anchoredPosition = detail0 + new Vector2(detailSlide * (1f - dk), 0);
            if (mapGroup) mapGroup.alpha = dk;

            lastTab = tab;
            wasOpen = true;
        }

        /// <summary>
        /// The letter opening, an accordion fold: the letter arrives folded down to one panel. Each step
        /// the folded stack flips over the next fold line (its back showing until it passes edge-on,
        /// darker the steeper it stands) and lands flat on the next panel with a paper snap, uncovering
        /// the panel it lay on. When the stack is down to the last panel it simply is that panel.
        /// Fold lines show while it opens and stay as faint marks.
        /// </summary>
        void Unfold(float since, float sw, float sh, bool opening)
        {
            int n = Mathf.Max(1, foldPanels);
            float pw = sw / n, per = foldStep + foldGap;
            // which flip is under way (1..n-1), how far it is (0..1), and how many have landed
            int step = 0; float p = 0f;
            for (int k = 1; k < n; k++)
            {
                float pk = (since - foldDelay - (k - 1) * per) / foldStep;
                if (pk <= 0f) break;
                step = k; p = Mathf.Clamp01(pk);
            }
            int landed = p >= 1f ? step : step - 1;
            bool done = step == n - 1 && p >= 1f || n == 1;
            if (opening && landed > foldSnaps) { foldSnaps = landed; Sfx.MenuStroke(landed); }

            // the letter drops in a little tilted and settles before the first flip
            float d = opening ? EaseOut(Mathf.Clamp01(since / Mathf.Max(0.01f, foldDelay + foldStep * 0.5f))) : 1f;
            sheet.anchoredPosition = sheet0 + new Vector2(0, sheetDrop * (1f - d));
            sheet.localRotation = Quaternion.Euler(0, 0, sheetRot0 + sheetTilt * (1f - d));

            // content shows up to the hinge of the current flip; the stack still covers the rest
            float w = done ? sw : step * pw;
            if (reveal)
            {
                reveal.anchoredPosition = new Vector2(-revealPad, revealPadY);
                float rw = w <= 0f ? 0f : revealPad + w + (done ? revealPad : 0f);
                reveal.sizeDelta = new Vector2(rw, sh + revealPadY * 2);
            }
            if (foldContent)
            {
                foldContent.anchoredPosition = new Vector2(revealPad, -revealPadY);
                foldContent.sizeDelta = new Vector2(sw, sh);
            }

            // the folded stack: hinged on its left edge at the current fold line, its x scale going
            // from -1 (lying back over the previous panel) through 0 (edge-on) to 1 (flat on the next)
            float sx = 1f, hinge = 0f;
            if (step > 0) { hinge = step * pw; float e = p * p * (3f - 2f * p); sx = Mathf.Lerp(-1f, 1f, e); }
            if (foldStack)
            {
                UiUtil.Show(foldStack, !done);
                if (!done)
                {
                    foldStack.anchoredPosition = new Vector2(hinge, -sh * 0.5f);
                    foldStack.sizeDelta = new Vector2(pw, sh);
                    foldStack.localScale = new Vector3(Mathf.Abs(sx) < 0.02f ? 0.02f * Mathf.Sign(sx + 1e-4f) : sx, 1f, 1f);
                    if (foldStackImage)
                    {
                        float shade = Mathf.Lerp(0.55f, 1f, Mathf.Abs(sx));
                        var col = (sx < 0f ? foldBack : foldFront) * shade;
                        col.a = 1f;
                        foldStackImage.color = col;
                    }
                }
            }
            // the shadow covers the uncovered panels plus wherever the stack lies
            float reach = done ? sw : Mathf.Max(w, hinge + pw * Mathf.Max(0f, sx), pw);
            if (sheetShadow) sheetShadow.sizeDelta = new Vector2(reach, sh);

            for (int j = 0; j < creases.Length; j++)
            {
                var c = creases[j];
                if (!c) continue;
                bool used = j < n - 1;
                UiUtil.Show(c, used);
                if (used) c.anchoredPosition = new Vector2(pw * (j + 1), c.anchoredPosition.y);
            }
            if (creaseGroup)
            {
                float doneAt = foldDelay + (n - 2) * per + foldStep;
                creaseGroup.alpha = Mathf.Lerp(creaseOpen, creaseRest, Mathf.Clamp01((since - doneAt) / 0.4f));
            }
        }

        void DrawSelected(CampaignDirector ctl, BagItem sel, string tab, bool isMap, bool shrine, float now)
        {
            bool on = sel != null && !isMap;
            UiUtil.Show(detail, on);
            actionLive = false;
            if (!on) { burnAt = -1f; return; }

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
                bool burn = burnMaterial && tab == "bag" && sel.id == "fire" && sel.state != "locked";
                var sp = UiUtil.Icon(burn ? burnIcon : sel.icon, sel.state == "locked");
                if (bigIcon.sprite != sp) bigIcon.sprite = sp;
                if (burn) Burn(now);
                else
                {
                    burnAt = -1f;
                    if (bigIcon.material != bigIcon.defaultMaterial) bigIcon.material = null;
                    UiUtil.Alpha(bigIcon, 1f);
                }
            }

            string sub = null; Color subColor = sealSubColor;
            if (tab == "shop" && sel.cost > 0)
            {
                sub = sel.state == "sold" ? GameText.Get("bag.alreadyOffered", "이미 바쳤습니다") : GameText.Format("bag.price", UiUtil.Coin + " {0}", sel.cost) + (RunState.Souls < sel.cost ? GameText.Get("bag.notEnough", "  (모자람)") : "");
                subColor = sel.state == "locked" ? costShortColor : costColor;
            }
            else if (tab == "seal" && sel.state != "locked")
            {
                sub = sel.tag + (sel.state == "equipped" ? "  ·  " + GameText.Get("bag.equipped", "끼움") : "");
                subColor = sel.state == "equipped" ? sealSubEquipped : sealSubColor;
            }
            else if (tab == "bag" && !string.IsNullOrEmpty(sel.tag)) sub = sel.tag;
            UiUtil.Show(descSub, sub != null);
            if (sub != null && descSub) { descSub.text = sub; descSub.color = subColor; }

            // description: the item's own, else the game text table's desc.<id> row (locked items stay a mystery)
            string desc = !string.IsNullOrEmpty(sel.desc) ? sel.desc : sel.state == "locked" ? GameText.Get("desc.locked", "") : GameText.Get("desc." + sel.id, "");
            UiUtil.Show(descText, !string.IsNullOrEmpty(desc));
            UiUtil.Text(descText, desc);

            // the Enter action as a button, or a note when there is nothing to do
            var (label, note) = Action(ctl, sel, tab, shrine);
            actionLive = label != null;
            UiUtil.Show(actionButton, actionLive);
            if (actionLive && actionLabel) actionLabel.text = label;
            UiUtil.Show(actionNote, note != null);
            if (note != null) UiUtil.Text(actionNote, note);
        }

        /// <summary>The fire talisman's big picture: wait, burn up from the bottom, hold, then ink back in.</summary>
        void Burn(float now)
        {
            if (!burnMat) burnMat = new Material(burnMaterial);
            if (bigIcon.material != burnMat) bigIcon.material = burnMat;
            if (burnAt < 0f) { burnAt = now; burnSound = false; }
            float cycle = burnWait + burnTime + burnHold + burnReturn;
            float t = (now - burnAt) % cycle, progress, alpha = 1f;
            if (t < burnWait) progress = 0f;
            else if ((t -= burnWait) < burnTime)
            {
                float k = t / burnTime;
                progress = k * k * (3f - 2f * k);
            }
            else if ((t -= burnTime) < burnHold) progress = 1f;
            else { progress = 0f; alpha = Mathf.Clamp01((t - burnHold) / burnReturn); }
            // the crackle once, when the first burn after choosing it starts
            if (!burnSound && now - burnAt >= burnWait) { burnSound = true; Sfx.Burn(); }
            burnMat.SetFloat(BurnId, progress);
            UiUtil.Alpha(bigIcon, alpha);
        }

        static (string label, string note) Action(CampaignDirector ctl, BagItem sel, string tab, bool shrine)
        {
            bool locked = sel.state == "locked";
            if (tab == "seal")
            {
                if (locked) return (null, GameText.Get("bag.notYet", "아직 얻지 못했습니다"));
                if (!shrine) return (null, GameText.Get("bag.onlyShrine", "사당에서만 바꿀 수 있습니다"));
                if (sel.state == "equipped") return (GameText.Get("bag.unequip", "빼기"), null);
                var s = Seals.ById(sel.id);
                if (s != null && ctl.SlotUse() + s.cost > RunState.Slots) return (GameText.Get("bag.equip", "끼우기"), GameText.Get("bag.noSlots", "칸이 모자랍니다"));
                return (GameText.Get("bag.equip", "끼우기"), null);
            }
            if (tab == "shop")
            {
                if (sel.state == "sold") return (null, null);
                return (GameText.Get("bag.offer", "바치기"), null);
            }
            if (tab == "bag" && (sel.id == "fire" || sel.id == "bind" || sel.id == "wind"))
            {
                if (locked) return (null, GameText.Get("bag.notYet", "아직 얻지 못했습니다"));
                if (sel.state == "equipped") return (null, GameText.Get("bag.specialSet", "[특수부적]로 던지는 부적입니다"));
                return (GameText.Get("bag.setSpecial", "[특수부적]에 걸기"), null);
            }
            return (null, null);
        }
    }
}
