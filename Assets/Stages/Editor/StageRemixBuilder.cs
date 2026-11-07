#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Tilemaps;
using Game.Core;
using Game.Enemies;
using Game.Stages;
using Game.Stages.Remix;

namespace Game.EditorTools.Remix
{
    /// <summary>
    /// Rebuilds the CONTENT of the existing Stage2 / Stage3 scenes in place (the scene files, their
    /// names, the systems, camera, player, HUD and the StageInfo / CampaignDirector objects stay).
    /// Refuses to touch any other scene, Stage1 included. Never calls the shared StageBuilder.
    /// Tables use Stage 1's tile coordinates: x right, y DOWN from the level top, 1 tile 0.4u.
    /// </summary>
    public static class StageRemixBuilder
    {
        const float T = StageInfo.Tile;
        const string Common = "Assets/Stages/Common";
        const EnemyKind Sw = EnemyKind.Swordsman, Th = EnemyKind.Thrower, Lp = EnemyKind.Leaper, Mk = EnemyKind.Monk;

        // ================================================================ Stage 2: 二. 해 질 녘 돌계단
        static Def Stage2()
        {
            // exit line between the gate (x 247-248) and the right wall (x 249): the feet stop 0.55
            // tiles short of a wall, so the line must sit at least that far inside it (Stage 1: 148 / 149)
            var d = new Def("Assets/Scenes/Stage2.unity", w: 250, h: 60, sx: 4, sy: 50) { exit = 248f };

            // ① 산문 돌계단 (숨 고르기): terraces with 2-tile risers, lanterns and a torii
            d.Solid(0, 50, 44, 10);
            d.Solid(14, 48, 30, 2); d.Solid(22, 46, 22, 2); d.Solid(30, 44, 14, 2);
            d.Pick("fire", PickupKind.Special, 26, 46, "fire");
            d.Jar(9, 50, 40);
            d.Lantern(7, 50); d.Lantern(19, 48); d.Lantern(35, 44); d.Torii(28, 46, 0.85f);

            // ② 절벽 비계 등반 (수직): 3-tile steps against the cliff, throwers above, ledge alcove
            d.Solid(38, 44, 24, 16);
            d.Solid(62, 14, 20, 11); d.Solid(70, 25, 12, 4); d.Solid(62, 29, 20, 31);
            // the lowest plank keeps 3.5 tiles of headroom: a one-way plank lower than the player's
            // height (2.8 tiles) acts as a wall for someone walking underneath
            float[] climb = { 40.5f, 37.5f, 34.5f, 31.5f, 28.5f, 25.5f, 22.5f, 19.5f, 16.5f };
            for (int i = 0; i < climb.Length; i++) d.Plat(i % 2 == 0 ? 56 : 49, climb[i], i % 2 == 0 ? 6 : 5);
            d.Plat(41, 27, 4);
            d.Foe(Th, 43, 27, 1); d.Foe(Th, 67, 14, -1);
            d.Block("ledgeThicket", 62, 25, 1, 4); d.Thicket("ledgeThicket");
            d.Cover("ledge", 63, 25, 7, 4, CoverStyle.Rock);
            d.Pick("sealS2", PickupKind.Seal, 66.5f, 29, "chain");
            d.Jar(68.5f, 29, 120);
            d.Check(64.5f, 14);

            // ③ 계단참 아레나: monk debut, then a mixed pair
            d.Solid(82, 14, 14, 46);
            d.Arena("A", 71, 4, 3, 10, min: 62.5f, max: 95.5f, floor: 14, waves: "monk | swordsman thrower");
            d.Lantern(90, 14);

            // ④ 무너진 누문 지붕 (퍼즐 + 갈림길): fell the bamboo across the gap with a talisman,
            //    or drop into the dark brook tunnel underneath (secret) and climb out further on
            d.Bridge("roofBridge", 96, 14, 16);
            d.Bamboo(112.6f, 14, 16.4f, "roofBridge");
            d.Solid(112, 14, 23, 12); // roof 2 ends 5 tiles before roof 3 (a walking jump is 7)
            d.Solid(96, 30, 56, 30);
            d.Solid(140, 14, 8, 13);
            float[] outClimb = { 26.5f, 23.5f, 20.5f, 17.5f, 14.5f };
            for (int i = 0; i < outClimb.Length; i++) d.Plat(i % 2 == 0 ? 135 : 137, outClimb[i], 3);
            d.Cover("brook", 112, 26, 23, 4, CoverStyle.Rock);
            d.Foe(Sw, 125, 30, -1);
            d.Pick("shard2", PickupKind.Shard, 130, 30);
            d.Jar(132.5f, 30, 80);
            d.Foe(Sw, 126, 14, -1);
            d.Plat(122, 10.5f, 4); d.Plat(128, 7, 4);
            d.Pick("bundle2", PickupKind.Bundle, 130, 7);
            d.Torii(123, 14, 0.7f);

            // ⑤ 낙조 하강 (탈출): crumbling stones step down into the sunset, a thrower on a spire
            float cx = 149, cy = 17;
            for (int i = 0; i < 7; i++) { d.Crumble(cx, cy, 5, 1, "s2CrumbleAnchor"); cx += 7; cy += 3; }
            d.Anchor("s2CrumbleAnchor", 145, 14);
            d.Solid(176, 8, 6, 2); d.Foe(Th, 179, 8, -1);
            d.Solid(196, 38, 54, 22);
            d.Check(203, 38);
            d.Lantern(199, 38);

            // ⑥ 노을 산문 광장 (클라이맥스): three waves, the torii opens the way on
            d.Arena("D", 214, 28, 3, 10, min: 210.5f, max: 246.5f, floor: 38, waves: "swordsman thrower | monk swordsman | monk thrower swordsman", opensGate: true);
            d.Solid(249, 20, 1, 18);
            d.Block("gate", 247, 32, 1, 6); d.Gate("gate");
            d.Lantern(220, 38); d.Lantern(240, 38); d.Torii(230, 38, 1.2f);

            // mood: Stage 1's day palette slides to deep dusk; the last plaza burns brightest
            d.Mood(0, 0.82f, sun: 1.1f, shafts: 1.1f);
            d.Mood(60 * T, 0.95f);
            d.Mood(100 * T, 1.0f, fog: 1.2f);
            d.Mood(150 * T, 1.12f, sun: 1.3f, shafts: 1.3f, bloom: 1.2f);
            d.Mood(205 * T, 1.2f, sun: 1.5f, shafts: 1.6f, near: 1.4f, bloom: 1.5f);
            d.Mood(235 * T, 1.26f, sun: 1.8f, shafts: 1.9f, near: 1.6f, bloom: 1.8f);
            d.deepTint = new Color(0.62f, 0.5f, 0.5f, 0.9f);
            return d;
        }

