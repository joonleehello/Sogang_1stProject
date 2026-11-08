#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;
using TMPro;
using Game.Core;
using Game.Combat;
using Game.Enemies;
using Game.Player;
using Game.Stages;

namespace Game.EditorTools
{
    /// <summary>
    /// Tools/Game/Build Stage Scenes: (re)creates Stage1, Stage2, Stage3, Shrine, Boss and Duel in
    /// Assets/Scenes from the prototype's stage builders (campaign.ts) and adds them to Build
    /// Settings after Title. Overwrites the scenes each run, so hand edits to these scenes are lost:
    /// once a stage is laid out by hand, stop rebuilding it (or change the table below).
    /// The tables keep the prototype's tile coordinates: x right, y DOWN from the level top, 1 tile 0.4u.
    /// Unity position = (x * 0.4, -y * 0.4).
    /// </summary>
    public static class StageBuilder
    {
        const string Root = "Assets", SceneDir = Root + "/Scenes", TilePath = Root + "/Data/Tiles/Ground.asset";
        const float T = StageInfo.Tile;
        const EnemyKind Sw = EnemyKind.Swordsman, Th = EnemyKind.Thrower;

        // ================================================================ stage tables (prototype stage builders)

        // Stage 1, 황금빛 대숲. Three tiers: the top ledge (start, shortcut, final arena),
        // the bamboo scaffold in between, and the forest floor (arena B, oath duel).
        static Def Stage1()
        {
            var d = new Def("s1", "Stage1", "一. 황금빛 대숲", "검을 든 암살자들이 길을 막고 있습니다", theme: 0, w: 150, h: 46, sx: 3, sy: 10) { secrets = 2, exit = 148 };
            // ---- terrain                     prototype stage1()
            d.Solid(0, 10, 34, 3);              // start ledge
            d.Solid(0, 13, 31, 21);             // cliff under the start ledge
            d.Solid(0, 34, 1, 8);               // cave back wall
            d.Solid(52, 10, 36, 3);             // top tier past the gap
            d.Solid(98, 10, 52, 3);             // top tier, final arena
            d.Plat(88, 10, 10);                 // plank over the shaft mouth
            d.Solid(0, 42, 150, 4);             // forest floor
            d.Solid(149, 13, 1, 29);            // right wall
            d.Solid(60, 13, 4, 3); d.Solid(75, 13, 3, 4); d.Solid(110, 13, 3, 3); d.Solid(126, 13, 2, 5); d.Solid(138, 13, 3, 2); // stalactites
            d.Plat(35, 18, 6); d.Plat(44, 22, 6); d.Plat(36, 27, 6); d.Plat(45, 32, 6); d.Plat(37, 37, 6); // scaffold
            d.Plat(58, 38.5f, 5); d.Plat(72, 38.5f, 5);
            // shaft steps 3.2 tiles apart: a held jump rises ~1.7u, so a slightly short press still makes it
            d.Plat(89, 38.8f, 4); d.Plat(94, 35.6f, 4); d.Plat(89, 32.4f, 4); d.Plat(94, 29.2f, 4); d.Plat(89, 26f, 4);
            d.Plat(94, 22.8f, 4); d.Plat(89, 19.6f, 4); d.Plat(94, 16.4f, 4); d.Plat(89, 13.2f, 4);
            d.Plat(99, 22, 6);                  // thrower ledge beside the shaft
            d.Plat(64, 6.5f, 4); d.Plat(55, 3, 6); // canopy route
            d.Block("thicket", 30, 34, 1, 8);
            d.Bridge("bridge", 34, 10, 18);     // switched on by the felling bamboo
            d.Block("gate", 147, 4, 1, 6);
            // ---- content
            d.Arena("A", B(8, 0, 3, 10.5f), min: 1, max: 33.5f, floor: 10, waves: "swordsman");
            d.Arena("B", B(56, 30, 4, 12.5f), min: 53, max: 86.5f, floor: 42, waves: "swordsman swordsman", reveal: "sealB");
            d.Arena("D", B(108, 0, 3, 10.5f), min: 104.5f, max: 146.5f, floor: 10, waves: "swordsman thrower | swordsman", opensGate: true);
            d.Check(87, 42); d.Check(102.5f, 10);
            d.Pick("bundle1", PickupKind.Bundle, 47, 22);
            d.Pick("sealCave", PickupKind.Seal, 8, 42, "perfectTwo");
            d.Pick("shard1", PickupKind.Shard, 57, 3);
            d.Pick("scroll1", PickupKind.Scroll, 59.5f, 3);
            d.Pick("sealB", PickupKind.Seal, 70, 42, "longSeal", hidden: true);
            d.Jar(20, 42, 100); d.Jar(61, 10, 60); d.Jar(141, 42, 50); d.Jar(39, 37, 30);
            d.Cover("cave", B(1, 34, 29, 8), CoverStyle.Rock);
            d.Cover("canopy", B(53, 0, 17, 7.2f), CoverStyle.Leaf);
            d.Thicket("thicket");
            d.Foe(Sw, 72, 10); d.Foe(Th, 83, 10); d.Foe(Th, 102, 22);
            d.Bamboo(52.6f, 10, 19.2f, "bridge");
            d.Oath(Sw, 132, 42, B(104, 30, 44, 12.5f), min: 99, max: 148.5f, reward: "thirdCut", souls: 150);
            d.Gate("gate");
            return d;
        }

