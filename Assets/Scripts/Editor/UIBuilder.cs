#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Core;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// Builds the uGUI side of the port (Tools/Game/Build UI Prefabs):
    /// - Assets/Prefabs/HUD.prefab: one overlay Canvas (2560x1440 reference, match height)
    ///   with the HUD cluster, legend, vignette, boss bar, bag, result and
    ///   ending screens, wired to <see cref="Hud"/>.
    /// - Assets/Scenes/Title.unity: the title menu over the drifting background layers.
    /// Layout is the prototype's 1280x720 layout times 2. Every picture is an Image whose sprite
    /// comes from IconSet (Tools/Game/Build Icon Set first) so designers see and swap it in the
    /// prefab. Text outlines are TMP material presets saved under Prefabs/UI Materials.
    /// Re-running overwrites the prefab and the scene.
    /// </summary>
    public static class UIBuilder
    {
        const string Root = "Assets";
        const string PrefabPath = Root + "/Prefabs/HUD.prefab";
        const string ScenePath = Root + "/Scenes/Title.unity";
        const string MatFolder = Root + "/Prefabs/UI Materials";
        const float W = 2560f, H = 1440f;

        static TMP_FontAsset serif, sans;
        static readonly Vector2 TL = new(0, 1), TC = new(0.5f, 1), TR = new(1, 1), MC = new(0.5f, 0.5f), BR = new(1, 0), ML = new(0, 0.5f);

        [MenuItem("Tools/Game/Build UI Prefabs", priority = 20)]
        public static void BuildAll()
        {
            LoadFonts();
            BuildHud();
            BuildTitle();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        // ================================================================ HUD prefab
        static void BuildHud()
        {
            EnsureFolder(Root + "/Prefabs");
            var root = new GameObject("HUD", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            Scaler(root);
            var hud = root.AddComponent<Hud>();
            var rt = (RectTransform)root.transform;

            // low-health vignette under everything
            hud.vignette = Img("Vignette", rt, "hud_vignette", 0, 0, 0, 0, TL, new Color(0.85f, 0.14f, 0.23f, 0f));
            StretchFill(hud.vignette.rectTransform);

            // ---- top-left cluster
            var tl = Group("TopLeft", rt, TL);
            var cl = Group("Cluster", tl, TL);
            hud.cluster = cl.gameObject;
            hud.wash = Img("Wash", cl, "hud_wash", 20, 24, 720, 300, TL, Color.white);
            hud.washHeightStage = 300; hud.washHeightDuel = 250;
            // the health bar is one painted brush stroke with no frame; back, trail and fill share
            // the white stroke picture and differ only by tint
            hud.hpBack = Img("HpBack", cl, "hud_hp_back", 66, 36, 490, 40, TL, new Color(0.157f, 0.141f, 0.118f, 0.85f));
            hud.hpTrail = Img("HpTrail", cl, "hud_hp_trail", 66, 36, 490, 40, TL, Hex(0x8a1c26));
            Fill(hud.hpTrail);
            hud.hpFill = Img("HpFill", cl, "hud_hp_fill", 66, 36, 490, 40, TL, Hex(0xf3ece2));
            Fill(hud.hpFill);
            hud.gourdFull = Spr("hud_gourd"); hud.gourdEmpty = Spr("hud_gourd_empty");
            hud.gourdTemplate = Img("Gourd", cl, "hud_gourd", 592, 56, 42, 60, MC, Color.white);
            hud.gourdTemplate.preserveAspect = true; // the full and empty gourds are not the same width
            hud.gourdStep = new Vector2(48, 0);
            hud.talismanFull = Spr("hud_talisman"); hud.talismanEmpty = Spr("hud_talisman_empty");
            hud.talismanTemplate = Img("Talisman", cl, "hud_talisman", 72, 98, 18, 70, TL, Color.white);
            hud.talismanStep = new Vector2(28, 0); hud.talismanFan = 4f;
            hud.slots = Txt("Slots", cl, "I 봉인 부적", 72, 182, 26, 0xe9e2d6, false, TL);
            hud.souls = Txt("Souls", cl, "魂 0", 72, 232, 30, 0xfff2d0, true, TL);
            hud.debugText = Txt("Debug", tl, "", 24, 1140, 24, 0x9effc0, false, TL);
            hud.debugText.gameObject.SetActive(false);

            // ---- top-right: mode label and the controls legend (점프 Space / W, 회피 Shift)
            var tr = Group("TopRight", rt, TR);
            hud.modeLabel = Txt("Mode", tr, "스테이지식", 2512, 36, 26, 0xe9e2d6, false, TR);
            hud.legend = Txt("Legend", tr,
                "이동 A D / ← →\n점프 Space / W   (↓+점프 발판 내려가기)\n베기 J   (공중에서 ↓+J 내려찍기)\n튕겨내기 K (방향키와 함께 누르면 그쪽으로, 누르고 있으면 막기)\n회피 Shift\n부적 던지기 I, 특수 부적 O\n처형, 사당, 결투 받기 F\n환약 R\n행낭 Tab, 메뉴 Esc",
                2512, 88, 26, 0xefe7dc, false, TR, stroke: 6, lineSpacingPx: 8);

            // ---- centre: boss bar
            var c = Group("Centre", rt, MC);
            hud.bossBar = BuildBossBar(c);

            // ---- screens (drawn above the HUD)
            hud.result = BuildResult<ResultScreen>("Result", rt);
            hud.ending = BuildResult<EndingScreen>("Ending", rt);
            hud.bag = BuildBag(rt);
            BuildTutorialHint(rt);
            hud.dialogue = BuildDialogue(rt);
            hud.pause = BuildPause(rt);

            int ui = LayerMask.NameToLayer("UI");
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ui;
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            Debug.Log("[Game] HUD prefab written: " + PrefabPath);
        }

        static BossBar BuildBossBar(RectTransform parent)
        {
            var go = Group("BossBar", parent, MC);
            var bar = go.gameObject.AddComponent<BossBar>();
            var panel = Group("Panel", go, MC);
            bar.panel = panel.gameObject;
            bar.nameText = Txt("Name", panel, "안개 장수 오보로", 1280, 1312, 32, 0xf3e7dc, true, MC, stroke: 6);
            Img("HpBack", panel, "white", 760, 1332, 1040, 14, TL, new Color(0, 0, 0, 0.55f));
            bar.hpFill = Img("HpFill", panel, "white", 760, 1332, 1040, 14, TL, Hex(0xf3ece2));
            Fill(bar.hpFill);
            // talisman segment template: dark back + red fill
            var seg = Img("Segment", panel, "white", 760, 1360, 1040, 20, TL, new Color(0, 0, 0, 0.55f));
            var bs = seg.gameObject.AddComponent<BossSegment>();
            bs.back = seg;
            bs.fill = Img("Fill", seg.rectTransform, "white", 0, 0, 0, 0, TL, Hex(0xd8233a));
            StretchFill(bs.fill.rectTransform);
            Fill(bs.fill);
            bar.segmentTemplate = bs;
            bar.segmentWidth = 1040; bar.segmentGap = 12;
            bar.knots = new Image[3];
            for (int i = 0; i < 3; i++)
            {
                var k = Img("Knot" + i, panel, "white", 1232 + i * 48, 1408, 17, 17, MC, Hex(0x3a2a2a));
                k.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                bar.knots[i] = k;
            }
            panel.gameObject.SetActive(false);
            return bar;
        }

        static T BuildResult<T>(string name, RectTransform parent) where T : ResultScreen
        {
            var go = Stretch(name, parent);
            var scr = go.gameObject.AddComponent<T>();
            var panel = Stretch("Panel", go);
            scr.panel = panel.gameObject;
            scr.dim = Img("Dim", panel, "white", 0, 0, 0, 0, TL, new Color(0, 0, 0, 0.62f));
            StretchFill(scr.dim.rectTransform);
            var c = Group("Content", panel, MC);
            scr.title = Txt("Title", c, typeof(T) == typeof(EndingScreen) ? "봉인 완료" : "一. 황금빛 대숲 통과", 1280, 460, 112, 0xffffff, true, MC, stroke: 12);
            scr.lines = Txt("Lines", c, "", 1280, 660, 40, 0xf4eadf, false, TC, TextAlignmentOptions.Top, stroke: 6, width: 2200, lineSpacingPx: 20);
            panel.gameObject.SetActive(false);
            return scr;
        }

        /// <summary>
        /// Esc pause menu (<see cref="PauseMenu"/>): dim, a sword longer than the screen that flies in
        /// and sticks below the bottom edge, its painted tassel swinging in the wind, a blood-ink splash
        /// where the blade leaves the screen, and four option rows on brush strokes along the blade. Public so an existing HUD prefab can get it without a rebuild.
        /// </summary>
        public static PauseMenu BuildPause(RectTransform parent)
        {
            if (!serif || !sans) LoadFonts();
            var old = parent.Find("Pause");
            if (old) Object.DestroyImmediate(old.gameObject);
            var root = Group("Pause", parent, TL);
            var pm = root.gameObject.AddComponent<PauseMenu>();
            var panel = Group("Panel", root, TL);
            pm.panel = panel.gameObject;
            pm.dim = Img("Dim", panel, "white", 0, 0, 0, 0, TL, new Color(0.02f, 0.02f, 0.03f, 0f));
            StretchFill(pm.dim.rectTransform);
            pm.dim.raycastTarget = true; // swallow clicks meant for the game behind
            pm.inkEdge = Img("Ink Edge", panel, "pause_bleed", 0, 0, 0, 0, TL, new Color(0.02f, 0.02f, 0.025f, 0f));
            StretchFill(pm.inkEdge.rectTransform);
            pm.inkEdge.material = InkRevealMaterial();
            var shake = Group("Shake", panel, TL);
            pm.shakeRoot = shake;

            // the sword is longer than the screen: hilt near the top left, blade leaning right and
            // leaving through the bottom edge, tip stuck in the ground below the screen
            const float tipX = 665f, tipY = 2150f, swordW = 249f, swordH = 2050f;
            var splash = Img("Splash", shake, "pause_splash", 590, H - 20, 860, 620, MC, new Color(1, 1, 1, 0));
            pm.splash = splash;
            // pivot at the tip so the wobble swings around the point stuck in the ground
            var tip = new Vector2(0.5f, 0f);
            var sword = Img("Sword", shake, "pause_sword", tipX, tipY, swordW, swordH, tip, Color.white);
            pm.sword = sword.rectTransform;
            sword.material = MetalMaterial(); // faint glow on the lower blade
            // and a soft white haze around it, reaching a little past the blade (the picture has a
            // 160 px margin at the sword's 440 px width, so it overhangs the sword by the same ratio)
            var glow = Img("Glow", sword.rectTransform, "pause_sword_glow", 0, 0, 0, 0, MC, new Color(1, 1, 1, 0));
            var grt = glow.rectTransform;
            grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one;
            float pad = swordW * 160f / 440f;
            grt.offsetMin = new Vector2(-pad, -pad * swordH / swordW * 440f / 3600f);
            grt.offsetMax = new Vector2(pad, pad * swordH / swordW * 440f / 3600f);
            glow.raycastTarget = false;
            pm.swordGlow = glow;
            // the painted cord and tassel, cut off the sword picture: hangs from where the cord leaves
            // the hilt (72% across, 97% up the sword) and swings around that point
            var tgo = new GameObject("Tassel", typeof(RectTransform));
            tgo.transform.SetParent(sword.transform, false);
            var trt = (RectTransform)tgo.transform;
            trt.anchorMin = trt.anchorMax = new Vector2(0.7188f, 0.9675f);
            trt.pivot = new Vector2(0.0088f, 0.9575f);
            trt.sizeDelta = new Vector2(196, 427);
            trt.anchoredPosition = Vector2.zero;
            pm.tassel = tgo.AddComponent<UiTassel>();
            pm.tassel.sprite = Spr("pause_tassel");
            pm.tassel.raycastTarget = false;
            pm.tassel.liftCurve = 0.45f; // streams out like a flag rather than hanging

            // option rows hang off the blade, following its lean
            // thick enough that the label sits inside the ink. Only the two straight strokes are used:
            // the wavy one (pause_stroke_1) dips away from the label in the middle
            int[] strokeOf = { 0, 2, 0, 2 };
            float[] strokeH = { 126, 160, 146 };
            for (int i = 0; i < 4; i++)
            {
                int v = strokeOf[i];
                var row = Node("Row " + i, shake, 475 + i * 23, 680 + i * 160, 820, 150, TL);
                var stroke = Img("Stroke", row, "pause_stroke_" + v, 0, 75, 820, strokeH[v], ML, new Color(0.2f, 0.18f, 0.17f, 0.95f));
                Fill(stroke);
                stroke.fillAmount = 0;
                var label = Txt("Label", row, "계속하기", 195, 75, 54, 0xe9e2d6, true, ML);
                pm.rows.Add(new PauseMenu.Row { root = row, stroke = stroke, label = label });
            }
            panel.gameObject.SetActive(false);
            return pm;
        }

        /// <summary>Shared material asset for the pause menu's ink frame (Game/UIInkReveal).</summary>
        static Material MetalMaterial()
        {
            const string path = Root + "/Art/UI/pause_metal.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            var sh = Shader.Find("Game/UIMetal");
            if (!sh) { Debug.LogWarning("[Game] shader Game/UIMetal not found"); return null; }
            m = new Material(sh) { name = "pause_metal" };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        static Material InkRevealMaterial()
        {
            const string path = Root + "/Art/UI/pause_ink.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            var sh = Shader.Find("Game/UIInkReveal");
            if (!sh) { Debug.LogWarning("[Game] shader Game/UIInkReveal not found"); return null; }
            m = new Material(sh) { name = "pause_ink" };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>
        /// 행낭 (<see cref="BagScreen"/>) in the pause menu's ink style, laid out like a game screen:
        /// the game greyed and dimmed behind, the tab name large on a black brush stroke, ink-disc tabs
        /// just above the tilted hanji sheet (a folded letter that unfolds panel by panel), and the
        /// selected item on the right over a faint red sun. Public so an existing HUD prefab can get it
        /// without a rebuild (<see cref="PatchBag"/>).
        /// </summary>
        public static BagScreen BuildBag(RectTransform parent)
        {
            if (!serif || !sans) LoadFonts();
            var old = parent.Find("Bag");
            int index = old ? old.GetSiblingIndex() : -1;
            if (old) Object.DestroyImmediate(old.gameObject);
            var go = Stretch("Bag", parent);
            if (index >= 0) go.SetSiblingIndex(index);
            var bag = go.gameObject.AddComponent<BagScreen>();
            // the health cluster and the controls legend step aside while the bag is open
            var hide = new List<GameObject>();
            foreach (var n in new[] { "TopLeft", "TopRight" }) { var t = parent.Find(n); if (t) hide.Add(t.gameObject); }
            bag.hideWhileOpen = hide.ToArray();

            var panel = Stretch("Panel", go);
            bag.panel = panel.gameObject;
            bag.group = panel.gameObject.AddComponent<CanvasGroup>();
            var ink = new Color(0.03f, 0.028f, 0.025f, 0.97f);

            // ---- background: the game behind (greyed by PauseGrey) under a warm dim, then a vignette
            var dim = Img("Dim", panel, "white", 0, 0, 0, 0, TL, new Color(0.16f, 0.14f, 0.12f, 0.62f));
            StretchFill(dim.rectTransform);
            dim.raycastTarget = true; // swallow clicks meant for the game behind
            var vig = Img("Vignette", panel, "hud_vignette", 0, 0, 0, 0, TL, new Color(0.01f, 0.01f, 0.01f, 0.6f));
            StretchFill(vig.rectTransform);
            var c = Group("Content", panel, MC);

            // ---- right side first so the sheet draws over its left edge
            var det = Node("Detail", c, 0, 0, W, H, TL);
            bag.detail = det.gameObject;
            bag.detailGroup = det.gameObject.AddComponent<CanvasGroup>();
            // the picture sits high and smaller, leaving room for the description under it
            const float discY = 740f;
            Img("Sun", det, "bag_disc", 2050, discY - 10, 700, 700, MC, new Color(0.54f, 0.11f, 0.15f, 0.2f));
            var enso = Img("Enso", det, "bag_enso", 2040, discY, 540, 481, MC, new Color(0.93f, 0.89f, 0.82f, 0.5f));
            enso.rectTransform.localRotation = Quaternion.Euler(0, 0, 12);
            // a disc of the same hanji colour as the sheet, so the red seal pictures read on it
            var big = Img("BigDisc", det, "bag_disc", 2040, discY, 340, 340, MC, Hex(0xe8dfcc));
            bag.bigDisc = big.rectTransform;
            bag.bigIcon = Img("Icon", big.rectTransform, "seal", 0, 0, 0, 0, TL, Color.white);
            StretchFill(bag.bigIcon.rectTransform);
            bag.bigIcon.rectTransform.offsetMin = new Vector2(50, 50); bag.bigIcon.rectTransform.offsetMax = new Vector2(-50, -50);
            bag.bigIcon.preserveAspect = true;
            bag.burnMaterial = BurnMaterial();
            // the name on a black stroke that runs off the right edge of the screen
            var nameRow = Node("Name", det, 1480, 440, 1200, 200, ML);
            nameRow.localRotation = Quaternion.Euler(0, 0, -2f);
            var banner = Img("Stroke", nameRow, "bag_stroke", 0, 0, 0, 0, TL, ink);
            StretchFill(banner.rectTransform);
            bag.descName = Txt("Label", nameRow, "정확한 튕겨내기", 130, 100, 76, 0xfbf6ee, true, ML);
            bag.descSub = Txt("DescSub", det, "칸 2", 1620, 570, 38, 0xc9bca8, false, TL);
            // description under the picture (game_text.csv rows desc.<item id>)
            bag.descText = Txt("DescText", det, "", 2040, discY + 205, 36, 0xe2d8c8, true, TC, width: 860, lineSpacingPx: 14, height: 200);

            var act = Node("Action", det, 2040, 1235, 720, 150, MC);
            act.localRotation = Quaternion.Euler(0, 0, -1.5f);
            bag.actionButton = act;
            var actStroke = Img("Stroke", act, "bag_stroke", 0, 0, 0, 0, TL, ink);
            StretchFill(actStroke.rectTransform);
            KeyBadge(act, "Enter", 150, 75, 118, Hex(0x8a1c26), 28, 0xfbf6ee);
            bag.actionLabel = Txt("Label", act, "끼우기", 420, 75, 58, 0xfbf6ee, true, MC);
            bag.actionNote = Txt("ActionNote", det, "사당에서만 바꿀 수 있습니다", 2040, 1330, 28, 0xa89e90, false, MC);

            // ---- the hanji sheet, tilted: a folded letter. Shadow under it, then a RectMask2D that
            // uncovers it panel by panel; the paper and everything on it sit at full size inside
            var sheet = Node("Sheet", c, 90, 330, 1440, 930, TL);
            sheet.localRotation = Quaternion.Euler(0, 0, 1.5f);
            bag.sheet = sheet;
            var shadow = Img("Shadow", sheet, "bag_paper", 26, 30, 1440, 930, TL, new Color(0, 0, 0, 0.6f));
            shadow.type = Image.Type.Sliced;
            bag.sheetShadow = shadow.rectTransform;
            var reveal = Node("Reveal", sheet, -220, -40, 1880, 1010, TL);
            var mask = reveal.gameObject.AddComponent<RectMask2D>();
            mask.softness = new Vector2Int(28, 0);
            bag.reveal = reveal;
            var fold = Node("Letter", reveal, 220, 40, 1440, 930, TL);
            bag.foldContent = fold;
            var paper = Img("Paper", fold, "bag_paper", 0, 0, 0, 0, TL, Color.white);
            StretchFill(paper.rectTransform);
            paper.type = Image.Type.Sliced;
            // fold lines: a brown crease with a light edge beside it, one per panel boundary (placed by code)
            var creases = Stretch("Creases", fold);
            bag.creaseGroup = creases.gameObject.AddComponent<CanvasGroup>();
            bag.creases = new RectTransform[3];
            for (int i = 0; i < 3; i++)
            {
                var cr = Node("Crease" + i, creases, 360 * (i + 1), 465, 14, 860, MC);
                Img("Dark", cr, "white", 4, 430, 4, 860, MC, new Color(0.42f, 0.34f, 0.26f, 0.45f));
                Img("Light", cr, "white", 9, 430, 4, 860, MC, new Color(1f, 0.99f, 0.95f, 0.5f));
                bag.creases[i] = cr;
            }

            var sh = Node("SealHeader", fold, 0, 0, 1440, 150, TL);
            bag.sealHeader = sh.gameObject;
            Txt("Label", sh, "인장 칸", 110, 72, 40, 0x3a302a, true, TL);
            // a slot shows the seal set in it, or the empty slot picture
            var dotGo = Node("Slot", sh, 310, 96, 64, 64, MC);
            var dot = dotGo.gameObject.AddComponent<SlotDot>();
            dot.free = Img("Free", dotGo, "slot", 0, 0, 0, 0, TL, Color.white); StretchFill(dot.free.rectTransform);
            dot.used = Img("Used", dotGo, "seal", 0, 0, 0, 0, TL, Color.white); StretchFill(dot.used.rectTransform);
            dot.used.preserveAspect = true;
            bag.slotTemplate = dot; bag.slotStep = 76; bag.slotHintX = 360;
            bag.slotHint = Txt("SlotHint", sh, "Enter로 끼우고 뺍니다", 588, 80, 30, 0x5a4e44, false, TL);

            var shop = Node("ShopHeader", fold, 0, 0, 1440, 150, TL);
            bag.shopHeader = shop.gameObject;
            Txt("Label", shop, "혼을 바쳐 강해집니다. 바친 것은 되돌릴 수 없습니다.", 110, 76, 32, 0x5a4e44, false, TL);

            bag.columnTitles = new TMP_Text[2];
            for (int i = 0; i < 2; i++) bag.columnTitles[i] = Txt("ColumnTitle" + i, fold, i == 0 ? "몸에 지닌 것" : "얻은 것", 110 + i * 680, 76, 36, 0x5a4e44, true, TL);

            bag.rowTemplate = BuildRow(fold);
            bag.colX = 110; bag.colW = 680; bag.rowTop = 196; bag.rowH = 118;

            // the panels still folded: one paper panel hinged on its left edge, flipped over each fold line by code
            var stack = Img("FoldStack", sheet, "bag_paper", 0, 465, 360, 930, new Vector2(0f, 0.5f), Hex(0xebe3d0));
            stack.type = Image.Type.Sliced;
            stack.pixelsPerUnitMultiplier = 1.4f;
            bag.foldStack = stack.rectTransform;
            bag.foldStackImage = stack;

            bag.map = BuildMap(c);
            bag.mapGroup = bag.map.gameObject.AddComponent<CanvasGroup>();

            // ---- header: the tab name big on a black brush stroke (painted in when the bag opens)
            var head = Node("Header", c, 40, 165, 800, 230, ML);
            head.localRotation = Quaternion.Euler(0, 0, 2.5f);
            var headStroke = Img("Stroke", head, "bag_stroke", 0, 0, 0, 0, TL, ink);
            StretchFill(headStroke.rectTransform);
            Fill(headStroke);
            bag.headerStroke = headStroke;
            var headText = Stretch("Text", head);
            bag.headerText = headText.gameObject.AddComponent<CanvasGroup>();
            bag.title = Txt("Title", headText, "인장", 120, 112, 150, 0xf3ece2, true, ML, stroke: 8);
            bag.shrineLabel = Txt("ShrineLabel", headText, "사당", 520, 124, 44, 0xffd27a, true, ML);

            // souls on a short stroke off the top right edge
            var soul = Node("Souls", c, 1960, 110, 700, 150, ML);
            soul.localRotation = Quaternion.Euler(0, 0, -2f);
            var soulStroke = Img("Stroke", soul, "bag_stroke", 0, 0, 0, 0, TL, ink);
            StretchFill(soulStroke.rectTransform);
            bag.souls = Txt("Label", soul, "魂 0", 470, 75, 62, 0xfff2d0, true, MC);

            // tabs: ink discs with the tab name inside, just above the sheet (placed, sized and popped by code)
            bag.tabDiscs = new Image[4]; bag.tabGlyphs = new TMP_Text[4];
            for (int i = 0; i < 4; i++)
            {
                var d = Img("Tab" + i, c, "bag_disc", 1330 + (i - 1.5f) * 200, 225, 124, 124, MC, Hex(0x2b2724));
                bag.tabDiscs[i] = d;
                var g = Txt("Name", d.rectTransform, "인장", 0, 0, 32, 0x9d9488, true, MC);
                var grt = g.rectTransform;
                grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0.5f);
                grt.anchoredPosition = new Vector2(0, 2); grt.sizeDelta = new Vector2(160, 100);
                bag.tabGlyphs[i] = g;
            }
            bag.prevKey = KeyBadge(c, "Q", 885, 225, 78, Hex(0x15120f), 34, 0xe9e2d6);
            bag.nextKey = KeyBadge(c, "E", 1775, 225, 78, Hex(0x15120f), 34, 0xe9e2d6);

            // ---- key hints along the bottom: closing on the left, the rest small on the right
            KeyBadge(c, "Esc", 130, 1362, 96, Hex(0x8a1c26), 28, 0xfbf6ee);
            Txt("CloseLabel", c, "닫기", 196, 1362, 42, 0xe9e2d6, true, ML);
            bag.footer = Txt("Footer", c, "방향키, 마우스 고르기   ·   Backspace 타이틀로", 2480, 1400, 26, 0x9d9488, false, BR);

            int ui = LayerMask.NameToLayer("UI");
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ui;
            panel.gameObject.SetActive(false);
            return bag;
        }

        /// <summary>Shared material asset for the bag's burning fire talisman (Game/UIBurn).</summary>
        static Material BurnMaterial()
        {
            const string path = Root + "/Art/UI/bag_burn.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            var sh = Shader.Find("Game/UIBurn");
            if (!sh) { Debug.LogWarning("[Game] shader Game/UIBurn not found"); return null; }
            m = new Material(sh) { name = "bag_burn" };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>A key printed inside a small ink disc, centred at (x, y).</summary>
        static RectTransform KeyBadge(Transform parent, string key, float x, float y, float size, Color disc, float fontSize, uint textColor)
        {
            var d = Img("Key " + key, parent, "bag_disc", x, y, size, size, MC, disc);
            var t = Txt("Label", d.rectTransform, key, 0, 0, fontSize, textColor, false, MC);
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0, 2); rt.sizeDelta = new Vector2(size * 1.5f, size);
            return d.rectTransform;
        }

        static BagRow BuildRow(RectTransform parent)
        {
            var r = Node("Row", parent, 110, 196, 620, 104, TL);
            var row = r.gameObject.AddComponent<BagRow>();
            row.serif = serif; row.sans = sans;
            // the selection stroke pokes out to the left of the row (past the sheet's edge in the first column)
            row.stroke = Img("Stroke", r, "bag_stroke", -150, 52, 840, 132, ML, Hex(0x8a1c26));
            row.stroke.type = Image.Type.Sliced;
            row.stroke.pixelsPerUnitMultiplier = 1.7f; // the stroke picture is 226 px tall, the row stroke 132
            row.ring = Img("Ring", r, "bag_disc", 44, 52, 104, 104, MC, new Color(0.54f, 0.11f, 0.15f, 0.85f));
            row.icon = Img("Icon", r, "sword", 44, 52, 80, 80, MC, Color.white);
            row.icon.preserveAspect = true;
            // equipped: a red stamp with a hanji rim on the icon's top-right corner
            var badge = Img("Badge", r, "bag_disc", 92, 16, 66, 66, MC, Hex(0xf3ece2));
            badge.rectTransform.localRotation = Quaternion.Euler(0, 0, -12);
            var badgeIn = Img("Fill", badge.rectTransform, "bag_disc", 0, 0, 0, 0, TL, Hex(0xb3202c));
            StretchFill(badgeIn.rectTransform);
            badgeIn.rectTransform.offsetMin = new Vector2(5, 5); badgeIn.rectTransform.offsetMax = new Vector2(-5, -5);
            row.badge = badge.rectTransform;
            row.badgeText = Txt("Label", badge.rectTransform, "끼움", 0, 0, 22, 0xfbf6ee, true, MC);
            var brt = row.badgeText.rectTransform;
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = new Vector2(0, 1); brt.sizeDelta = new Vector2(80, 40);
            badge.gameObject.SetActive(false);
            row.nameText = Txt("Name", r, "낡은 칼", 116, 52, 44, 0x211c17, true, ML);
            row.tagText = Txt("Tag", r, "", 540, 52, 30, 0x6f675d, false, MC, TextAlignmentOptions.Right);
            var trt = row.tagText.rectTransform;
            trt.pivot = new Vector2(1, 0.5f); trt.sizeDelta = new Vector2(300, 46);
            return row;
        }

        static MapTab BuildMap(RectTransform parent)
        {
            // dark torn paper on the right, where the selected item sits on the other tabs
            var area = Node("Map", parent, 1110, 330, 1380, 930, TL);
            area.localRotation = Quaternion.Euler(0, 0, -1f);
            var map = area.gameObject.AddComponent<MapTab>();
            map.area = area;
            var bg = area.gameObject.AddComponent<Image>();
            bg.sprite = Spr("bag_paper"); bg.type = Image.Type.Sliced; bg.color = new Color(0.2f, 0.185f, 0.165f, 0.97f); bg.raycastTarget = false;
            map.pad = 70;
            map.boxTemplate = Img("Box", area, "white", 0, 0, 10, 10, TL, Color.white);
            map.dotTemplate = Img("Dot", area, "prop_glow_small", 0, 0, 20, 20, MC, Color.white);
            map.ringTemplate = Img("Ring", area, "prop_glow_small", 0, 0, 24, 24, MC, Hex(0xd8233a));
            map.exitMarker = Img("Exit", area, "white", 0, 0, 16, 16, MC, Hex(0xd8233a));
            map.exitMarker.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            map.playerDot = Img("Player", area, "prop_glow_small", 0, 0, 24, 24, MC, Color.white);
            map.legend = Txt("Legend", area, "흰 점 나   노란 점 사당   붉은 원 맹세 결투", 70, 860, 26, 0xa89e90, false, TL);
            area.gameObject.SetActive(false);
            return map;
        }

        /// <summary>
        /// Swap the Bag in Assets/Prefabs/HUD.prefab for a fresh <see cref="BuildBag"/> without touching
        /// the rest of the HUD (the Build UI Prefabs menu rebuilds everything, the Title scene too).
        /// </summary>
        // ================================================================ Dialogue
        const string PortraitFolder = Root + "/Art/Portraits";
        static readonly string[] DialogueArt = { "UI/dlg_bubble", "UI/dlg_choice", "UI/dlg_name", "Portraits/portrait_hero", "Portraits/portrait_kkachi", "Portraits/title_hero" };

        /// <summary>
        /// Conversation screen (<see cref="DialogueBox"/>) in the ink-wash style of the pause menu:
        /// dim and a darker floor, half-body portraits at the bottom corners (hero left), a torn hanji
        /// bubble whose tail points at the speaker, the name on a red brush stroke, and up to three hanji
        /// slips for choices. Public so an existing HUD prefab can get it without a rebuild (<see cref="PatchDialogue"/>).
        /// </summary>
        public static DialogueBox BuildDialogue(RectTransform parent)
        {
            if (!serif || !sans) LoadFonts();
            SetupDialogueArt();
            var old = parent.Find("Dialogue");
            if (old) Object.DestroyImmediate(old.gameObject);
            var root = Group("Dialogue", parent, TL);
            var box = root.gameObject.AddComponent<DialogueBox>();
            var panel = Group("Panel", root, TL);
            box.panel = panel.gameObject;
            box.dim = Img("Dim", panel, "white", 0, 0, 0, 0, TL, new Color(0.02f, 0.02f, 0.03f, 0f));
            StretchFill(box.dim.rectTransform);
            box.dim.raycastTarget = true; // swallow clicks meant for the game behind
            box.shade = Img("Shade", panel, "white", 0, 560, W, H - 560, TL, new Color(1, 1, 1, 0));
            var grad = box.shade.gameObject.AddComponent<UiGradient>();
            grad.top = new Color(0, 0, 0, 0); grad.bottom = new Color(0, 0.0f, 0, 0.75f);

            // portraits stand on the bottom edge, a little past it, in the corners
            var hero = Portrait("portrait_hero");
            var bird = Portrait("portrait_kkachi");
            box.speakers.Add(new DialogueBox.SpeakerArt { id = "hero", displayName = "무사", left = true, portrait = hero, scale = 0.82f, voice = 0.85f });
            box.speakers.Add(new DialogueBox.SpeakerArt { id = "kkachi", displayName = "까치", left = false, portrait = bird, scale = 0.78f, voice = 1.35f });
            box.portraitLeft = PortraitImage("Portrait Left", panel, hero, 0.82f, -120, H + 53, new Vector2(0, 0));
            box.portraitRight = PortraitImage("Portrait Right", panel, bird, 0.78f, W + 53, H + 53, new Vector2(1, 0));
            // both stand on the screen's bottom corners, so a screen narrower or wider than 16:9 keeps them in view
            AnchorCorner(box.portraitLeft.rectTransform, new Vector2(0, 0), new Vector2(-120, -53));
            AnchorCorner(box.portraitRight.rectTransform, new Vector2(1, 0), new Vector2(53, -53));

            // bubble: the rect is the paper body; the picture also holds the tail on its right, so it is
            // centred on the body and mirrored around it when the speaker stands on the left
            const float bw = 1227f, bh = 320f, picW = 1346f;
            box.bubble = Node("Bubble", panel, 667, 853, bw, bh, TL);
            box.bubblePaper = Img("Paper", box.bubble, "dlg_bubble", bw * 0.5f, bh * 0.5f, picW, bh, new Vector2(bw * 0.5f / picW, 0.5f), Color.white);
            var plate = Img("Name", box.bubble, "dlg_name", 67, -45, 333, 88, TL, Color.white);
            plate.rectTransform.localRotation = Quaternion.Euler(0, 0, -2f);
            box.namePlate = plate.rectTransform;
            box.nameText = Txt("Label", plate.rectTransform, "까치", 44, 46, 40, 0xfaeede, true, ML);
            box.text = Txt("Text", box.bubble, "", 139, 84, 53, 0x1e1a18, true, TL, width: 980, height: 220, lineSpacingPx: 20);
            var nxt = Img("Next", box.bubble, "white", bw - 104, bh - 70, 20, 20, MC, Hex(0xc20d17));
            nxt.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            box.next = nxt;

            // choices: hanji slips stacked down and a little to the right, under the hero's hat brim
            for (int i = 0; i < 3; i++)
            {
                var row = new DialogueBox.Row();
                row.root = Node("Choice " + i, panel, 627 + i * 29, 780 + i * 187, 1040, 155, TL);
                row.paper = Img("Paper", row.root, "dlg_choice", 0, 0, 1040, 155, TL, Color.white);
                var mark = Img("Marker", row.root, "white", 93, 77, 18, 18, MC, Hex(0xc20d17));
                mark.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                row.marker = mark;
                row.label = Txt("Label", row.root, "", 139, 77, 48, 0x1e1a18, true, ML, width: 860);
                box.rows.Add(row);
            }
            panel.gameObject.SetActive(false);
            return box;
        }

        /// <summary>Training ground key hint (<see cref="TutorialHint"/>): ink text on a hanji slip (the dialogue choice paper) at the top centre, under the screens.</summary>
        public static TutorialHint BuildTutorialHint(RectTransform parent)
        {
            if (!serif || !sans) LoadFonts();
            var old = parent.Find("TutorialHint");
            if (old) Object.DestroyImmediate(old.gameObject);
            var g = Group("TutorialHint", parent, TC);
            var hint = g.gameObject.AddComponent<TutorialHint>();
            var root = Node("Root", g, W * 0.5f, 140, 1100, 140, MC);
            hint.root = root;
            // centred children: the slip is resized to the text at runtime
            hint.paper = Img("Paper", root, "dlg_choice", 550, 70, 1100, 140, MC, new Color(1, 1, 1, 0));
            Centre(hint.paper.rectTransform);
            hint.text = Txt("Text", root, "", 550, 72, 44, 0x1e1a18, true, MC);
            Centre(hint.text.rectTransform);
            return hint;
        }

        /// <summary>Anchor and pivot at the parent's centre, so resizing the parent keeps the child centred.</summary>
        static void Centre(RectTransform rt)
        {
            var size = rt.sizeDelta;
            rt.anchorMin = rt.anchorMax = rt.pivot = MC;
            rt.sizeDelta = size;
            rt.anchoredPosition = Vector2.zero;
        }

        static Sprite Portrait(string id)
        {
            var s = AssetDatabase.LoadAssetAtPath<Sprite>($"{PortraitFolder}/{id}.png");
            if (!s) Debug.LogWarning("[Game] portrait not found: " + id);
            return s;
        }

        static void AnchorCorner(RectTransform rt, Vector2 corner, Vector2 offset)
        {
            rt.anchorMin = rt.anchorMax = corner;
            rt.anchoredPosition = offset;
        }

        static Image PortraitImage(string name, Transform parent, Sprite s, float scale, float x, float y, Vector2 pivot)
        {
            var size = s ? s.rect.size * scale : new Vector2(800, 1100);
            var rt = Node(name, parent, x, y, size.x, size.y, pivot);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = s;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>Import the dialogue pictures as plain sprites (no mipmaps, transparent edges).</summary>
        static void SetupDialogueArt()
        {
            foreach (var id in DialogueArt)
            {
                string path = $"{Root}/Art/{id}.png";
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) { Debug.LogWarning("[Game] dialogue art missing: " + path); continue; }
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        /// <summary>Add or replace the Dialogue screen in Assets/Prefabs/HUD.prefab without touching the rest (drawn under the pause menu).</summary>
        [MenuItem("Tools/Game/Patch Dialogue Into HUD", priority = 23)]
        public static void PatchDialogue()
        {
            LoadFonts();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var hud = root.GetComponent<Hud>();
                var rt = (RectTransform)root.transform;
                hud.dialogue = BuildDialogue(rt);
                if (hud.pause) hud.dialogue.transform.SetSiblingIndex(hud.pause.transform.GetSiblingIndex());
                // the training hint sits under the dialogue (it hides while a conversation pauses the game anyway)
                var hint = BuildTutorialHint(rt);
                hint.transform.SetSiblingIndex(hud.dialogue.transform.GetSiblingIndex());
                int ui = LayerMask.NameToLayer("UI");
                foreach (var t in hud.dialogue.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ui;
                foreach (var t in hint.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ui;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[Game] Dialogue patched into " + PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>
        /// Keyboard layout picker on the title (<see cref="ControlsPicker"/>): dim, a heading, two hanji
        /// cards (WASD + HJKL, arrows + ZXCV) listing their keys, and a key hint line at the bottom.
        /// </summary>
        public static ControlsPicker BuildControlsPicker(RectTransform parent)
        {
            if (!serif || !sans) LoadFonts();
            SetupBagArt();
            var old = parent.Find("Controls");
            if (old) Object.DestroyImmediate(old.gameObject);
            var root = Group("Controls", parent, TL);
            var cp = root.gameObject.AddComponent<ControlsPicker>();
            var panel = Group("Panel", root, TL);
            cp.panel = panel.gameObject;
            cp.dim = Img("Dim", panel, "white", 0, 0, 0, 0, TL, new Color(0.02f, 0.02f, 0.03f, 0f));
            StretchFill(cp.dim.rectTransform);
            cp.dim.raycastTarget = true;
            cp.heading = Txt("Heading", panel, "조작 방식을 고르세요", W * 0.5f, 290, 64, 0xfff8ec, true, MC, stroke: 8, strokeColor: 0x1a1208);
            cp.footer = Txt("Footer", panel, "", W * 0.5f, 1215, 34, 0xe9dfd0, true, MC, stroke: 6, strokeColor: 0x1a1208);
            var schemes = new[] { ControlScheme.Wasd, ControlScheme.Arrows };
            for (int i = 0; i < 2; i++)
            {
                var o = new ControlsPicker.Option { scheme = schemes[i] };
                o.root = Node("Card " + schemes[i], panel, i == 0 ? 820 : 1740, 770, 860, 720, MC);
                o.paper = Img("Paper", o.root, "bag_paper", 0, 0, 860, 720, TL, Color.white);
                o.paper.type = Image.Type.Sliced;
                var mark = Img("Marker", o.root, "white", 80, 110, 22, 22, MC, Hex(0xc20d17));
                mark.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                o.marker = mark;
                o.title = Txt("Title", o.root, "", 120, 110, 60, 0x1e1a18, true, ML);
                o.keys = Txt("Keys", o.root, "", 120, 190, 38, 0x1e1a18, true, TL, width: 660, lineSpacingPx: 10);
                cp.options.Add(o);
            }
            panel.gameObject.SetActive(false);
            return cp;
        }

        /// <summary>Add or replace the layout picker in the Title scene and hook it to the title menu.</summary>
        [MenuItem("Tools/Game/Patch Controls Picker Into Title", priority = 25)]
        public static void PatchControlsPicker()
        {
            LoadFonts();
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (var go in scene.GetRootGameObjects())
                {
                    var menu = go.GetComponent<TitleMenu>();
                    if (!menu) continue;
                    menu.picker = BuildControlsPicker((RectTransform)go.transform);
                    int ui = LayerMask.NameToLayer("UI");
                    foreach (var t in menu.picker.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ui;
                    EditorUtility.SetDirty(menu);
                }
                EditorSceneManager.SaveScene(scene);
            }
            finally { if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>Fixed screen texts that read their words from the game text table, by the text they were built with.</summary>
        static readonly Dictionary<string, string> StaticTextKeys = new()
        {
            { "인장 칸", "ui.bag.slots" },
            { "혼을 바쳐 강해집니다. 바친 것은 되돌릴 수 없습니다.", "ui.bag.shopNote" },
            { "닫기", "ui.bag.close" },
            { "방향키, 마우스 고르기   ·   Backspace 타이틀로", "ui.bag.footer" },
            { "흰 점 나   노란 점 사당   붉은 원 맹세 결투", "ui.bag.mapLegend" },
            { "프로토타입 (제목 미정)", "ui.title.name" },
            { "↑↓ 고르기 · Enter 시작 · M 소리 켜기/끄기", "ui.title.keys" },
        };

        /// <summary>
        /// Tools/Game/Link Static Texts To Table: put a <see cref="GameTextLabel"/> on every fixed text of the
        /// HUD prefab and the Title scene listed in <see cref="StaticTextKeys"/>, so editing
        /// Resources/Text/game_text.csv changes them too.
        /// </summary>
        [MenuItem("Tools/Game/Link Static Texts To Table", priority = 26)]
        public static void LinkStaticTexts()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            int n;
            try { n = TagTexts(root); PrefabUtility.SaveAsPrefabAsset(root, PrefabPath); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            int m = 0;
            foreach (var go in scene.GetRootGameObjects()) m += TagTexts(go);
            EditorSceneManager.SaveScene(scene);
            if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
            Debug.Log($"[Game] static texts linked: HUD {n}, Title {m}");
        }

        static int TagTexts(GameObject root)
        {
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!StaticTextKeys.TryGetValue(t.text, out var key)) continue;
                var l = t.GetComponent<GameTextLabel>() ?? t.gameObject.AddComponent<GameTextLabel>();
                l.key = key;
                EditorUtility.SetDirty(l);
                n++;
            }
            return n;
        }

        /// <summary>
        /// One font for all game text: every TextMeshPro text saved with the sans font in the HUD prefab,
        /// the Title scene and the Tutorial scene gets the dialogue's serif, keeping its outline width and
        /// colour (as a serif outline preset). The stage scenes are left alone (other people edit them);
        /// <see cref="FontUnifier"/> switches their text at runtime.
        /// </summary>
        [MenuItem("Tools/Game/Use Serif Font In UI", priority = 24)]
        public static void UseSerifFont()
        {
            LoadFonts();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            int n;
            try { n = SwapToSerif(root); PrefabUtility.SaveAsPrefabAsset(root, PrefabPath); }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            Debug.Log($"[Game] HUD: {n} texts to serif");
            foreach (var path in new[] { ScenePath, Root + "/Scenes/Tutorial.unity" })
            {
                if (!File.Exists(path)) continue;
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                int m = 0;
                foreach (var go in scene.GetRootGameObjects()) m += SwapToSerif(go);
                EditorSceneManager.SaveScene(scene);
                if (SceneManager.sceneCount > 1) EditorSceneManager.CloseScene(scene, true);
                Debug.Log($"[Game] {path}: {m} texts to serif");
            }
        }

        static int SwapToSerif(GameObject root)
        {
            int n = 0;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            {
                if (!t.font || t.font == serif || !t.font.name.Contains("Sans")) continue;
                var old = t.fontSharedMaterial;
                bool outline = old && old != t.font.material && old.IsKeywordEnabled(ShaderUtilities.Keyword_Outline);
                float w = outline && old.HasProperty("_OutlineWidth") ? old.GetFloat("_OutlineWidth") : 0;
                var c = outline && old.HasProperty("_OutlineColor") ? old.GetColor("_OutlineColor") : Color.black;
                t.font = serif;
                t.fontSharedMaterial = outline ? OutlineMaterial(serif, w, c) : serif.material;
                EditorUtility.SetDirty(t);
                n++;
            }
            return n;
        }

        [MenuItem("Tools/Game/Patch Bag Into HUD", priority = 22)]
        public static void PatchBag()
        {
            SetupBagArt();
            LoadFonts();
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var hud = root.GetComponent<Hud>();
                hud.bag = BuildBag((RectTransform)root.transform);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[Game] Bag patched into " + PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>Import settings for the bag art: sprites; the paper and the brush stroke sliced so their torn and ragged edges keep their size.</summary>
        static void SetupBagArt()
        {
            foreach (var id in new[] { "bag_paper", "bag_disc", "bag_stroke", "bag_line", "bag_enso" })
            {
                string path = $"{Root}/Art/UI/{id}.png";
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) continue;
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                // sliced: (left, bottom, right, top)
                var border = id == "bag_paper" ? new Vector4(110, 110, 110, 110) : id == "bag_stroke" ? new Vector4(200, 0, 190, 0) : Vector4.zero;
                if (ti.spriteBorder != border) { ti.spriteBorder = border; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        // ================================================================ Title scene
        static void BuildTitle()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder(Root + "/Scenes");
            var prev = SceneManager.GetActiveScene();
            // keep the open scene if it is saved and is not the Title scene being rebuilt
            bool additive = !string.IsNullOrEmpty(prev.path) && prev.path != ScenePath && SceneManager.sceneCount == 1;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, additive ? NewSceneMode.Additive : NewSceneMode.Single);
            SceneManager.SetActiveScene(scene);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 3.6f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Hex(0x0b0a08);
            camGo.transform.position = new Vector3(6.4f, -3.6f, -10);

            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<InputSystemUIInputModule>();

            var root = new GameObject("Title", typeof(RectTransform));
            var canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            Scaler(root);
            root.AddComponent<GraphicRaycaster>();
            var rt = (RectTransform)root.transform;

            // the prototype menu shows the game's own parallax, panned 40 px/s, with the time of day swaying a little
            var par = StageBuilder.BuildParallax(0, true);
            var bd = camGo.AddComponent<TitleBackdrop>();
            bd.parallax = par;

            // near-black over the moving forest, so the art and the red read like a poster
            var veil = Img("Veil", rt, "white", 0, 0, 0, 0, TL, new Color(0.02f, 0.018f, 0.02f, 0.93f));
            StretchFill(veil.rectTransform);
            var fade = Img("Floor", rt, "white", 0, 980, W, H - 980, TL, Color.white);
            var fg = fade.gameObject.AddComponent<UiGradient>();
            fg.top = new Color(0.35f, 0.02f, 0.04f, 0f); fg.bottom = new Color(0.35f, 0.02f, 0.04f, 0.45f);

            var menu = root.AddComponent<TitleMenu>();
            // key art on the right: the hero portrait over a red ink burst, cut by the bottom edge
            var art = Node("Art", rt, 0, 0, W, H, TL);
            menu.artGroup = art.gameObject.AddComponent<CanvasGroup>();
            menu.artGroup.blocksRaycasts = false;
            var splash = Img("Splash", art, "pause_splash", 2150, 1010, 1100, 790, MC, new Color(0.55f, 0.05f, 0.08f, 0.9f));
            splash.rectTransform.localRotation = Quaternion.Euler(0, 0, -8f);
            var heroSpr = Portrait("title_hero");
            var heroImg = PortraitImage("Hero", art, heroSpr, 1.0f, 1940, 1480, new Vector2(0.5f, 0f));
            heroImg.preserveAspect = true;

            var l = Group("Left", rt, TL);
            // the name in blood red with a thin underline, like a logo
            var head = Node("Title", l, 0, 0, 1400, 520, TL);
            menu.titleGroup = head.gameObject.AddComponent<CanvasGroup>();
            Txt("GameTitle", head, "프로토타입 (제목 미정)", 150, 250, 140, 0xd3283a, true, ML, stroke: 6, strokeColor: 0x120406);
            Img("Underline", head, "white", 158, 345, 1180, 6, ML, new Color(0.83f, 0.16f, 0.23f, 0.9f));

            // plain menu: the chosen row is white with a red diamond and steps right
            int n = menu.items.Count;
            menu.itemTexts = new TMP_Text[n]; menu.itemRows = new RectTransform[n]; menu.itemMarkers = new Graphic[n];
            for (int i = 0; i < n; i++)
            {
                var row = Node("Item" + i, l, 200, 640 + i * 118, 700, 110, TL);
                var hit = Img("Hit", row, "white", 0, 0, 700, 110, TL, new Color(0, 0, 0, 0));
                hit.raycastTarget = true;
                var mark = Img("Marker", row, "white", 22, 55, 26, 26, MC, Hex(0xd3283a));
                mark.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
                var label = Txt("Label", row, menu.items[i].name, 70, 55, 62, 0xffffff, true, ML);
                var item = row.gameObject.AddComponent<TitleMenuItem>();
                item.menu = menu; item.index = i;
                menu.itemTexts[i] = label; menu.itemRows[i] = row; menu.itemMarkers[i] = mark;
            }
            menu.itemX = 0; menu.itemXSelected = 22;
            menu.itemColor = Hex(0x8e8a9a); menu.itemColorSelected = Hex(0xfff6ea);
            menu.rowsStart = 0.3f; menu.rowStagger = 0.08f;
            Txt("Keys", l, "↑↓ 고르기 · Enter 시작 · M 소리 켜기/끄기", 150, 1380, 30, 0xb8ad9f, true, ML);

            // the layout picker last, so it covers everything when it opens
            menu.picker = BuildControlsPicker(rt);

            int uiLayer = LayerMask.NameToLayer("UI");
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = uiLayer;
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddTitleToBuildSettings();
            if (additive)
            {
                SceneManager.SetActiveScene(prev);
                EditorSceneManager.CloseScene(scene, true);
            }
            Debug.Log("[Game] Title scene written: " + ScenePath);
        }

        /// <summary>Rebuild only Assets/Scenes/Title.unity (the HUD prefab is left alone), then link its fixed texts to the text table.</summary>
        [MenuItem("Tools/Game/Build Title Scene", priority = 21)]
        public static void BuildTitleScene()
        {
            LoadFonts();
            AssetDatabase.Refresh();
            SetupDialogueArt(); // the title's key art is a portrait sprite too
            BuildTitle();
            LinkStaticTexts();
        }

        static void AddTitleToBuildSettings()
        {
            var list = EditorBuildSettings.scenes.Where(s => s.path != ScenePath).ToList();
            list.Insert(0, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        // ================================================================ helpers
        static void LoadFonts()
        {
            serif = Resources.Load<TMP_FontAsset>(UiFonts.SerifPath);
            // one font for all game text (the dialogue's serif): the sans slot points at it too
            sans = serif;
            if (!serif || !sans) Debug.LogWarning("[Game] Korean TMP fonts missing (Resources/Fonts/Serif SDF, Sans SDF): run Tools/Game/Build Fonts. Using the TMP default.");
            if (!serif) serif = TMP_Settings.defaultFontAsset;
            if (!sans) sans = TMP_Settings.defaultFontAsset;
        }

        static void Scaler(GameObject go)
        {
            var s = go.AddComponent<CanvasScaler>();
            s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            s.referenceResolution = new Vector2(W, H);
            s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            s.matchWidthOrHeight = 1f;
        }

        static Color Hex(uint c) => Palette.Hex(c);
        static Color WithA(Color c, float a) { c.a = a; return c; }

        static Sprite Spr(string id)
        {
            var s = IconSet.Sprite(id);
            if (s) return s;
            foreach (var folder in new[] { "UI", "Icons", "Props" })
            {
                s = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Art/{folder}/{id}.png");
                if (s) return s;
            }
            Debug.LogWarning("[Game] UI sprite not found: " + id);
            return null;
        }

        /// <summary>A 2560x1440 layout rect pinned to a screen corner or the centre; children use prototype x2 coordinates from its top-left.</summary>
        static RectTransform Group(string name, Transform parent, Vector2 anchor)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor; rt.pivot = anchor;
            rt.sizeDelta = new Vector2(W, H);
            rt.anchoredPosition = Vector2.zero;
            return rt;
        }

        static RectTransform Stretch(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            StretchFill(rt);
            return rt;
        }

        static void StretchFill(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            rt.pivot = MC;
        }

        /// <summary>Rect anchored at the parent's top-left; (x, y) is where its pivot sits, y measured down.</summary>
        static RectTransform Node(string name, Transform parent, float x, float y, float w, float h, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = TL; rt.pivot = pivot;
            rt.sizeDelta = new Vector2(w, h);
            rt.anchoredPosition = new Vector2(x, -y);
            return rt;
        }

        static Image Img(string name, Transform parent, string spriteId, float x, float y, float w, float h, Vector2 pivot, Color color)
        {
            var rt = Node(name, parent, x, y, w, h, pivot);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = Spr(spriteId);
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        static void Fill(Image img)
        {
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillOrigin = (int)Image.OriginHorizontal.Left;
            img.fillAmount = 1f;
        }

        /// <summary>
        /// TMP text at prototype x2 coordinates. The pivot picks the alignment (top-left, top-centre,
        /// centre, top-right, bottom-right). <paramref name="stroke"/> is the prototype stroke
        /// thickness x2 in px, turned into a shared outline material preset.
        /// </summary>
        static TextMeshProUGUI Txt(string name, Transform parent, string text, float x, float y, float size, uint color, bool useSerif, Vector2 pivot,
            TextAlignmentOptions? align = null, float stroke = 0, uint strokeColor = 0x000000, float width = 0, float lineSpacingPx = 0, float height = 0)
        {
            bool wrap = width > 0;
            float w = wrap ? width : 2400f, h = height > 0 ? height : size * 1.5f;
            var rt = Node(name, parent, x, y, w, h, pivot);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            var font = useSerif ? serif : sans;
            if (font) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = Hex(color);
            t.raycastTarget = false;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.alignment = align ?? AlignFor(pivot);
            if (lineSpacingPx > 0) t.lineSpacing = lineSpacingPx / size * 100f;
            if (stroke > 0 && font) t.fontSharedMaterial = OutlineMaterial(font, OutlineWidth(stroke, size), Hex(strokeColor));
            return t;
        }

        static TextAlignmentOptions AlignFor(Vector2 pivot)
        {
            if (pivot == TL) return TextAlignmentOptions.TopLeft;
            if (pivot == TC) return TextAlignmentOptions.Top;
            if (pivot == TR) return TextAlignmentOptions.TopRight;
            if (pivot == BR) return TextAlignmentOptions.BottomRight;
            if (pivot == ML) return TextAlignmentOptions.Left;
            return TextAlignmentOptions.Center;
        }

        // Phaser strokes are centred on the glyph edge; this approximates the same visible rim in TMP's SDF units.
        static float OutlineWidth(float strokePx, float size) => Mathf.Round(Mathf.Clamp(strokePx * 0.5f / size * 4f, 0.1f, 0.4f) * 20f) / 20f;

        static readonly Dictionary<string, Material> mats = new();

        static Material OutlineMaterial(TMP_FontAsset font, float width, Color color)
        {
            string key = $"{font.name} Outline {width:0.00} {ColorUtility.ToHtmlStringRGB(color)}";
            if (mats.TryGetValue(key, out var cached) && cached) return cached;
            EnsureFolder(MatFolder);
            string path = $"{MatFolder}/{key}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(font.material);
                AssetDatabase.CreateAsset(m, path);
            }
            else m.CopyPropertiesFromMaterial(font.material);
            m.shaderKeywords = font.material.shaderKeywords;
            m.EnableKeyword(ShaderUtilities.Keyword_Outline);
            m.SetFloat("_OutlineWidth", width);
            m.SetColor("_OutlineColor", color);
            // TMP centres the outline on the glyph edge and shrinks the face by half of it; Phaser draws the
            // fill over its stroke, so grow the face back to keep letters their full size and colour
            m.SetFloat(ShaderUtilities.ID_FaceDilate, width * 0.5f);
            EditorUtility.SetDirty(m);
            mats[key] = m;
            return m;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
#endif