        // ================================================================ Stage 3: 三. 밤의 신사
        static Def Stage3()
        {
            var d = new Def("Assets/Scenes/Stage3.unity", w: 254, h: 64, sx: 10, sy: 20) { exit = 251.5f };

            // ① 반딧불 참배길 (숨 고르기): the nook behind the thicket keeps its seal and scroll
            d.Solid(0, 20, 40, 44);
            d.Solid(0, 12, 7, 4);
            d.Block("thicket3", 6, 16, 1, 4); d.Thicket("thicket3");
            d.Cover("nook", 0, 16, 6, 4, CoverStyle.Rock);
            d.Pick("sealS3", PickupKind.Seal, 2.5f, 20, "bloodPrice");
            d.Pick("scroll3", PickupKind.Scroll, 4.5f, 20);
            d.Pick("bind", PickupKind.Special, 18, 20, "bind");
            d.Lantern(13, 20); d.Lantern(31, 20); d.Torii(24, 20, 1f);

            // ② 신사 아래 우물 (하강): drop through the planks, leapers wait below
            d.Solid(56, 8, 6, 40);
            float[] well = { 26, 31, 36, 41, 46 };
            for (int i = 0; i < well.Length; i++) d.Plat(i % 2 == 0 ? 41 : 49, well[i], 6);
            d.Foe(Lp, 51, 41, -1); d.Foe(Lp, 50, 52, -1);
            d.Solid(40, 52, 30, 12);

            // ③ 납골 수로 (퍼즐 + 숨은 방): jump the first channel, fell the bamboo over the second
            d.Solid(60, 8, 16, 32); d.Solid(76, 8, 12, 29); d.Solid(88, 8, 32, 28);
            d.Solid(75, 52, 15, 12);
            d.Check(64, 52); // refill before the talisman puzzle
            d.Plat(78, 48.8f, 4); d.Plat(83, 45.6f, 4); d.Plat(77, 42.4f, 10);
            d.Cover("ossuary", 76, 37, 12, 5.4f, CoverStyle.Rock);
            d.Jar(79, 42.4f, 90); d.Pick("bundle3", PickupKind.Bundle, 85, 42.4f);
            d.Foe(Sw, 84, 52, -1);
            d.Bridge("canalBridge", 90, 52, 14);
            d.Bamboo(104.6f, 52, 14.4f, "canalBridge");
            d.Solid(104, 52, 52, 12);
            d.Foe(Th, 111, 52, -1);
            d.Block("canalThicket", 116, 46, 1, 6); d.Thicket("canalThicket");
            d.Check(118.5f, 52);

            // ④ 회랑 2층 아레나: a balcony over the floor, two waves from both heights
            d.Solid(120, 8, 32, 22); d.Solid(152, 8, 4, 38);
            d.Plat(122, 48.5f, 3); d.Plat(126, 45, 24); d.Plat(151, 48.5f, 3);
            d.Arena("B", 124, 40, 3, 12, min: 120.5f, max: 155.5f, floor: 52, waves: "leaper swordsman | monk thrower");
            d.Lantern(130, 52); d.Lantern(146, 52);

            // ⑤ 종루 등반 (추격): the spirit mist rises behind the climb
            // roof height: the tower climbs from the floor (52) to here; 25 keeps it to 8 planks
            const float roof = 25f;
            d.Solid(156, 52, 16, 12);
            d.Solid(172, roof, 82, 64 - roof);
            float[] tower = { 48.5f, 45.5f, 42.5f, 39.5f, 36.5f, 33.5f, 30.5f, 27.5f }; // last (B side) is 2.5 below the roof
            for (int i = 0; i < tower.Length; i++) d.Plat(i % 2 == 0 ? 157 : 166, tower[i], 5);
            d.mist = new MistD { x0 = 156, x1 = 172, trig = R(156, 46, 16, 6), startY = 54, stopY = roof + 2, doneY = roof + 0.6f, reset = new Vector2(160, 52) };
            d.Check(176, roof);
            d.Foe(Th, 183, roof, -1); // waits on the roof edge, looking back down the tower

            // ⑥ 본전 지붕 – 붉은 달 (클라이맥스)
            d.Arena("D", 190, roof - 10, 3, 10, min: 184.5f, max: 240.5f, floor: roof, waves: "leaper swordsman swordsman | monk thrower leaper | monk monk swordsman", opensGate: true);
            d.Solid(253, 0, 1, roof);
            d.Block("gate", 249, roof - 6, 1, 6); d.Gate("gate");
            d.Shrine(238, roof, 10f);
            d.Lantern(186, roof); d.Lantern(206, roof); d.Lantern(226, roof); d.Torii(198, roof, 1.1f);

            // mood: night deepens underground, the moon rises over the roof
            d.Mood(0, 1.82f, fog: 1.1f);
            d.Mood(40 * T, 1.9f, fog: 0.8f, near: 0.8f);
            d.Mood(120 * T, 2f, fog: 0.7f, near: 0.9f, bloom: 1.1f);
            d.Mood(158 * T, 2f, fog: 1.1f, near: 1.2f, bloom: 1.3f, accent: 0.25f);
            d.Mood(185 * T, 2f, fog: 1.3f, near: 1.5f, bloom: 1.6f, accent: 0.8f);
            d.Mood(215 * T, 2f, fog: 1.4f, near: 1.7f, bloom: 1.9f, accent: 1f);
            d.moonX = 214 * T;
            d.deepTint = new Color(0.55f, 0.75f, 0.78f, 0.9f);
            // underground dimming, layered so the well darkens step by step; kept light enough that
            // black silhouettes (player, enemies) still read against it
            d.Cave(40, 20, 16, 10, 0.22f); d.Cave(40, 30, 16, 6, 0.3f);
            d.Cave(40, 36, 80, 16, 0.5f); d.Cave(40, 52, 80, 12, 0.4f);
            d.Cave(120, 30, 36, 22, 0.32f);
            return d;
        }