        // Stage 2 and 3 are placeholders: enough geometry to play the loop through.
        static Def Stage2()
        {
            var d = new Def("s2", "Stage2", "二. 해 질 녘 돌계단", "간이판입니다. 정식 맵은 아직 없고, 흐름 확인용입니다", theme: 1, w: 110, h: 22, sx: 3, sy: 17) { secrets = 1 };
            d.Solid(0, 17, 28, 5); d.Solid(28, 15, 4, 7); d.Solid(32, 13, 30, 9); d.Solid(62, 15, 48, 7);
            d.Plat(74, 11.5f, 4); d.Plat(80, 8, 6);
            d.Arena("A", B(36, 5, 3, 8.5f), min: 32.3f, max: 61.7f, floor: 13, waves: "monk");
            d.Arena("B", B(66, 7, 3, 8.5f), min: 62.5f, max: 106, floor: 15, waves: "swordsman thrower | monk swordsman");
            d.Check(29.5f, 15);
            d.Pick("fire", PickupKind.Special, 22, 17, "fire");
            d.Pick("sealS2", PickupKind.Seal, 82, 8, "chain");
            d.Jar(85, 8, 120); d.Jar(12, 17, 40);
            d.Cover("ledge", B(78, 3, 12, 5.6f), CoverStyle.Leaf);
            return d;
        }

        static Def Stage3()
        {
            var d = new Def("s3", "Stage3", "三. 밤의 신사", "간이판입니다. 정식 맵은 아직 없고, 흐름 확인용입니다", theme: 2, w: 110, h: 22, sx: 10, sy: 15) { secrets = 1 };
            d.Solid(0, 15, 110, 7); d.Solid(0, 8, 7, 3);
            d.Plat(40, 11.5f, 5); d.Plat(52, 11.5f, 5); d.Plat(72, 11.5f, 6); d.Plat(86, 11.5f, 6);
            d.Block("thicket3", 6, 11, 1, 4);
            d.Arena("A", B(30, 5, 3, 10.5f), min: 26, max: 58, floor: 15, waves: "leaper swordsman");
            d.Arena("B", B(68, 5, 3, 10.5f), min: 64, max: 104, floor: 15, waves: "monk thrower | leaper swordsman swordsman");
            d.Check(62, 15);
            d.Pick("bind", PickupKind.Special, 16, 15, "bind");
            d.Pick("sealS3", PickupKind.Seal, 2.5f, 15, "bloodPrice");
            d.Pick("scroll3", PickupKind.Scroll, 4.5f, 15);
            d.Cover("nook", B(0, 11, 6, 4), CoverStyle.Rock);
            d.Thicket("thicket3");
            return d;
        }

        // Training ground in front of the inn (기획: 다이얼로그와 온보딩 기획 5-2), before stage 1. Flat
        // ground: the inn greybox at the start, a log to jump at 14, the straw dummy and the sparring
        // partner placed by TutorialDirector, and a gate that opens when the training is done.
        static Def Tutorial()
        {
            var d = new Def("tutorial", "Tutorial", "수련터", "주막 앞 수련터", theme: 0.3f, w: 72, h: 18, sx: 4, sy: 15) { exit = 69, tutorial = true };
            d.Solid(0, 15, 72, 3);              // ground
            d.Solid(14, 13, 2, 2);              // the log (0.8u: needs a jump)
            d.Block("gate", 66, 9, 1, 6);
            d.Gate("gate");
            d.Prop("주막", 2.5f, 15, 2.6f, 2.1f);
            d.Prop("통나무", 15, 15, 0.8f, 0.8f, solid: true);
            return d;
        }

        // One scene for all three shrines; theme and subtitle come from the flow at runtime.
        static Def Shrine()
        {
            var d = new Def("shrine1", "Shrine", "사당", "다음은 二. 해 질 녘 돌계단입니다", theme: 0.55f, w: 48, h: 18, sx: 3, sy: 15) { kind = StageKind.Shrine, exit = 46.5f };
            d.Solid(0, 15, 48, 3);
            d.ShrineAt(24, 15);
            return d;
        }

