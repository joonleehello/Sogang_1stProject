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
                "이동 A D / ← →\n점프 Space / W   (↓+점프 발판 내려가기)\n베기 J   (공중에서 ↓+J 내려찍기)\n튕겨내기 K (방향키와 함께 누르면 그쪽으로, 누르고 있으면 막기)\n회피 Shift\n부적 던지기 I, 특수 부적 O\n처형, 사당, 결투 받기 F\n환약 R\n행낭 Tab / Esc",
                2512, 88, 26, 0xefe7dc, false, TR, stroke: 6, lineSpacingPx: 8);

            // ---- centre: boss bar
            var c = Group("Centre", rt, MC);
            hud.bossBar = BuildBossBar(c);

            // ---- screens (drawn above the HUD)
            hud.result = BuildResult<ResultScreen>("Result", rt);
            hud.ending = BuildResult<EndingScreen>("Ending", rt);
            hud.bag = BuildBag(rt);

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

        static BagScreen BuildBag(RectTransform parent)
        {
            var go = Stretch("Bag", parent);
            var bag = go.gameObject.AddComponent<BagScreen>();
            var panel = Stretch("Panel", go);
            bag.panel = panel.gameObject;
            var back = Img("Backdrop", panel, "bag_frame", 0, 0, 0, 0, TL, Color.white);
            StretchFill(back.rectTransform);
            var c = Group("Content", panel, MC);

            // tabs (positions and sizes are set while open)
            bag.tabs = new TMP_Text[4];
            for (int i = 0; i < 4; i++) bag.tabs[i] = Txt("Tab" + i, c, "행낭", 1280 + (i - 1.5f) * 300, 116, 42, 0x9d9488, true, TC);
            bag.prevHint = Txt("PrevHint", c, "Q ◀", 580, 120, 32, 0xbdb3a5, false, TC);
            bag.nextHint = Txt("NextHint", c, "▶ E", 1980, 120, 32, 0xbdb3a5, false, TC);
            bag.shrineLabel = Txt("ShrineLabel", c, "사당", 160, 108, 36, 0xffd27a, true, TL);
            bag.souls = Txt("Souls", c, "魂 0", 2400, 108, 40, 0xfff2d0, true, TR);

            // seal tab header: label, slot pictures, hint
            var sh = Group("SealHeader", c, MC);
            bag.sealHeader = sh.gameObject;
            Txt("Label", sh, "인장 칸", 180, 280, 36, 0xe9dfcf, true, TL);
            var dotGo = Node("Slot", sh, 372, 304, 36, 36, MC);
            var dot = dotGo.gameObject.AddComponent<SlotDot>();
            dot.free = Img("Free", dotGo, "slot", 0, 0, 0, 0, TL, Color.white); StretchFill(dot.free.rectTransform);
            dot.used = Img("Used", dotGo, "seal", 0, 0, 0, 0, TL, Color.white); StretchFill(dot.used.rectTransform);
            bag.slotTemplate = dot; bag.slotStep = 52; bag.slotHintX = 400;
            bag.slotHint = Txt("SlotHint", sh, "Enter로 끼우고 뺍니다", 556, 284, 28, 0xc9bca8, false, TL);

            var shop = Group("ShopHeader", c, MC);
            bag.shopHeader = shop.gameObject;
            Txt("Label", shop, "혼을 바쳐 강해집니다. 바친 것은 되돌릴 수 없습니다.", 180, 280, 30, 0xc9bca8, false, TL);

            bag.columnTitles = new TMP_Text[2];
            for (int i = 0; i < 2; i++) bag.columnTitles[i] = Txt("ColumnTitle" + i, c, i == 0 ? "몸에 지닌 것" : "얻은 것", 180 + i * 660, 264, 34, 0xc9bca8, true, TL);

            bag.rowTemplate = BuildRow(c);
            bag.colX = 180; bag.colW = 660; bag.rowTop = 340; bag.rowTopSeal = 392; bag.rowH = 100;

            bag.map = BuildMap(c);

            bag.descName = Txt("DescName", c, "낡은 칼", 1600, 320, 60, 0xffffff, true, TL);
            bag.descSub = Txt("DescSub", c, "", 1600, 420, 32, 0xffd27a, false, TL);
            bag.footer = Txt("Footer", c, "방향키 고르기   ·   Q E 탭   ·   Tab/Esc 닫기   ·   Backspace 타이틀로", 1280, 1316, 28, 0xa89e90, false, TC);

            panel.gameObject.SetActive(false);
            return bag;
        }

        static BagRow BuildRow(RectTransform parent)
        {
            var r = Node("Row", parent, 180, 340, 600, 88, TL);
            var row = r.gameObject.AddComponent<BagRow>();
            row.serif = serif; row.sans = sans;
            row.highlight = Img("Highlight", r, "white", -20, -12, 600, 88, TL, new Color(1, 1, 1, 0.08f));
            row.bar = Img("Bar", r, "white", -20, -12, 8, 88, TL, Hex(0xd8233a));
            row.ring = Img("Ring", r, "prop_glow_small", 36, 36, 84, 84, MC, new Color(0.85f, 0.14f, 0.23f, 0.75f));
            row.icon = Img("Icon", r, "sword", 36, 36, 64, 64, MC, Color.white);
            row.icon.preserveAspect = true;
            row.nameText = Txt("Name", r, "낡은 칼", 92, 12, 36, 0xf4efe6, true, TL);
            row.tagText = Txt("Tag", r, "", 568, 18, 26, 0xa89e90, false, TR);
            return row;
        }

        static MapTab BuildMap(RectTransform parent)
        {
            var area = Node("Map", parent, 900, 264, 1480, 800, TL);
            var map = area.gameObject.AddComponent<MapTab>();
            map.area = area;
            var bg = area.gameObject.AddComponent<Image>();
            bg.sprite = Spr("white"); bg.color = Hex(0x15120e); bg.raycastTarget = false;
            var ol = area.gameObject.AddComponent<Outline>();
            ol.effectColor = new Color(0.91f, 0.87f, 0.81f, 0.4f); ol.effectDistance = new Vector2(2, -2);
            map.boxTemplate = Img("Box", area, "white", 0, 0, 10, 10, TL, Color.white);
            map.dotTemplate = Img("Dot", area, "prop_glow_small", 0, 0, 20, 20, MC, Color.white);
            map.ringTemplate = Img("Ring", area, "prop_glow_small", 0, 0, 24, 24, MC, Hex(0xd8233a));
            map.exitMarker = Img("Exit", area, "white", 0, 0, 16, 16, MC, Hex(0xd8233a));
            map.exitMarker.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            map.playerDot = Img("Player", area, "prop_glow_small", 0, 0, 24, 24, MC, Color.white);
            map.legend = Txt("Legend", area, "흰 점 나   노란 점 사당   붉은 원 맹세 결투", 20, 748, 24, 0xa89e90, false, TL);
            area.gameObject.SetActive(false);
            return map;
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

            // dark veil, lighter at the top
            var veil = Img("Veil", rt, "white", 0, 0, 0, 0, TL, Color.white);
            StretchFill(veil.rectTransform);
            var grad = veil.gameObject.AddComponent<UiGradient>();
            grad.top = new Color(0, 0, 0, 0.05f); grad.bottom = new Color(0, 0, 0, 0.7f);

            var l = Group("Left", rt, TL);
            Txt("GameTitle", l, "부적 봉인 검술", 220, 300, 192, 0xfff8ec, true, TL, stroke: 12, strokeColor: 0x1a1208);
            Txt("Subtitle", l, "프로토타입 (제목 미정)", 232, 536, 48, 0xfff3e2, true, TL, stroke: 8, strokeColor: 0x1a1208);
            var menu = root.AddComponent<TitleMenu>();
            menu.itemTexts = new TMP_Text[menu.items.Count];
            for (int i = 0; i < menu.items.Count; i++)
            {
                var t = Txt("Item" + i, l, menu.items[i].name, 240, 720 + i * 104, 60, 0xffffff, true, TL, stroke: 8, width: 640);
                t.raycastTarget = true;
                var item = t.gameObject.AddComponent<TitleMenuItem>();
                item.menu = menu; item.index = i;
                menu.itemTexts[i] = t;
            }
            menu.itemX = 240; menu.itemXSelected = 272;
            var br = Group("BottomRight", rt, BR);
            Txt("Keys", br, "↑↓ 고르기 · Enter 시작 · M 소리 켜기/끄기", 2500, 1380, 28, 0xe9dfd0, false, BR, stroke: 6);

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
            sans = Resources.Load<TMP_FontAsset>(UiFonts.SansPath);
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