        // ================================================================ menu / entry points
        [MenuItem("Tools/Stages/Rebuild Open Stage 2 or 3 (remix)", priority = 40)]
        public static void RebuildOpen()
        {
            var path = EditorSceneManager.GetActiveScene().path;
            if (path == "Assets/Scenes/Stage2.unity") Rebuild(2);
            else if (path == "Assets/Scenes/Stage3.unity") Rebuild(3);
            else EditorUtility.DisplayDialog("Stage remix", "Open Stage2 or Stage3 first. This tool never edits other scenes.", "OK");
        }

        /// <summary>Rebuild stage 2 or 3; the matching scene must be the active scene. Saves it.</summary>
        public static string Rebuild(int stage)
        {
            var d = stage == 2 ? Stage2() : stage == 3 ? Stage3() : null;
            if (d == null) throw new System.ArgumentException("stage must be 2 or 3");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != d.scenePath) throw new System.InvalidOperationException($"active scene is {scene.path}, expected {d.scenePath}; refusing to build");
            EnsureCommonArt();
            var old = StageArt.Lookup;
            StageArt.Lookup = Spr;
            try { Build(d); }
            finally { StageArt.Lookup = old; }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return $"built {d.scenePath}: {d.solids.Count} solids, {d.plats.Count} platforms, {d.crumbles.Count} crumbling, {d.arenas.Count} arenas, {d.foes.Count} placed foes";
        }