        static Def Boss()
        {
            var d = new Def("boss", "Boss", "朧", "안개 장수 오보로", theme: 2, w: 38, h: 18, sx: 3, sy: 15) { kind = StageKind.Boss, exit = 1e9f };
            d.Solid(0, 15, 38, 3);
            d.Arena("boss", B(6, 0, 2, 16), min: 0.5f, max: 37.5f, floor: 15, waves: "", boss: true);
            return d;
        }

        // Duel practice: prototype Level.flat(0, 2000), floor at GROUND_Y 600 px (tile 15), not drawn.
        static Def Duel()
        {
            var d = new Def(null, "Duel", "결투 연습", "", theme: 0, w: 50, h: 18, sx: 17.5f, sy: 15) { duel = true };
            d.Solid(-50, 15, 150, 5);
            return d;
        }

        // ================================================================ menu
        [MenuItem("Tools/Game/Build Stage Scenes", priority = 20)]
        public static void BuildAll()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var oldLookup = StageArt.Lookup;
            StageArt.Lookup = Spr;
            try
            {
                EnsureFolder(SceneDir);
                // reload the tile for every scene: opening a new scene unloads the previous reference
                foreach (var d in new[] { Stage1(), Stage2(), Stage3(), Shrine(), Boss(), Duel() }) Build(d, GroundTile());
                UpdateBuildSettings();
                AssetDatabase.SaveAssets();
                EditorSceneManager.OpenScene($"{SceneDir}/Stage1.unity", OpenSceneMode.Single);
                Debug.Log("[Game] stage scenes built");
            }
            finally
            {
                StageArt.Lookup = oldLookup;
                World.Reset();
            }
        }

