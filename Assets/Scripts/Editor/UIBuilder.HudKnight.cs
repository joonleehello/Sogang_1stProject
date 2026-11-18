#if UNITY_EDITOR
using Game.Core;
using Game.UI;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.UI;

namespace Game.EditorTools
{
    /// <summary>
    /// The Hollow Knight style HUD (Tools/Game/Patch HUD Layout): replaces the top-left cluster of the
    /// existing HUD prefab with one healing gourd (liquid shader), a brush-stroke health bar beside it and
    /// the talisman slips under the bar; puts the 엽전 counter with its gain popup at the top right; and adds
    /// the interact prompt, the 능력 획득 card and the cinema bars. Only those parts are rebuilt; the rest of
    /// the prefab (bag, dialogue, pause...) is left alone.
    /// </summary>
    public static partial class UIBuilder
    {
        static readonly string[] KnightArt =
        {
            "hud_vessel", "hud_vessel_mask", "hud_blot", "hud_ofuda", "hud_ofuda_spent", "hud_coin",
            "ability_dash", "ability_ult", "hud_vessel_white", "ability_ult_white", "ability_dash_white", "hud_bar", "hud_coin_ink", "ui_divider", "ui_keycap", "ui_letterbox", "ui_glow", "ui_ring",
        };

        [MenuItem("Tools/Game/Patch HUD Layout (Hollow Knight)", priority = 24)]
        public static void PatchKnightHud()
        {
            LoadFonts();
            SetupKnightArt();
            BuildCoinSprite();
            SetIcon("souls", "hud_coin_ink");
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var hud = root.GetComponent<Hud>();
                var rt = (RectTransform)root.transform;
                BuildKnightCluster(hud, rt);
                BuildKnightTopRight(hud, rt);
                hud.prompt = BuildPrompt(rt);
                hud.itemCard = BuildItemCard(rt);
                hud.letterbox = BuildLetterbox(rt);
                hud.ability = BuildAbility(rt);
                // draw order: prompt over the world UI, bars under the conversation, the card under the pause menu
                if (hud.dialogue) hud.letterbox.transform.SetSiblingIndex(hud.dialogue.transform.GetSiblingIndex());
                if (hud.pause) hud.ability.transform.SetSiblingIndex(hud.pause.transform.GetSiblingIndex());
                int ui = LayerMask.NameToLayer("UI");
                foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = ui;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log("[Game] Hollow Knight HUD layout patched into " + PrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        /// <summary>The one off-white every HUD picture and the health bar share.</summary>
        static Color Bone => Hex(0xf3efe8);

        static void SetupKnightArt()
        {
            foreach (var id in KnightArt)
            {
                string path = $"{Root}/Art/UI/{id}.png";
                if (AssetImporter.GetAtPath(path) is not TextureImporter ti) { Debug.LogWarning("[Game] HUD art missing: " + path); continue; }
                bool dirty = false;
                if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; dirty = true; }
                if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; dirty = true; }
                if (ti.mipmapEnabled) { ti.mipmapEnabled = false; dirty = true; }
                if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; dirty = true; }
                if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        /// <summary>
        /// Resources/Sprite Assets/Coin: the 엽전 as a TMP sprite, written into texts as UiUtil.Coin
        /// (&lt;sprite="Coin" name="coin" tint=1&gt;) in place of the old 魂 glyph.
        /// </summary>
        static void BuildCoinSprite()
        {
            const string dir = Root + "/Resources/Sprite Assets";
            EnsureFolder(dir);
            string path = dir + "/Coin.asset";
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Art/UI/hud_coin.png");
            if (!tex) { Debug.LogWarning("[Game] hud_coin.png missing"); return; }
            var sa = AssetDatabase.LoadAssetAtPath<TMP_SpriteAsset>(path);
            if (!sa)
            {
                sa = ScriptableObject.CreateInstance<TMP_SpriteAsset>();
                sa.name = "Coin";
                AssetDatabase.CreateAsset(sa, path);
            }
            // a fresh asset has no version and TMP would try to upgrade it from the old sprite list
            var so = new SerializedObject(sa);
            var ver = so.FindProperty("m_Version");
            if (ver != null && ver.stringValue != "1.1.0") { ver.stringValue = "1.1.0"; so.ApplyModifiedPropertiesWithoutUndo(); }
            if (sa.spriteInfoList == null) sa.spriteInfoList = new System.Collections.Generic.List<TMP_Sprite>();
            sa.spriteSheet = tex;
            if (!sa.material)
            {
                var mat = new Material(Shader.Find("TextMeshPro/Sprite")) { name = "Coin Material" };
                AssetDatabase.AddObjectToAsset(mat, sa);
                sa.material = mat;
            }
            sa.material.SetTexture(ShaderUtilities.ID_MainTex, tex);
            int w = tex.width, h = tex.height;
            sa.spriteGlyphTable.Clear();
            sa.spriteCharacterTable.Clear();
            // sits on the baseline a little below the cap height, with a small gap after it
            var g = new TMP_SpriteGlyph { index = 0, metrics = new GlyphMetrics(w, h, 0, h * 0.86f, w * 1.08f), glyphRect = new GlyphRect(0, 0, w, h), scale = 1f };
            sa.spriteGlyphTable.Add(g);
            sa.spriteCharacterTable.Add(new TMP_SpriteCharacter(0xE000, g) { name = "coin" });
            sa.UpdateLookupTables();
            EditorUtility.SetDirty(sa);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Point IconSet entry <paramref name="id"/> at Art/UI/<paramref name="sprite"/>.png (adds it if missing).</summary>
        static void SetIcon(string id, string sprite)
        {
            var set = AssetDatabase.LoadAssetAtPath<IconSet>(Root + "/Resources/IconSet.asset");
            var spr = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Art/UI/{sprite}.png");
            if (!set || !spr) return;
            var e = set.entries.Find(x => x.id == id);
            if (e == null) set.entries.Add(new IconSet.Entry { id = id, sprite = spr });
            else e.sprite = spr;
            EditorUtility.SetDirty(set);
        }

        static Material ShaderMaterial(string file, string shader)
        {
            string path = $"{Root}/Art/UI/{file}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m) return m;
            var sh = Shader.Find(shader);
            if (!sh) { Debug.LogWarning("[Game] shader not found: " + shader); return null; }
            m = new Material(sh) { name = file };
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ---------------------------------------------------------------- top left
        static void BuildKnightCluster(Hud hud, RectTransform rt)
        {
            var tl = rt.Find("TopLeft") as RectTransform ?? Group("TopLeft", rt, TL);
            var old = tl.Find("Cluster");
            int index = old ? old.GetSiblingIndex() : 0;
            if (old) Object.DestroyImmediate(old.gameObject);
            var cl = Group("Cluster", tl, TL);
            cl.SetSiblingIndex(index);
            hud.cluster = cl.gameObject;
            hud.clusterGroup = cl.gameObject.AddComponent<CanvasGroup>();
            hud.clusterGroup.interactable = false; hud.clusterGroup.blocksRaycasts = false;
            hud.wash = null;

            // layout grid: screen margin M on every side, gap G between neighbours. The gourd's left edge sits
            // on the margin; the bar starts G right of it at the height of the upper bulb; the talisman row starts
            // under the bar's head and ends on the gourd's base line.
            const float M = 84, G = 18, BarGap = -14;
            const float vh = 192, vw = vh * 353f / 512f, vx = M + vw * 0.5f, vy = M - 38 + vh * 0.5f;
            // soft ink behind the gourd and the start of the bar
            var blot = Img("Blot", cl, "hud_blot", vx + 110, vy + 6, 720, 400, MC, new Color(1, 1, 1, 0.34f));

            // health bar: the pause menu's brush stroke, head by the gourd's shoulder
            // the dark back is a little larger than the stroke and reads as its ink outline; trail and fill share one size
            const float bx = vx + vw * 0.5f + BarGap, by = vy - vh * 0.5f + vh * 0.3f, bw = 560, bh = 40;
            hud.hpBack = Img("HpBack", cl, "hud_bar", bx - 4, by, bw + 8, bh + 10, ML, new Color(0.03f, 0.03f, 0.035f, 0.7f));
            hud.hpTrail = Img("HpTrail", cl, "hud_bar", bx, by, bw, bh, ML, Hex(0x9a1420));
            Fill(hud.hpTrail);
            hud.hpFill = Img("HpFill", cl, "hud_bar", bx, by, bw, bh, ML, Hex(0xf3efe8));
            Fill(hud.hpFill);
            hud.hpColor = Hex(0xf3efe8); hud.hpLowColor = Hex(0xff8f80); hud.trailColor = Hex(0x9a1420);

            // the gourd: glow, then liquid inside the mask, then the painted outline and cord
            var vessel = Node("Vessel", cl, vx, vy, vw, vh, MC);
            var hv = vessel.gameObject.AddComponent<HudVessel>();
            hv.blot = blot;
            hv.flare = Img("Flare", vessel, "ui_glow", vw * 0.5f, vh * 0.58f, 330, 330, MC, new Color(1f, 0.62f, 0.45f, 0f));
            var body = Node("Body", vessel, vw * 0.5f, vh, vw, vh, new Vector2(0.5f, 0f));
            hv.body = body;
            hv.liquid = Img("Liquid", body, "hud_vessel_mask", vw * 0.5f, vh * 0.5f, vw, vh, MC, Color.white);
            var mat = ShaderMaterial("hud_liquid", "Game/UILiquid");
            if (mat)
            {
                mat.SetColor("_Deep", Hex(0x5c0a12));
                mat.SetColor("_Light", Hex(0xe8463a));
                mat.SetColor("_Surface", Hex(0xffd9c4));
                mat.SetColor("_Glass", new Color(1f, 0.96f, 0.9f, 0.09f));
                mat.SetFloat("_Bottom", 0.05f); mat.SetFloat("_Top", 0.78f);
                EditorUtility.SetDirty(mat);
            }
            hv.liquid.material = mat;
            hv.outline = Img("Outline", body, "hud_vessel_white", vw * 0.5f, vh * 0.5f, vw, vh, MC, Bone);
            hud.vessel = hv;

            // the old row of gourds stays as an unused, hidden template so older scenes keep loading
            hud.gourdFull = Spr("hud_gourd"); hud.gourdEmpty = Spr("hud_gourd_empty");
            hud.gourdTemplate = Img("Gourd", cl, "hud_gourd", 0, 0, 42, 60, MC, Color.white);
            hud.gourdTemplate.gameObject.SetActive(false);

            // talisman slips under the bar (Hollow Knight's geo row)
            hud.talismanFull = Spr("hud_ofuda"); hud.talismanEmpty = Spr("hud_ofuda_spent");
            const float th = 84, ty = vy + vh * 0.5f - th; // bottom on the gourd base line
            hud.talismanTemplate = Img("Talisman", cl, "hud_ofuda", bx + 26, ty, 42, th, TL, Bone); // same gap from the lower bulb as the bar has from the upper one
            hud.talismanStep = new Vector2(53, 0); hud.talismanFan = 0f;
            hud.ultGap = G;
            // no slot names: the HUD stays pictures only
            hud.slots = null;
            hud.souls = Txt("Souls", cl, "", 72, 300, 30, 0xfff2d0, true, TL);
            hud.souls.gameObject.SetActive(false);

            // ultimate emblem under the gourd's right side: a cooldown ring and its key
            // placed at the end of the talisman row every frame by the HUD (Hud.ultGap)
            var ult = Node("Ultimate", cl, bx + 200, ty + th * 0.5f, 84, 84, MC);
            hud.ultRing = Img("Ring", ult, "ui_ring", 36, 36, 84, 84, MC, Bone);
            hud.ultRing.type = Image.Type.Filled; hud.ultRing.fillMethod = Image.FillMethod.Radial360;
            hud.ultRing.fillOrigin = (int)Image.Origin360.Top; hud.ultRing.fillClockwise = true;
            hud.ultIcon = Img("Emblem", ult, "ability_ult_white", 36, 36, 60, 60, MC, Color.white);
            hud.ultIcon.preserveAspect = true;
            hud.ultKey = null;
            hud.ultIcon.gameObject.SetActive(false);
            ult.gameObject.SetActive(false);
        }

        // ---------------------------------------------------------------- top right
        static void BuildKnightTopRight(Hud hud, RectTransform rt)
        {
            var tr = rt.Find("TopRight") as RectTransform ?? Group("TopRight", rt, TR);
            var old = tr.Find("Coins");
            if (old) Object.DestroyImmediate(old.gameObject);
            var coinsRoot = Node("Coins", tr, 0, 0, W, H, TL);
            coinsRoot.anchorMin = coinsRoot.anchorMax = TL;
            var cg = coinsRoot.gameObject.AddComponent<CanvasGroup>();
            cg.interactable = false; cg.blocksRaycasts = false;
            var hc = coinsRoot.gameObject.AddComponent<HudCoins>();
            // mirrors the top-left cluster: the count's right edge on the screen margin, level with the health bar
            const float M = 84, row = 104;
            Img("Wash", coinsRoot, "hud_blot", W - M - 70, row + 6, 400, 190, MC, new Color(1, 1, 1, 0.26f));
            var coin = Img("Coin", coinsRoot, "hud_coin", W - M - 140, row, 50, 50, MC, Bone);
            coin.preserveAspect = true;
            hc.coin = coin.rectTransform;
            hc.count = Txt("Count", coinsRoot, "0", W - M, row, 44, 0xf3efe8, true, new Vector2(1, 0.5f), TextAlignmentOptions.Right, stroke: 7, strokeColor: 0x0c0a0a);
            hc.gain = Txt("Gain", coinsRoot, "+0", W - M, row + 50, 30, 0xf3efe8, true, new Vector2(1, 0.5f), TextAlignmentOptions.Right, stroke: 6, strokeColor: 0x0c0a0a);
            hud.coins = hc;
            // the mode label and the controls list move down out of the counter's way
            if (hud.modeLabel) hud.modeLabel.rectTransform.anchoredPosition = new Vector2(hud.modeLabel.rectTransform.anchoredPosition.x, -170);
            if (hud.legend) hud.legend.rectTransform.anchoredPosition = new Vector2(hud.legend.rectTransform.anchoredPosition.x, -218);
        }

        // ---------------------------------------------------------------- interact prompt
        static InteractPrompt BuildPrompt(RectTransform rt)
        {
            var old = rt.Find("Prompt");
            if (old) Object.DestroyImmediate(old.gameObject);
            var host = Stretch("Prompt", rt);
            var ip = host.gameObject.AddComponent<InteractPrompt>();
            var root = Node("Root", host, 0, 0, 10, 10, MC);
            root.anchorMin = root.anchorMax = new Vector2(0.5f, 0.5f);
            ip.root = root;
            ip.group = root.gameObject.AddComponent<CanvasGroup>();
            ip.group.interactable = false; ip.group.blocksRaycasts = false;
            // a faint wash so it reads over any background
            ip.wash = Img("Wash", root, "hud_blot", 5, 5, 460, 150, MC, new Color(1, 1, 1, 0.66f));
            ip.keycap = Img("Keycap", root, "ui_keycap", -60, 5, 78, 78, MC, Color.white);
            ip.key = Txt("Key", ip.keycap.transform, "F", 39, 39, 40, 0xf6eedf, true, MC, stroke: 4, strokeColor: 0x0c0a0a);
            ip.verb = Txt("Verb", root, "조사", 0, 5, 40, 0xf6eedf, true, ML, stroke: 7, strokeColor: 0x0c0a0a);
            ip.underline = Img("Underline", root, "hud_bar", 0, 46, 220, 10, ML, new Color(0.76f, 0.07f, 0.1f, 0.9f));
            Fill(ip.underline);
            ip.glowMaterial = ShaderMaterial("sprite_glow", "Game/SpriteGlow");
            ip.group.alpha = 0;
            root.gameObject.SetActive(false);
            return ip;
        }

        // ---------------------------------------------------------------- item card
        static ItemCard BuildItemCard(RectTransform rt)
        {
            var old = rt.Find("Item Card");
            if (old) Object.DestroyImmediate(old.gameObject);
            var host = Group("Item Card", rt, TL);
            var ic = host.gameObject.AddComponent<ItemCard>();
            // the lower quarter of the screen, mostly over the ground under the player
            var card = Node("Card", host, W * 0.5f, 1110, 900, 360, MC);
            ic.root = card;
            ic.group = card.gameObject.AddComponent<CanvasGroup>();
            ic.group.interactable = false; ic.group.blocksRaycasts = false;
            Img("Wash", card, "hud_blot", 450, 190, 1250, 480, MC, new Color(1, 1, 1, 0.82f));
            ic.iconGlow = Img("Glow", card, "ui_glow", 450, 70, 260, 260, MC, new Color(1f, 0.95f, 0.85f, 0.35f));
            ic.icon = Img("Icon", card, "hud_coin", 450, 70, 130, 130, MC, Color.white);
            ic.icon.preserveAspect = true;
            ic.title = Txt("Name", card, "", 450, 178, 52, 0xf3efe8, true, MC, stroke: 7, strokeColor: 0x0c0a0a);
            ic.divider = Img("Line", card, "hud_bar", 450, 220, 420, 8, MC, new Color(0.76f, 0.07f, 0.1f, 0.85f));
            ic.divider.type = Image.Type.Filled; ic.divider.fillMethod = Image.FillMethod.Horizontal; ic.divider.fillOrigin = 0;
            ic.desc = Txt("Desc", card, "", 450, 246, 32, 0xd9d0c2, true, TC, TextAlignmentOptions.Top, stroke: 6, strokeColor: 0x0c0a0a, width: 900, lineSpacingPx: 8, height: 110);
            card.gameObject.SetActive(false);
            return ic;
        }

        // ---------------------------------------------------------------- cinema bars
        static Letterbox BuildLetterbox(RectTransform rt)
        {
            var old = rt.Find("Letterbox");
            if (old) Object.DestroyImmediate(old.gameObject);
            var host = Stretch("Letterbox", rt);
            var lb = host.gameObject.AddComponent<Letterbox>();
            lb.height = 150f;
            RectTransform Band(string name, bool isTop)
            {
                var b = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
                b.SetParent(host, false);
                b.anchorMin = new Vector2(0, isTop ? 1 : 0); b.anchorMax = new Vector2(1, isTop ? 1 : 0);
                b.pivot = new Vector2(0.5f, isTop ? 1 : 0);
                // the band picture is 160 px with the ragged edge in its last 40: draw it a bit taller than the bar
                b.sizeDelta = new Vector2(0, lb.height * 1.36f);
                var img = b.gameObject.AddComponent<Image>();
                img.sprite = Spr("ui_letterbox"); img.type = Image.Type.Simple; img.raycastTarget = false;
                img.color = Color.white;
                if (!isTop)
                {
                    // turned upside down about its top-centre pivot: it then rises from the bottom edge, ink edge up
                    b.pivot = new Vector2(0.5f, 1);
                    b.localEulerAngles = new Vector3(0, 0, 180);
                    b.anchoredPosition = Vector2.zero;
                }
                b.gameObject.SetActive(false);
                return b;
            }
            lb.top = Band("Top", true);
            lb.bottom = Band("Bottom", false);
            // boss name over the lower bar
            var tg = Group("Title", host, TL);
            lb.subtitle = Txt("Sub", tg, "수문장", W * 0.5f, 1166, 36, 0xd0242e, true, MC, stroke: 6, strokeColor: 0x0c0a0a);
            lb.title = Txt("Name", tg, "", W * 0.5f, 1240, 76, 0xf3efe8, true, MC, stroke: 8, strokeColor: 0x0c0a0a);
            lb.titleLine = Img("Line", tg, "hud_bar", W * 0.5f, 1300, 720, 14, MC, new Color(0.76f, 0.07f, 0.1f, 0f));
            lb.titleLine.type = Image.Type.Filled; lb.titleLine.fillMethod = Image.FillMethod.Horizontal;
            lb.title.enabled = false; lb.subtitle.enabled = false; lb.titleLine.enabled = false;
            return lb;
        }

        // ---------------------------------------------------------------- 능력 획득 card
        static AbilityScreen BuildAbility(RectTransform rt)
        {
            var old = rt.Find("Ability");
            if (old) Object.DestroyImmediate(old.gameObject);
            var host = Stretch("Ability", rt);
            var ab = host.gameObject.AddComponent<AbilityScreen>();
            var panel = Group("Panel", host, TL);
            ab.panel = panel.gameObject;
            ab.dim = Img("Dim", panel, "white", 0, 0, 0, 0, TL, new Color(0.02f, 0.02f, 0.03f, 0f));
            StretchFill(ab.dim.rectTransform);
            ab.inkEdge = Img("Ink Edge", panel, "pause_bleed", 0, 0, 0, 0, TL, new Color(0.02f, 0.02f, 0.025f, 0.95f));
            StretchFill(ab.inkEdge.rectTransform);
            ab.inkEdge.material = InkRevealMaterial();
            var shake = Group("Card", panel, TL);
            ab.shakeRoot = shake;
            const float cx = W * 0.5f;
            ab.caption = Txt("Caption", shake, "능력 획득", cx, 250, 50, 0xd0242e, true, MC, stroke: 6, strokeColor: 0x0c0a0a);
            ab.glow = Img("Glow", shake, "ui_glow", cx, 540, 820, 820, MC, new Color(1f, 0.93f, 0.8f, 0f));
            ab.emblem = Img("Emblem", shake, "ability_dash_white", cx, 540, 520, 520, MC, Color.white);
            ab.emblem.preserveAspect = true;
            var inkMat = ShaderMaterial("ability_ink", "Game/UIInkReveal");
            if (inkMat) { inkMat.SetColor("_Color", Color.white); inkMat.SetFloat("_Soft", 0.18f); EditorUtility.SetDirty(inkMat); }
            ab.emblem.material = inkMat;
            ab.title = Txt("Title", shake, "질주", cx, 860, 118, 0xfbf5ea, true, MC, stroke: 9, strokeColor: 0x0c0a0a);
            ab.divider = Img("Divider", shake, "ui_divider", cx, 950, 1100, 58, MC, Color.white);
            ab.divider.type = Image.Type.Filled; ab.divider.fillMethod = Image.FillMethod.Horizontal;
            ab.divider.fillOrigin = (int)Image.OriginHorizontal.Left;
            ab.keyLine = Txt("Key Line", shake, "", cx, 1030, 48, 0xf3ece2, true, MC, stroke: 7, strokeColor: 0x0c0a0a);
            ab.desc = Txt("Desc", shake, "", cx, 1090, 36, 0xd9d0c2, true, TC, TextAlignmentOptions.Top, stroke: 6, strokeColor: 0x0c0a0a, width: 1300, lineSpacingPx: 12, height: 140);
            ab.footer = Txt("Footer", shake, "[확인] 계속", cx, 1300, 32, 0xbdb3a4, true, MC, stroke: 5, strokeColor: 0x0c0a0a);
            ab.flash = Img("Flash", panel, "white", 0, 0, 0, 0, TL, new Color(1f, 0.97f, 0.9f, 0f));
            StretchFill(ab.flash.rectTransform);
            // emblems per ability
            foreach (var e in ab.entries)
                e.emblem = Spr(e.ability == AbilityScreen.Ability.Dash ? "ability_dash_white" : "ability_ult_white");
            panel.gameObject.SetActive(false);
            return ab;
        }
    }
}
#endif