        // ================================================================ assembly
        static void Build(Def d)
        {
            var info = Object.FindFirstObjectByType<StageInfo>();
            var dir = Object.FindFirstObjectByType<CampaignDirector>();
            var par = Object.FindFirstObjectByType<Parallax>();
            var grid = GameObject.Find("Level");
            if (!info || !dir || !par || !grid) throw new System.InvalidOperationException("scene is missing Stage/StageInfo, CampaignDirector, Parallax or Level");
            var root = info.transform;

            // ---- clear the old content (the scene file itself is backed up in Assets/_Backup)
            var env = GameObject.Find("Stage Environment"); if (env) Object.DestroyImmediate(env);
            var remixOld = GameObject.Find("Stage Remix"); if (remixOld) Object.DestroyImmediate(remixOld);
            foreach (var n in new[] { "Platforms", "Blocks" })
            {
                var t = grid.transform.Find(n);
                if (t) for (int i = t.childCount - 1; i >= 0; i--) Object.DestroyImmediate(t.GetChild(i).gameObject);
            }
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                var c = root.GetChild(i);
                if (c == info.start) continue;
                Object.DestroyImmediate(c.gameObject);
            }

            // ---- stage settings (id, title, subtitle, theme and secrets stay as they are)
            info.widthTiles = d.w; info.heightTiles = d.h;
            info.exitX = d.exit * T;
            if (!info.start) { info.start = new GameObject("Start").transform; info.start.SetParent(root, false); }
            info.start.position = P(d.sx, d.sy);
            var player = GameObject.Find("Player");
            if (player) player.transform.position = P(d.sx, d.sy);
            var cam = Camera.main;
            if (cam)
            {
                cam.transform.position = new Vector3(d.sx * T, -d.sy * T + 1.44f, -10);
                var rig = cam.GetComponent<CameraRig>();
                if (rig) { rig.levelTop = 0; rig.levelBottom = -d.h * T; EditorUtility.SetDirty(rig); }
            }