        /// <summary>
        /// Tools/Game/Build Tutorial Scene: (re)creates only Assets/Scenes/Tutorial.unity and puts it in
        /// Build Settings after Title. Leaves the other stage scenes alone (stages 2 and 3 are hand-made now).
        /// </summary>
        [MenuItem("Tools/Game/Build Tutorial Scene", priority = 21)]
        public static void BuildTutorial()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string prev = SceneManager.GetActiveScene().path;
            var oldLookup = StageArt.Lookup;
            StageArt.Lookup = Spr;
            try
            {
                EnsureFolder(SceneDir);
                Build(Tutorial(), GroundTile());
                UpdateBuildSettings();
                AssetDatabase.SaveAssets();
                Debug.Log("[Game] tutorial scene built");
            }
            finally
            {
                StageArt.Lookup = oldLookup;
                World.Reset();
            }
            if (!string.IsNullOrEmpty(prev) && File.Exists(prev)) EditorSceneManager.OpenScene(prev, OpenSceneMode.Single);
        }

        // ================================================================ scene assembly
        static void Build(Def d, Tile tile)
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            World.Reset();
            new GameObject("GameLoop").AddComponent<GameLoop>();
            MakeCamera(d);
            CombatDirector.EnsureSceneSystems(); // Fx, FxTop, WorldUi, overlay, projectiles, director
            World.Reset();
            MakePlayer(d);
            var par = MakeParallax(d);
            var blocks = MakeLevel(d, tile);

            if (d.duel)
            {
                var duel = new GameObject("Duel").AddComponent<DuelDirector>();
                duel.parallax = par;
                duel.minX = 0; duel.maxX = d.w * T; duel.floorY = -15 * T; duel.levelBottom = -d.h * T;
                duel.playerX = d.sx * T;
            }
            else MakeStage(d, par, blocks);

            var hud = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Prefabs/HUD.prefab");
            if (hud) PrefabUtility.InstantiatePrefab(hud, scene);
            else Debug.LogWarning("[Game] Prefabs/HUD.prefab not found; run Tools/Game/Build UI Prefabs, then rebuild the stages.");

            EditorSceneManager.SaveScene(scene, $"{SceneDir}/{d.scene}.unity");
        }

        static void MakeCamera(Def d)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(d.sx * T, -d.sy * T + 1.44f, -10);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = 3.6f;
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Palette.Ink;
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 100f;
            go.AddComponent<AudioListener>();
            var urp = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urp != null && !go.GetComponent(urp)) go.AddComponent(urp);
            var rig = go.AddComponent<CameraRig>();
            go.AddComponent<Game.Rendering.PhaserBloom>(); // the prototype's camera bloom, addBloom(0xffffff, 1, 1, 1, 0.18, 4)
            rig.levelTop = 0; rig.levelBottom = -d.h * T;
        }

        static void MakePlayer(Def d)
        {
            var go = new GameObject("Player");
            go.layer = LayerMask.NameToLayer("Player");
            go.transform.position = new Vector3(d.sx * T, -d.sy * T, 0);
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<BoxCollider2D>();
            var m = go.AddComponent<CharacterMotor2D>();
            m.width = 0.44f; m.height = 1.12f; m.ApplySize();
            m.groundMask = LayerMask.GetMask("Ground"); m.oneWayMask = LayerMask.GetMask("OneWay");
            var sgo = new GameObject("Sprite");
            sgo.layer = go.layer;
            sgo.transform.SetParent(go.transform, false);
            var ss = sgo.AddComponent<SilhouetteSprite>();
            ss.sheet = AssetDatabase.LoadAssetAtPath<CharacterSheet>(Root + "/Resources/Characters/ronin.asset");
            if (!ss.sheet) Debug.LogWarning("[Game] Resources/Characters/ronin.asset not found; run Tools/Game/Build All Assets.");
            ss.height = 1.32f;
            sgo.transform.localScale = Vector3.one * ss.height;
            go.AddComponent<PlayerController>();
        }

        // prototype parallax.ts: tile sprite y and height (px / 100) and scroll factors
        static Parallax MakeParallax(Def d) => BuildParallax(d.theme, d.duel);

        /// <summary>The background layers; <paramref name="flat"/> is the flat duel and title look (painted ground strip, strong near bamboo).</summary>
        internal static Parallax BuildParallax(float theme, bool flat)
        {
            var par = new GameObject("Parallax").AddComponent<Parallax>();
            par.theme = theme; par.light = !flat; par.levelTop = 0;
            Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>($"{Root}/Resources/{name}.mat");
            void L(Parallax.Kind k, string file, string layer, int order, float factor, float bottom, float drift, float height, string mat = null)
            {
                var go = new GameObject(k.ToString());
                go.transform.SetParent(par.transform, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Art/Backgrounds/{file}.png");
                if (!r.sprite) Debug.LogWarning($"[Game] background {file}.png not found");
                r.drawMode = SpriteDrawMode.Tiled; r.tileMode = SpriteTileMode.Continuous;
                r.sortingLayerName = layer; r.sortingOrder = order;
                if (mat != null) r.sharedMaterial = Mat(mat);
                par.layers.Add(new Parallax.Layer { kind = k, renderer = r, factor = factor, bottom = bottom, drift = drift, height = height });
            }
            // prototype depths: sky 0, far 10, sun 11, fog 12, shafts 13, mid 20, sun 21, fog 22, motes 30, ground 35, near 80, front motes 85
            L(Parallax.Kind.SkyDay, "bg_sky_day", "Sky", 0, 0.04f, -0.2f, 0f, 7.6f);
            L(Parallax.Kind.SkyNight, "bg_sky_night", "Sky", 1, 0.04f, -0.2f, 0f, 7.6f);
            L(Parallax.Kind.Far, "bg_layer1_far", "Far", 0, 0.16f, 0.8f, 0.05f, 6.4f, "SpriteGradient");
            L(Parallax.Kind.SunFar, "bg_fx_sunglow", "Far", 1, 0, 0, 0, 0, "SpriteAdditive");
            L(Parallax.Kind.FogFar, "bg_fx_fog", "Far", 2, 0, 0, 0, 0);
            L(Parallax.Kind.Shafts, "bg_fx_shafts", "Far", 3, 0, 0, 0, 0, "SpriteAdditive");
            L(Parallax.Kind.Mid, "bg_layer2_mid", "Mid", 0, 0.42f, -0.2f, 0.11f, 7.8f, "SpriteGradient");
            L(Parallax.Kind.SunMid, "bg_fx_sunglow", "Mid", 1, 0, 0, 0, 0, "SpriteAdditive");
            L(Parallax.Kind.FogMid, "bg_fx_fog", "Mid", 2, 0, 0, 0, 0);
            // the painted ground strip only shows where the terrain is not drawn (the flat duel)
            // -0.29: the strip's solid top then meets the floor line (at -0.35 feet floated 0.06u above it)
            if (flat) L(Parallax.Kind.Ground, "bg_layer0_ground", "Mid", 10, 1f, -0.29f, 0f, 3f);
            L(Parallax.Kind.Near, "bg_layer3_foreground_bamboo", "Foreground", 0, 1.32f, -0.4f, 0f, 8.2f);
            ShapeBatch Motes(string n, string layer, int order)
            {
                var go = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer));
                go.transform.SetParent(par.transform, false);
                var b = go.AddComponent<ShapeBatch>();
                b.sortingLayer = layer; b.sortingOrder = order;
                return b;
            }
            par.motesBack = Motes("MotesBack", "Mid", 5);
            par.motesFront = Motes("MotesFront", "Foreground", 5);
            return par;
        }

        static Dictionary<string, SwitchBlock> MakeLevel(Def d, Tile tile)
        {
            var grid = new GameObject("Level").AddComponent<Grid>();
            grid.cellSize = new Vector3(T, T, 0);
            int ground = LayerMask.NameToLayer("Ground");

            var tgo = new GameObject("Ground") { layer = ground };
            tgo.transform.SetParent(grid.transform, false);
            var tm = tgo.AddComponent<Tilemap>();
            tm.tileAnchor = new Vector3(0.5f, 0f, 0f); // tile_ground pivots at its bottom centre
            var tr = tgo.AddComponent<TilemapRenderer>();
            tr.sortingLayerName = "Terrain"; tr.sortingOrder = 0;
            tr.enabled = !d.duel; // the flat duel shows the painted ground strip instead
            var rb = tgo.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Static;
            var tc = tgo.AddComponent<TilemapCollider2D>();
            tc.compositeOperation = Collider2D.CompositeOperation.Merge;
            var cc = tgo.AddComponent<CompositeCollider2D>();
            cc.geometryType = CompositeCollider2D.GeometryType.Polygons; // OverlapPoint must see inside solids
            foreach (var s in d.solids)
            {
                int x0 = Mathf.RoundToInt(s.x), x1 = Mathf.RoundToInt(s.x + s.w), y0 = Mathf.RoundToInt(s.y), y1 = Mathf.RoundToInt(s.y + s.h);
                // prototype row y (y down) is cell -(y + 1)
                for (int cx = x0; cx < x1; cx++)
                    for (int ty = y0; ty < y1; ty++)
                        tm.SetTile(new Vector3Int(cx, -(ty + 1), 0), tile);
            }
            tm.CompressBounds();

            var platRoot = new GameObject("Platforms").transform;
            platRoot.SetParent(grid.transform, false);
            foreach (var p in d.plats)
            {
                var go = new GameObject($"Plat {p.x},{p.y}");
                go.transform.SetParent(platRoot, false);
                go.transform.position = new Vector3((p.x + p.w / 2) * T, -p.y * T, 0);
                var op = go.AddComponent<OneWayPlatform>();
                op.width = p.w * T;
                op.Configure();
            }

            var blocks = new Dictionary<string, SwitchBlock>();
            var blockRoot = new GameObject("Blocks").transform;
            blockRoot.SetParent(grid.transform, false);
            foreach (var b in d.blocks)
            {
                var go = new GameObject("Block " + b.id);
                go.transform.SetParent(blockRoot, false);
                var sb = go.AddComponent<SwitchBlock>();
                sb.id = b.id; sb.on = b.on; sb.oneWay = b.oneWay;
                if (b.oneWay)
                {
                    sb.size = new Vector2(b.w * T, OneWayPlatform.Thickness);
                    go.transform.position = new Vector3((b.x + b.w / 2) * T, -b.y * T - OneWayPlatform.Thickness / 2, 0);
                }
                else
                {
                    sb.size = new Vector2(b.w * T, b.h * T);
                    go.transform.position = new Vector3((b.x + b.w / 2) * T, -(b.y + b.h / 2) * T, 0);
                }
                sb.Configure();
                blocks[b.id] = sb;
            }
            return blocks;
        }

        static void MakeStage(Def d, Parallax par, Dictionary<string, SwitchBlock> blocks)
        {
            var root = new GameObject("Stage");
            var info = root.AddComponent<StageInfo>();
            info.id = d.id; info.title = d.title; info.subtitle = d.sub; info.theme = d.theme; info.kind = d.kind;
            info.secrets = d.secrets; info.widthTiles = d.w; info.heightTiles = d.h;
            info.exitX = (d.exit ?? d.w - 3.5f) * T; // prototype default exit: level width - 140 px
            var start = Child(root.transform, "Start", d.sx, d.sy);
            info.start = start;
            var dir = root.AddComponent<CampaignDirector>();
            dir.info = info; dir.parallax = par;

            Transform Group(string n) { var t = new GameObject(n).transform; t.SetParent(root.transform, false); return t; }

            // pickups first: arenas reveal them
            var pickups = new Dictionary<string, Pickup>();
            var gp = Group("Pickups");
            foreach (var p in d.picks)
            {
                var pk = Child(gp, "Pickup " + p.id, p.x, p.y).gameObject.AddComponent<Pickup>();
                pk.id = p.id; pk.kind = p.kind; pk.refId = p.refId; pk.hidden = p.hidden;
                pk.Rebuild();
                pickups[p.id] = pk;
            }

            var ga = Group("Arenas");
            foreach (var a in d.arenas)
            {
                var z = new GameObject("Arena " + a.id).AddComponent<ArenaZone>();
                z.transform.SetParent(ga, false);
                z.WorldBox = a.trig.InWorld;
                z.id = a.id; z.min = a.min * T; z.max = a.max * T; z.floor = -a.floor * T;
                z.boss = a.boss; z.opensGate = a.opensGate;
                z.waves = ParseWaves(a.waves);
                if (a.reveal != null && pickups.TryGetValue(a.reveal, out var pk)) z.revealOnDone.Add(pk);
            }

            var gc = Group("Checkpoints");
            int ci = 0;
            foreach (var c in d.checks)
            {
                var cp = Child(gc, "Checkpoint " + ++ci, c.x, c.y).gameObject.AddComponent<Checkpoint>();
                cp.Rebuild();
                GreyboxShrine(cp.transform, false);
            }
            if (d.shrine.HasValue)
            {
                var sp = Child(root.transform, "Big Shrine", d.shrine.Value.x, d.shrine.Value.y).gameObject.AddComponent<ShrineSpot>();
                GreyboxShrine(sp.transform, true);
            }

            var gj = Group("Jars");
            foreach (var j in d.jars)
            {
                var jar = Child(gj, $"Jar {j.souls}", j.x, j.y).gameObject.AddComponent<Jar>();
                jar.souls = j.souls;
                jar.Rebuild();
            }

            var gv = Group("Secret Covers");
            foreach (var c in d.covers)
            {
                var sc = new GameObject("Cover " + c.id).AddComponent<SecretCover>();
                sc.transform.SetParent(gv, false);
                sc.WorldBox = c.box.InWorld;
                sc.secretId = c.id; sc.style = c.style; sc.secret = true;
                sc.Rebuild();
            }

            foreach (var id in d.thickets)
            {
                if (!blocks.TryGetValue(id, out var b)) { Debug.LogWarning("[Game] thicket block missing: " + id); continue; }
                var t = b.gameObject.AddComponent<Thicket>();
                t.hp = 3;
                t.Rebuild();
            }

            if (d.gate != null && blocks.TryGetValue(d.gate, out var gb))
            {
                var go = new GameObject("Exit Gate");
                go.transform.SetParent(root.transform, false);
                var bb = gb.WorldBox;
                go.transform.position = new Vector3(bb.Center.x, bb.yMin, 0);
                var eg = go.AddComponent<ExitGate>();
                eg.block = gb;
                eg.Rebuild();
                info.gate = eg;
            }

            if (d.bamboo != null)
            {
                var bamboo = Child(root.transform, "Felling Bamboo", d.bamboo.x, d.bamboo.y).gameObject.AddComponent<FellingBamboo>();
                bamboo.length = d.bamboo.len * T;
                blocks.TryGetValue(d.bamboo.bridge, out bamboo.bridge);
                bamboo.Rebuild();
            }

            // greybox props with their names on them, until the art lands
            if (d.props.Count > 0)
            {
                var gpr = Group("Props");
                foreach (var pr in d.props)
                    GreyboxProp(Child(gpr, "Prop " + pr.name, pr.x, pr.y), pr.name, pr.w, pr.h, pr.solid);
            }

            if (d.tutorial)
            {
                var tut = root.AddComponent<Game.Story.TutorialDirector>();
                tut.gate = info.gate;
                tut.moveGoalX = 18 * T;
                tut.dummyX = 31 * T;
                tut.partnerX = 43 * T;
            }

            var gf = Group("Placed Enemies");
            foreach (var f in d.foes)
            {
                var pe = Child(gf, $"{f.kind} {f.x},{f.y}", f.x, f.y).gameObject.AddComponent<PlacedEnemy>();
                pe.kind = f.kind; pe.facing = -1;
            }

            if (d.oath != null)
            {
                var o = d.oath;
                var od = new GameObject("Oath Duel").AddComponent<OathDuel>();
                od.transform.SetParent(root.transform, false);
                od.WorldBox = o.trig.InWorld;
                od.kind = o.kind; od.min = o.min * T; od.max = o.max * T; od.reward = o.reward; od.souls = o.souls;
                od.foeSpot = Child(od.transform, "Foe", o.x, o.y);
            }
        }

        /// <summary>
        /// Placeholder shrine until the new art: a small grey box with its name on it, about the player's
        /// height for the big shrine and smaller for a small one, bottom slightly below the feet. The old
        /// picture child is removed. The shrine field stays empty, so the stage theme does not tint the box.
        /// Public so open scenes can be patched without a full rebuild.
        /// </summary>
        public static void GreyboxShrine(Transform parent, bool big)
        {
            var old = parent.Find("Shrine");
            if (old) Object.DestroyImmediate(old.gameObject);
            float sink = 0.05f;
            float w = big ? 1.6f : 1.1f, h = big ? 1.3f : 0.8f;
            var box = StageArt.Child(parent, "Greybox", "white", "Terrain", -10);
            box.color = new Color(0.56f, 0.56f, 0.56f, 1f);
            var b = box.sprite ? box.sprite.bounds : new Bounds(Vector3.zero, Vector3.one);
            box.transform.localScale = new Vector3(w / b.size.x, h / b.size.y, 1);
            box.transform.localPosition = new Vector3(-b.center.x * w / b.size.x, -sink + h * 0.5f - b.center.y * h / b.size.y, 0);

            var lt = parent.Find("Label");
            if (lt) Object.DestroyImmediate(lt.gameObject);
            var go = new GameObject("Label", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = Resources.Load<TMP_FontAsset>("Fonts/Serif SDF");
            tmp.text = big ? "사당" : "작은 사당";
            tmp.fontSize = big ? 4f : 2f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = new Color(0.12f, 0.12f, 0.12f, 1f);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(w, h);
            tmp.rectTransform.anchoredPosition = new Vector2(0, -sink + h * 0.5f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sortingLayerName = "Terrain"; mr.sortingOrder = -9;
        }

        /// <summary>
        /// Grey box w x h (units) standing on <paramref name="parent"/>'s position, its name written on it.
        /// <paramref name="solid"/>: the box marks terrain that is already there (a log), so it is drawn a
        /// little darker and in front of the ground tiles.
        /// </summary>
        static void GreyboxProp(Transform parent, string name, float w, float h, bool solid)
        {
            var box = StageArt.Child(parent, "Greybox", "white", "Terrain", solid ? 2 : -10);
            box.color = solid ? new Color(0.42f, 0.4f, 0.37f, 1f) : new Color(0.56f, 0.56f, 0.56f, 1f);
            var b = box.sprite ? box.sprite.bounds : new Bounds(Vector3.zero, Vector3.one);
            box.transform.localScale = new Vector3(w / b.size.x, h / b.size.y, 1);
            box.transform.localPosition = new Vector3(-b.center.x * w / b.size.x, h * 0.5f - b.center.y * h / b.size.y, 0);
            var go = new GameObject("Label", typeof(RectTransform));
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.font = Resources.Load<TMP_FontAsset>("Fonts/Serif SDF");
            tmp.text = name;
            tmp.fontSize = Mathf.Clamp(h * 2.2f, 1.6f, 4f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = solid ? new Color(0.85f, 0.82f, 0.76f, 1f) : new Color(0.12f, 0.12f, 0.12f, 1f);
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.rectTransform.sizeDelta = new Vector2(w, h);
            tmp.rectTransform.anchoredPosition = new Vector2(0, h * 0.5f);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sortingLayerName = "Terrain"; mr.sortingOrder = solid ? 3 : -9;
        }

        static Transform Child(Transform parent, string name, float tx, float ty)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(tx * T, -ty * T, 0);
            return go.transform;
        }

        static List<Wave> ParseWaves(string s)
        {
            var list = new List<Wave>();
            if (string.IsNullOrWhiteSpace(s)) return list;
            foreach (var part in s.Split('|'))
            {
                var w = new Wave();
                foreach (var k in part.Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries))
                    w.kinds.Add((EnemyKind)System.Enum.Parse(typeof(EnemyKind), k, true));
                list.Add(w);
            }
            return list;
        }

        // ================================================================ assets and settings
        static Tile GroundTile()
        {
            var t = AssetDatabase.LoadAssetAtPath<Tile>(TilePath);
            if (!t)
            {
                EnsureFolder(Path.GetDirectoryName(TilePath).Replace('\\', '/'));
                t = ScriptableObject.CreateInstance<Tile>();
                AssetDatabase.CreateAsset(t, TilePath);
            }
            t.sprite = Spr("tile_ground");
            t.colliderType = Tile.ColliderType.Grid;
            t.color = Color.white;
            EditorUtility.SetDirty(t);
            return t;
        }

        static void UpdateBuildSettings()
        {
            var ours = StageFlow.BuildScenes.Select(n => $"{SceneDir}/{n}.unity").ToList();
            var list = new List<EditorBuildSettingsScene>();
            foreach (var path in ours)
            {
                if (File.Exists(path)) list.Add(new EditorBuildSettingsScene(path, true));
                else Debug.LogWarning($"[Game] {path} does not exist yet (Title comes from Tools/Game/Build UI Prefabs); not added to Build Settings.");
            }
            // keep any other scenes the team added, after ours
            foreach (var s in EditorBuildSettings.scenes) if (!ours.Contains(s.path)) list.Add(s);
            EditorBuildSettings.scenes = list.ToArray();
        }

        /// <summary>Sprite by id: the IconSet first, then the PNG in Art/Props, Icons, UI or Backgrounds.</summary>
        static Sprite Spr(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var s = IconSet.Sprite(id);
            if (s) return s;
            foreach (var f in new[] { "Props", "Icons", "UI", "Backgrounds" })
            {
                s = AssetDatabase.LoadAssetAtPath<Sprite>($"{Root}/Art/{f}/{id}.png");
                if (s) return s;
            }
            Debug.LogWarning($"[Game] sprite '{id}' not found (run Tools/Game/Build All Assets)");
            return null;
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        // ================================================================ table types
        /// <summary>Prototype B(x, y, w, h): a box in tiles, y down from the level top.</summary>
        static R B(float x, float y, float w, float h) => new() { x = x, y = y, w = w, h = h };

        struct R
        {
            public float x, y, w, h;
            public Box InWorld => new(x * T, -(y + h) * T, w * T, h * T);
        }

        class ArenaD { public string id, waves, reveal; public R trig; public float min, max, floor; public bool boss, opensGate; }
        class PickD { public string id, refId; public PickupKind kind; public float x, y; public bool hidden; }
        class JarD { public float x, y; public int souls; }
        class CoverD { public string id; public R box; public CoverStyle style; }
        class FoeD { public EnemyKind kind; public float x, y; }
        class BlockD { public string id; public float x, y, w, h; public bool on, oneWay; }
        class BambooD { public float x, y, len; public string bridge; }
        class OathD { public EnemyKind kind; public float x, y, min, max; public R trig; public string reward; public int souls; }
        class PropD { public string name; public float x, y, w, h; public bool solid; }

        /// <summary>One stage as the prototype's builder wrote it (tile units).</summary>
        class Def
        {
            public readonly string id, scene, title, sub;
            public readonly float theme, sx, sy;
            public readonly int w, h;
            public StageKind kind = StageKind.Stage;
            public int secrets;
            public float? exit;
            public bool duel, tutorial;
            public string gate;
            public readonly List<PropD> props = new();
            public Vector2? shrine;
            public BambooD bamboo;
            public OathD oath;
            public readonly List<R> solids = new(), plats = new();
            public readonly List<BlockD> blocks = new();
            public readonly List<ArenaD> arenas = new();
            public readonly List<Vector2> checks = new();
            public readonly List<PickD> picks = new();
            public readonly List<JarD> jars = new();
            public readonly List<CoverD> covers = new();
            public readonly List<string> thickets = new();
            public readonly List<FoeD> foes = new();

            public Def(string id, string scene, string title, string sub, float theme, int w, int h, float sx, float sy)
            { this.id = id; this.scene = scene; this.title = title; this.sub = sub; this.theme = theme; this.w = w; this.h = h; this.sx = sx; this.sy = sy; }

            // prototype Level.solid / plat / block
            public void Solid(float x, float y, float w, float h) => solids.Add(B(x, y, w, h));
            public void Plat(float x, float y, float w) => plats.Add(B(x, y, w, 0));
            public void Block(string id, float x, float y, float w, float h, bool on = true) => blocks.Add(new BlockD { id = id, x = x, y = y, w = w, h = h, on = on });
            /// <summary>One-way block, off at the start (the bamboo bridge).</summary>
            public void Bridge(string id, float x, float y, float w) => blocks.Add(new BlockD { id = id, x = x, y = y, w = w, on = false, oneWay = true });

            /// <summary>Arena: trigger box, locked bounds and floor in tiles; waves "kind kind | kind" (one wave per |); reveal = hidden pickup id shown when cleared.</summary>
            public void Arena(string id, R trig, float min, float max, float floor, string waves, bool boss = false, bool opensGate = false, string reveal = null)
                => arenas.Add(new ArenaD { id = id, trig = trig, min = min, max = max, floor = floor, waves = waves, boss = boss, opensGate = opensGate, reveal = reveal });
            public void Check(float x, float y) => checks.Add(new Vector2(x, y));
            public void ShrineAt(float x, float y) => shrine = new Vector2(x, y);
            public void Pick(string id, PickupKind kind, float x, float y, string refId = null, bool hidden = false) => picks.Add(new PickD { id = id, kind = kind, x = x, y = y, refId = refId, hidden = hidden });
            public void Jar(float x, float y, int souls) => jars.Add(new JarD { x = x, y = y, souls = souls });
            public void Cover(string id, R box, CoverStyle style) => covers.Add(new CoverD { id = id, box = box, style = style });
            public void Thicket(string blockId) => thickets.Add(blockId);
            public void Foe(EnemyKind kind, float x, float y) => foes.Add(new FoeD { kind = kind, x = x, y = y });
            public void Bamboo(float x, float y, float len, string bridge) => bamboo = new BambooD { x = x, y = y, len = len, bridge = bridge };
            public void Oath(EnemyKind kind, float x, float y, R trig, float min, float max, string reward, int souls)
                => oath = new OathD { kind = kind, x = x, y = y, trig = trig, min = min, max = max, reward = reward, souls = souls };
            public void Gate(string blockId) => gate = blockId;
            /// <summary>Greybox prop centred on tile x, standing on tile row y; size in units.</summary>
            public void Prop(string name, float x, float y, float w, float h, bool solid = false) => props.Add(new PropD { name = name, x = x, y = y, w = w, h = h, solid = solid });
        }
    }
}
#endif