            RestoreParallax(par);
            var blocks = MakeLevel(d, grid);
            MakeStage(d, info, dir, par, blocks);
            MakeRemix(d, par, blocks);
            EditorUtility.SetDirty(info);
        }

        /// <summary>Back to Stage 1's layer set and speeds (sprites and materials referenced, not copied or changed).</summary>
        static void RestoreParallax(Parallax par)
        {
            Material Mat(string p) => AssetDatabase.LoadAssetAtPath<Material>(p);
            var unlit = Mat("Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat");
            var grad = Mat("Assets/Resources/SpriteGradient.mat");
            var add = Mat("Assets/Resources/SpriteAdditive.mat");
            Sprite Bg(string n) => AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Backgrounds/{n}.png");
            foreach (var l in par.layers)
            {
                var r = l.renderer;
                if (!r) continue;
                switch (l.kind)
                {
                    case Parallax.Kind.SkyDay: r.sprite = Bg("bg_sky_day"); r.sharedMaterial = unlit; l.factor = 0.04f; l.bottom = -0.2f; l.drift = 0; l.height = 7.6f; break;
                    case Parallax.Kind.SkyNight: r.sprite = Bg("bg_sky_night"); r.sharedMaterial = unlit; l.factor = 0.04f; l.bottom = -0.2f; l.drift = 0; l.height = 7.6f; break;
                    case Parallax.Kind.Far: r.sprite = Bg("bg_layer1_far"); r.sharedMaterial = grad; l.factor = 0.16f; l.bottom = 0.8f; l.drift = 0.05f; l.height = 6.4f; break;
                    case Parallax.Kind.Mid: r.sprite = Bg("bg_layer2_mid"); r.sharedMaterial = grad; l.factor = 0.42f; l.bottom = -0.2f; l.drift = 0.11f; l.height = 7.8f; break;
                    case Parallax.Kind.Near: r.sprite = Bg("bg_layer3_foreground_bamboo"); r.sharedMaterial = unlit; l.factor = 1.32f; l.bottom = -0.4f; l.drift = 0; l.height = 8.2f; break;
                    case Parallax.Kind.SunFar: case Parallax.Kind.SunMid: r.sprite = Bg("bg_fx_sunglow"); r.sharedMaterial = add; break;
                    case Parallax.Kind.Shafts: r.sprite = Bg("bg_fx_shafts"); r.sharedMaterial = add; break;
                    case Parallax.Kind.FogFar: case Parallax.Kind.FogMid: r.sprite = Bg("bg_fx_fog"); r.sharedMaterial = unlit; break;
                }
                r.enabled = true;
                EditorUtility.SetDirty(r);
            }
            par.light = true; par.levelTop = 0;
            EditorUtility.SetDirty(par);
        }

        static Dictionary<string, SwitchBlock> MakeLevel(Def d, GameObject grid)
        {
            var tgo = grid.transform.Find("Ground").gameObject;
            var tm = tgo.GetComponent<Tilemap>();
            var tile = AssetDatabase.LoadAssetAtPath<Tile>("Assets/Data/Tiles/Ground.asset"); // shared tile, read only
            tm.ClearAllTiles();
            foreach (var s in d.solids)
            {
                int x0 = Mathf.RoundToInt(s.x), x1 = Mathf.RoundToInt(s.x + s.w), y0 = Mathf.RoundToInt(s.y), y1 = Mathf.RoundToInt(s.y + s.h);
                for (int cx = x0; cx < x1; cx++)
                    for (int ty = y0; ty < y1; ty++)
                        tm.SetTile(new Vector3Int(cx, -(ty + 1), 0), tile);
            }
            tm.CompressBounds();
            var tr = tgo.GetComponent<TilemapRenderer>(); tr.enabled = true;
            tm.color = Color.white;
            EditorUtility.SetDirty(tm);

            var platRoot = grid.transform.Find("Platforms");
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
            var blockRoot = grid.transform.Find("Blocks");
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

        static void MakeStage(Def d, StageInfo info, CampaignDirector dir, Parallax par, Dictionary<string, SwitchBlock> blocks)
        {
            var root = info.transform;
            dir.info = info; dir.parallax = par;
            Transform Group(string n) { var t = new GameObject(n).transform; t.SetParent(root, false); return t; }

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
                z.opensGate = a.opensGate;
                z.waves = ParseWaves(a.waves);
            }

            var shrineSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Backgrounds/prop_shrine.png");
            var gc = Group("Checkpoints");
            int ci = 0;
            foreach (var c in d.checks)
            {
                var cp = Child(gc, "Checkpoint " + ++ci, c.x, c.y).gameObject.AddComponent<Checkpoint>();
                cp.Rebuild();
                cp.shrine = ShrinePicture(cp.transform, shrineSprite, 0.3f, 0.06f, 0.95f);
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
                var t = blocks[id].gameObject.AddComponent<Thicket>();
                t.hp = 3;
                t.Rebuild();
            }

            if (d.gate != null)
            {
                var gb = blocks[d.gate];
                var go = new GameObject("Exit Gate");
                go.transform.SetParent(root, false);
                var bb = gb.WorldBox;
                go.transform.position = new Vector3(bb.Center.x, bb.yMin, 0);
                var eg = go.AddComponent<ExitGate>();
                eg.block = gb;
                eg.Rebuild();
                info.gate = eg;
            }

            if (d.bamboo != null)
            {
                var bamboo = Child(root, "Felling Bamboo", d.bamboo.x, d.bamboo.y).gameObject.AddComponent<FellingBamboo>();
                bamboo.length = d.bamboo.len * T;
                bamboo.bridge = blocks[d.bamboo.bridge];
                bamboo.Rebuild();
            }

            var gf = Group("Placed Enemies");
            foreach (var f in d.foes)
            {
                var pe = Child(gf, $"{f.kind} {f.x},{f.y}", f.x, f.y).gameObject.AddComponent<PlacedEnemy>();
                pe.kind = f.kind; pe.facing = f.facing;
            }
        }

        // ---- G1, G2, G3 and the silhouette dressing, all under one root
        static void MakeRemix(Def d, Parallax par, Dictionary<string, SwitchBlock> blocks)
        {
            var root = new GameObject("Stage Remix").transform;
            var ink = Palette.Ink;

            // anchors for the crumbling floors' pit respawn
            var anchors = new Dictionary<string, Transform>();
            foreach (var a in d.anchors) anchors[a.Key] = Child(root, "Anchor " + a.Key, a.Value.x, a.Value.y);

            // G1 crumbling floors (shared SwitchBlock as the collider)
            var gcr = new GameObject("Crumbling Floors").transform; gcr.SetParent(root, false);
            var whiteSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{Common}/remix_white.png");
            int ci = 0;
            foreach (var c in d.crumbles)
            {
                var go = new GameObject($"Crumble {++ci}");
                go.transform.SetParent(gcr, false);
                go.transform.position = new Vector3((c.x + c.w / 2) * T, -(c.y + c.h / 2) * T, 0);
                var sb = go.AddComponent<SwitchBlock>();
                sb.id = "crumble" + ci; sb.on = true; sb.size = new Vector2(c.w * T, c.h * T);
                sb.Configure();
                // dark stone with a warm cracked rim: reads as "not the usual ground" at a glance
                var art = StageArt.Child(go.transform, "Art", null, "Terrain", 1);
                art.sprite = whiteSpr; art.drawMode = SpriteDrawMode.Simple;
                art.color = Palette.Hex(0x1c140e);
                StageArt.Fit(art, sb.size.x, sb.size.y);
                art.transform.localPosition = Vector3.zero;
                var rim = StageArt.Child(art.transform, "Rim", null, "Terrain", 2);
                rim.sprite = whiteSpr; rim.color = new Color(1f, 0.62f, 0.32f, 0.7f);
                rim.transform.localScale = new Vector3(1f, 0.05f / sb.size.y, 1f);
                rim.transform.localPosition = new Vector3(0, 0.04f - 0.025f * 0.08f / sb.size.y, 0); // remix_white is 0.08u, centred
                for (int k = 1; k < Mathf.RoundToInt(c.w); k += 2)
                {
                    var crack = StageArt.Child(art.transform, "Crack" + k, null, "Terrain", 2);
                    crack.sprite = whiteSpr; crack.color = new Color(0.04f, 0.03f, 0.02f, 1f);
                    crack.transform.localScale = new Vector3(0.03f / sb.size.x, 0.8f, 1f);
                    crack.transform.localPosition = new Vector3((k / c.w - 0.5f) * 0.08f, 0, 0);
                }
                sb.showWhenOn.Add(art);
                foreach (var cr in art.GetComponentsInChildren<SpriteRenderer>()) if (cr != art) sb.showWhenOn.Add(cr);
                var cf = go.AddComponent<CrumblingFloor>();
                cf.art = art;
                if (c.anchor != null && anchors.TryGetValue(c.anchor, out var at)) cf.safeAnchor = at;
            }

            // G2 rising mist
            if (d.mist != null)
            {
                var m = d.mist;
                var rm = new GameObject("Rising Mist").AddComponent<RisingMist>();
                rm.transform.SetParent(root, false);
                rm.WorldBox = m.trig.InWorld;
                rm.xMin = m.x0 * T; rm.xMax = m.x1 * T;
                rm.startY = -m.startY * T; rm.stopY = -m.stopY * T; rm.doneY = -m.doneY * T;
                rm.resetPoint = Child(rm.transform, "Reset", m.reset.x, m.reset.y);
                var bgo = new GameObject("Mist", typeof(MeshFilter), typeof(MeshRenderer));
                bgo.transform.SetParent(rm.transform, false);
                var batch = bgo.AddComponent<ShapeBatch>();
                batch.sortingLayer = "Foreground"; batch.sortingOrder = 3;
                rm.batch = batch;
            }

            // dressing: silhouettes in Stage 1's language (black on the painted background)
            var dress = new GameObject("Dressing").transform; dress.SetParent(root, false);
            var white = AssetDatabase.LoadAssetAtPath<Sprite>($"{Common}/remix_white.png");
            foreach (var (c, alpha) in d.caves)
            {
                var r = NewSprite(dress, "Cave Dark", white, "Mid", 30);
                r.color = new Color(0.01f, 0.045f, 0.055f, alpha);
                var box = c.InWorld;
                r.transform.position = new Vector3(box.Center.x, box.Center.y, 0);
                StageArt.Fit(r, box.Width + 0.2f, box.Height + 0.2f);
            }
            var lantern = AssetDatabase.LoadAssetAtPath<Sprite>($"{Common}/remix_lantern.png");
            foreach (var l in d.lanterns)
            {
                var r = NewSprite(dress, "Lantern", lantern, "Terrain", -3);
                r.color = ink;
                r.transform.position = P(l.x, l.y);
                StageArt.Fit(r, 0.5f, 1.0f);
                var g = StageArt.Child(r.transform, "Light", "prop_glow_small", "Props", 4);
                g.color = new Color(1f, 0.72f, 0.4f, 0.55f);
                g.transform.localScale = new Vector3(1f / r.transform.localScale.x, 1f / r.transform.localScale.y, 1) * 0.5f;
                g.transform.position = r.transform.position + new Vector3(0, 0.62f, 0);
            }
            var torii = Spr("prop_torii");
            foreach (var t in d.toriis)
            {
                var r = NewSprite(dress, "Torii", torii, "Mid", 25);
                r.color = new Color(ink.r, ink.g, ink.b, 0.92f);
                r.transform.position = P(t.x, t.y);
                r.transform.localScale = Vector3.one * t.s;
            }
            if (d.shrine != null)
            {
                var sh = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Backgrounds/prop_shrine.png");
                var r = NewSprite(dress, "Main Hall", sh, "Mid", 24);
                r.color = new Color(ink.r, ink.g, ink.b, 0.95f);
                float k = d.shrine.s / sh.bounds.size.x;
                r.transform.localScale = new Vector3(k, k, 1);
                r.transform.position = P(d.shrine.x, d.shrine.y) - new Vector3(sh.bounds.center.x * k, sh.bounds.min.y * k + 0.1f, 0);
            }

            // G3 mood + extra layers
            var mood = new GameObject("Mood").AddComponent<RemixMood>();
            mood.transform.SetParent(root, false);
            mood.parallax = par;
            mood.keys = d.moods;
            var deep = NewSprite(mood.transform, "Deep Ridge", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Backgrounds/bg_layer1_far.png"), "Sky", 5);
            deep.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/SpriteGradient.mat");
            var dl = deep.gameObject.AddComponent<CameraLayer>();
            dl.mode = CameraLayer.Mode.Tiled; dl.factor = 0.08f; dl.bottom = -0.6f; dl.height = 8.6f; dl.drift = 0.03f;
            dl.tint = CameraLayer.Tint.Far; dl.tintMul = d.deepTint;
            deep.color = new Color(1, 1, 1, 0.55f);
            mood.layers.Add(dl);
            if (d.moonX.HasValue)
            {
                var moonSpr = AssetDatabase.LoadAssetAtPath<Sprite>($"{Common}/remix_moon.png");
                var glow = NewSprite(mood.transform, "Moon Glow", AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Backgrounds/bg_fx_sunglow.png"), "Sky", 3);
                glow.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Resources/SpriteAdditive.mat");
                glow.color = new Color(0.85f, 0.18f, 0.2f, 0.55f);
                var gl = glow.gameObject.AddComponent<CameraLayer>();
                gl.mode = CameraLayer.Mode.Anchored; gl.anchorX = d.moonX.Value; gl.factor = 0.06f; gl.screenY = 2f; gl.size = 10f;
                var moon = NewSprite(mood.transform, "Blood Moon", moonSpr, "Sky", 4);
                moon.color = new Color(0.86f, 0.2f, 0.18f, 1f);
                var ml = moon.gameObject.AddComponent<CameraLayer>();
                ml.mode = CameraLayer.Mode.Anchored; ml.anchorX = d.moonX.Value; ml.factor = 0.06f; ml.screenY = 2f; ml.size = 2.6f;
                mood.layers.Add(gl); mood.layers.Add(ml);
                mood.accents.Add(glow); mood.accents.Add(moon);
            }
            mood.CaptureAccents();
        }

        // ================================================================ generated art (Assets/Stages/Common)
        static void EnsureCommonArt()
        {
            if (!AssetDatabase.IsValidFolder(Common)) AssetDatabase.CreateFolder("Assets/Stages", "Common");
            MakeTex("remix_white", 8, 8, new Vector2(0.5f, 0.5f), (x, y) => Color.white);
            MakeTex("remix_moon", 256, 256, new Vector2(0.5f, 0.5f), (x, y) =>
            {
                float dx = (x - 127.5f) / 120f, dy = (y - 127.5f) / 120f, r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r > 1f) return Color.clear;
                float a = Mathf.Clamp01((1f - r) * 40f);
                float shade = 0.82f + 0.18f * Mathf.PerlinNoise(x * 0.035f, y * 0.035f) - 0.12f * Mathf.Clamp01(Mathf.PerlinNoise(x * 0.012f + 9, y * 0.012f + 3) - 0.45f) * 2f;
                return new Color(shade, shade, shade, a);
            });
            // stone lantern (tōrō) silhouette, 64 x 128, pivot at the bottom centre
            MakeTex("remix_lantern", 64, 128, new Vector2(0.5f, 0f), (x, y) =>
            {
                float cx = Mathf.Abs(x - 31.5f);
                bool solid =
                    (y < 10 && cx < 22) || (y >= 10 && y < 16 && cx < 16) ||   // base
                    (y >= 16 && y < 58 && cx < 6) ||                           // post
                    (y >= 58 && y < 64 && cx < 18) ||                          // platform
                    (y >= 64 && y < 90 && cx < 14 && !(y > 70 && y < 84 && cx < 7)) || // fire box with window
                    (y >= 90 && y < 108 && cx < 30 - (y - 90) * 1.3f) ||      // roof
                    (y >= 108 && y < 118 && cx < 5);                           // finial
                return solid ? Color.white : Color.clear;
            });
        }

        static void MakeTex(string name, int w, int h, Vector2 pivot, System.Func<int, int, Color> px)
        {
            string path = $"{Common}/{name}.png";
            if (File.Exists(path)) return;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) tex.SetPixel(x, y, px(x, y));
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.spritePixelsPerUnit = 100;
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = false;
            var st = new TextureImporterSettings();
            imp.ReadTextureSettings(st);
            st.spriteAlignment = (int)SpriteAlignment.Custom; st.spritePivot = pivot; st.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(st);
            imp.SaveAndReimport();
        }

        // ================================================================ helpers
        static Vector3 P(float tx, float ty) => new(tx * T, -ty * T, 0);

        static Transform Child(Transform parent, string name, float tx, float ty)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = P(tx, ty);
            return go.transform;
        }

        static SpriteRenderer NewSprite(Transform parent, string name, Sprite s, string layer, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var r = go.AddComponent<SpriteRenderer>();
            r.sprite = s; r.sortingLayerName = layer; r.sortingOrder = order;
            return r;
        }

        static SpriteRenderer ShrinePicture(Transform parent, Sprite s, float scale, float sink, float alpha)
        {
            var r = StageArt.Child(parent, "Shrine", null, "Terrain", -10);
            r.sprite = s;
            r.color = new Color(1, 1, 1, alpha);
            if (!s) return r;
            float w = 6.85f * scale, k = w / s.bounds.size.x;
            r.transform.localScale = new Vector3(k, k, 1);
            var b = s.bounds;
            r.transform.localPosition = new Vector3(-b.center.x * k, -sink - b.min.y * k, 0);
            return r;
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

        static Sprite Spr(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            var s = IconSet.Sprite(id);
            if (s) return s;
            foreach (var f in new[] { "Props", "Icons", "UI", "Backgrounds" })
            {
                s = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/{f}/{id}.png");
                if (s) return s;
            }
            return null;
        }

        static RB R(float x, float y, float w, float h) => new() { x = x, y = y, w = w, h = h };

        // ================================================================ table types
        public struct RB
        {
            public float x, y, w, h;
            public Box InWorld => new(x * T, -(y + h) * T, w * T, h * T);
        }

        class ArenaD { public string id, waves; public RB trig; public float min, max, floor; public bool opensGate; }
        class PickD { public string id, refId; public PickupKind kind; public float x, y; public bool hidden; }
        class JarD { public float x, y; public int souls; }
        class CoverD { public string id; public RB box; public CoverStyle style; }
        class FoeD { public EnemyKind kind; public float x, y; public int facing; }
        class BlockD { public string id; public float x, y, w, h; public bool on, oneWay; }
        class BambooD { public float x, y, len; public string bridge; }
        class CrumbleD { public float x, y, w, h; public string anchor; }
        class MistD { public float x0, x1, startY, stopY, doneY; public RB trig; public Vector2 reset; }
        class PropD { public float x, y, s = 1f; }

        class Def
        {
            public readonly string scenePath;
            public readonly int w, h;
            public readonly float sx, sy;
            public float exit;
            public string gate;
            public BambooD bamboo;
            public MistD mist;
            public PropD shrine;
            public float? moonX;
            public Color deepTint = Color.white;
            public readonly List<RB> solids = new(), plats = new();
            public readonly List<(RB, float)> caves = new();
            public void Cave(float x, float y, float w, float h, float alpha) => caves.Add((R(x, y, w, h), alpha));
            public readonly List<BlockD> blocks = new();
            public readonly List<ArenaD> arenas = new();
            public readonly List<Vector2> checks = new();
            public readonly List<PickD> picks = new();
            public readonly List<JarD> jars = new();
            public readonly List<CoverD> covers = new();
            public readonly List<string> thickets = new();
            public readonly List<FoeD> foes = new();
            public readonly List<CrumbleD> crumbles = new();
            public readonly Dictionary<string, Vector2> anchors = new();
            public readonly List<PropD> lanterns = new(), toriis = new();
            public readonly List<RemixMood.Key> moods = new();

            public Def(string scenePath, int w, int h, float sx, float sy) { this.scenePath = scenePath; this.w = w; this.h = h; this.sx = sx; this.sy = sy; }

            public void Solid(float x, float y, float w, float h) => solids.Add(R(x, y, w, h));
            public void Plat(float x, float y, float w) => plats.Add(R(x, y, w, 0));
            public void Block(string id, float x, float y, float w, float h) => blocks.Add(new BlockD { id = id, x = x, y = y, w = w, h = h, on = true });
            public void Bridge(string id, float x, float y, float w) => blocks.Add(new BlockD { id = id, x = x, y = y, w = w, on = false, oneWay = true });
            public void Arena(string id, float tx, float ty, float tw, float th, float min, float max, float floor, string waves, bool opensGate = false)
                => arenas.Add(new ArenaD { id = id, trig = R(tx, ty, tw, th), min = min, max = max, floor = floor, waves = waves, opensGate = opensGate });
            public void Check(float x, float y) => checks.Add(new Vector2(x, y));
            public void Pick(string id, PickupKind kind, float x, float y, string refId = null, bool hidden = false) => picks.Add(new PickD { id = id, kind = kind, x = x, y = y, refId = refId, hidden = hidden });
            public void Jar(float x, float y, int souls) => jars.Add(new JarD { x = x, y = y, souls = souls });
            public void Cover(string id, float x, float y, float w, float h, CoverStyle style) => covers.Add(new CoverD { id = id, box = R(x, y, w, h), style = style });
            public void Thicket(string blockId) => thickets.Add(blockId);
            public void Foe(EnemyKind kind, float x, float y, int facing) => foes.Add(new FoeD { kind = kind, x = x, y = y, facing = facing });
            public void Bamboo(float x, float y, float len, string bridge) => bamboo = new BambooD { x = x, y = y, len = len, bridge = bridge };
            public void Gate(string blockId) => gate = blockId;
            public void Crumble(float x, float y, float w, float h, string anchor) => crumbles.Add(new CrumbleD { x = x, y = y, w = w, h = h, anchor = anchor });
            public void Anchor(string id, float x, float y) => anchors[id] = new Vector2(x, y);
            public void Lantern(float x, float y) => lanterns.Add(new PropD { x = x, y = y });
            public void Torii(float x, float y, float s) => toriis.Add(new PropD { x = x, y = y, s = s });
            public void Shrine(float x, float y, float width) => shrine = new PropD { x = x, y = y, s = width };
            public void Mood(float x, float theme, float sun = 1, float shafts = 1, float fog = 1, float near = 1, float bloom = 1, float accent = 0)
                => moods.Add(new RemixMood.Key { x = x, theme = theme, sun = sun, shafts = shafts, fog = fog, near = near, bloom = bloom, accent = accent });
        }
    }
}
#endif
