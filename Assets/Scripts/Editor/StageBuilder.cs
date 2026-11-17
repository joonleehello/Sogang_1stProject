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

        // GameMap (레벨 디자인/게임맵 배치도 v2): the one big map after the training ground. The whole
        // underground is filled, then rooms are carved out of it. Tile rows go DOWN from the top; the
        // surface is row 42. Grey boxes with names mark places that are not built yet (the bamboo lift,
        // the secret NPC, the key altar, the final boss). Structure only: art comes later.
        static Def GameMap()
        {
            var d = new Def("map", "GameMap", "게임맵", "구조 확인용 회색 상자 단계입니다", theme: 0, w: 240, h: 140, sx: 4, sy: 42) { secrets = 3, exit = 1e9f, skinSurfaceRow = 42 };
            const float J = 3.2f;   // one jump: platform rows this far apart can be climbed both ways
            // ---- 지상과 상층
            d.Solid(0, 42, 240, 98);                       // everything below the surface; rooms are carved out
            d.Solid(20, 39, 4, 3); d.Solid(24, 36, 38, 6);  // step and 망루 언덕
            d.Carve(10, 42, 8, 2); d.Carve(11, 44, 6, 1); // 개울 by the start (a rounded bed), crossed on a footbridge
            d.Plat(9.5f, 42, 9);
            d.Prop("개울 다리", 14, 42, 4.2f, 1.2f);
            d.Solid(174, 39, 4, 3); d.Solid(178, 36, 4, 6); d.Solid(182, 33, 4, 9); d.Solid(186, 30, 4, 12); d.Solid(190, 27, 4, 15);
            d.Solid(194, 24, 46, 18);                      // 산신당 (boss) floor
            // 망루: floors one jump apart, then the hidden branches off the top
            for (int i = 0; i < 8; i++) d.Plat(i % 2 == 0 ? 40 : 45, 36 - J * (i + 1), 5);
            d.Plat(52, 8.8f, 6); d.Plat(60, 7.2f, 6); d.Plat(70, 8f, 6);
            d.Prop("망루", 45, 36, 4f, 10.6f);
            // 무너진 산문: steps up to the roof, the roof, then the canopy path to the trial altar
            d.Plat(79, 38.8f, 5); d.Plat(82, 35.6f, 4); d.Plat(79, 32.4f, 5); d.Plat(82, 29.2f, 4);
            d.Plat(86, 28, 28);
            d.Prop("무너진 산문", 100, 42, 9.6f, 5.6f);
            d.Plat(114, 24.8f, 6); d.Plat(122, 21.6f, 6); d.Plat(130, 18.4f, 6); d.Plat(138, 15.2f, 6); d.Plat(146, 12, 26);
            d.Prop("열쇠2 제단 (우듬지 시련)", 162, 12, 2.4f, 1.2f);
            // ---- 대나무 승강대 자리: a plank over the mouth (stand on it, ↓+점프 to drop) and planks down to the landing
            d.Carve(63, 42, 6, 55);
            d.Plat(63, 42, 6);
            // (no planks in the shaft: the lift carries you down and back up, LiftRide)
            d.Prop("승강대 자리", 66, 42, 2.4f, 0.8f);
            d.Carve(54, 90, 25, 7);                        // 중간 승강장: seven tiles tall (floor row 97), the lift lands on solid floor
            d.Keep(54, 88, 25, 9);                         // no ceiling bumps or corner fills over the landing
            d.Carve(63, 97, 6, 1);                         // a one-tile slot the lift plank sits in, flush with the floor
            d.Carve(46, 76, 40, 14);                       // 하강 동굴: the long shaft breaks through this hall's ceiling, the landing is its floor
            // 숨은 곳 1 behind the false wall, left of the landing
            d.Carve(33, 97, 27, 7);
            d.Plat(56, 100.8f, 4);
            // 왼쪽 굴길: 숨은 곳 1 → 옛 수련장
            d.Carve(54, 104, 9, 1); d.Carve(53, 105, 10, 20); // ten tiles wide; x53 row 104 stays: a little lip of
                                                           // 숨은 곳 1's floor showing past its false wall, a hint
            d.Keep(53, 102, 10, 6);
            // 옛 수련장 (맹세 결투), its ceiling higher on the left
            d.Carve(6, 124, 56, 12); d.Carve(6, 117, 26, 7);
            d.Carve(12, 136, 62, 1); // pool basin, one tile deeper (GameMapLook water), on to the waterfall's foot
            // 오른쪽 굴: closed off the landing (two straight climbs side by side were dull); its lower part
            // is the right side of the waterfall hall
            d.Carve(69, 107, 10, 18);
            // 폭포 동굴: the rock between the two tunnels opens up below; the waterfall leaves the rock under
            // the landing and falls into the pool that now runs to the training hall
            d.Carve(62, 114, 8, 22);
            // ...and the wall above it too, its ceiling easing from the left tunnel's (104) to the right one's (107):
            // the two tunnels and the waterfall are one tall hall
            d.Carve(63, 105, 1, 9); d.Carve(64, 106, 3, 8); d.Carve(67, 107, 2, 7);
            // a winding climb from the hall floor up to the hidden room's ledge (x <= 52, row 104),
            // two planks hanging behind the waterfall
            d.Plat(57, 132.8f, 4); d.Plat(71, 132.8f, 4);
            d.Plat(62, 129.6f, 5);
            d.Plat(67, 126.4f, 4); d.Plat(56, 126.4f, 3);
            d.Plat(72, 123.2f, 4);
            d.Plat(65, 120f, 5);
            d.Plat(60, 116.8f, 4); d.Plat(73, 116.8f, 4);
            d.Plat(55, 113.6f, 4);
            d.Plat(59, 110.4f, 4);
            d.Plat(54, 107.2f, 4);
            // 아래 통로, the thicket, 숨은 골짜기
            d.Carve(66, 125, 64, 11);
            d.Block("thicket", 130, 125, 1, 11);
            d.Carve(130, 125, 1, 11);   // the thicket stands in the open: cut it and the way into the valley is clear
            d.Carve(131, 125, 62, 11); d.Carve(145, 118, 48, 7); d.Carve(158, 110, 34, 8);
            d.Carve(140, 136, 30, 1); // pool basin in the valley
            d.Prop("비밀 NPC", 176, 136, 1.2f, 1.6f);
            // 도약병 굴, climbed through a gap in its floor and a one-way plank at the shrine level
            d.Carve(81, 107, 43, 17); d.Carve(118, 124, 6, 1);
            d.Plat(118, 132.8f, 6); d.Plat(118, 129.6f, 6); d.Plat(118, 126.4f, 6);
            d.Plat(118, 123f, 6); d.Plat(110, 119.6f, 6); d.Plat(102, 116.2f, 6); d.Plat(96, 112.8f, 6); d.Plat(100, 109.4f, 6); // 113 plank reaches out under the shrine floor gap: under the slab the head hit it on the jump up
            d.Carve(100, 106, 10, 1); d.Plat(100, 106, 10);   // the gap sits right over the last plank
            // 중간 사당 + 중간보스, then the hatch up to the surface (planks appear after the mid boss)
            d.Carve(92, 90, 50, 16);
            d.Carve(136, 42, 6, 48);
            d.Plat(136, 42, 6);
            float[] hatch = { 102.8f, 99.6f, 96.4f, 93.2f, 90f, 86.8f, 83.6f, 80.4f, 77.2f, 74f, 70.8f, 67.6f, 64.4f, 61.2f, 58f, 54.8f, 51.6f, 48.4f, 45.2f };
            for (int i = 0; i < hatch.Length; i++) d.Plank("hatch" + i, i % 2 == 0 ? 136 : 139, hatch[i], 3);
            // 봉인문 and the final boss
            d.Block("sealdoor", 172, 30, 1, 12);
            d.Gate("sealdoor");
            d.Prop("최종보스 자리 (묵령)", 216, 24, 2f, 2.4f);
            // ---- content
            d.Check(8, 42); d.Check(78, 136); d.ShrineAt(97, 106);
            d.Arena("A", B(30, 30, 3, 6), min: 24.5f, max: 61.5f, floor: 36, waves: "thrower thrower");
            d.Arena("B", B(76, 32, 3, 10), min: 70, max: 131.5f, floor: 42, waves: "monk leaper | thrower swordsman");
            d.Arena("C", B(84, 126, 3, 10), min: 77.5f, max: 129.5f, floor: 136, waves: "monk thrower", reveal: "fire");
            d.Arena("D", B(84, 117, 3, 7), min: 81.5f, max: 123.5f, floor: 124, waves: "leaper thrower");
            d.Arena("M", B(108, 92, 2, 14), min: 107, max: 141.5f, floor: 106, waves: "", boss: true, endsRun: false, opensGate: true,
                switchOn: new[] { "hatch0", "hatch1", "hatch2", "hatch3", "hatch4", "hatch5", "hatch6", "hatch7", "hatch8", "hatch9", "hatch10", "hatch11", "hatch12", "hatch13", "hatch14", "hatch15", "hatch16", "hatch17", "hatch18" });
            d.Arena("F", B(198, 12, 2, 12), min: 194.5f, max: 239.5f, floor: 24, waves: "", boss: true);
            d.Oath(EnemyKind.Swordsman, 18, 136, B(28, 124, 20, 12), min: 6.5f, max: 61.5f, reward: "thirdCut", souls: 150);
            d.Pick("fire", PickupKind.Special, 126, 136, "fire", hidden: true);
            d.Pick("shardHidden", PickupKind.Shard, 50, 104);
            d.Pick("scrollBranch", PickupKind.Scroll, 73, 8);
            d.Jar(75, 116.8f, 80); // the reward in 숨은 곳 3
            d.Jar(47, 10.4f, 60); d.Jar(40, 104, 40); d.Jar(150, 137, 80); d.Jar(188, 136, 80); d.Jar(168, 12, 50);
            d.Cover("hidden1", B(33, 97, 20, 7), CoverStyle.Rock); // ends at x52: the way down from the landing (x53..57) stays open
            d.Cover("valley", B(131, 110, 62, 26), CoverStyle.Rock);
            // 숨은 곳 3: the upper right of the waterfall hall behind a fake rock face, its lower edge stepping
            // down to the right (the blur turns the steps into a slope); reached by jumping right off the plank
            // behind the waterfall
            d.Cover("hidden3", B(69, 107, 10, 11), CoverStyle.Rock, B(71, 118, 8, 2), B(77, 120, 2, 3)); // steps clear of the planks below
            d.Thicket("thicket");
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
        public static void BuildTutorial() => BuildOne(Tutorial());

        /// <summary>Tools/Game/Build Game Map Scene: (re)creates only Assets/Scenes/GameMap.unity from the GameMap table.</summary>
        [MenuItem("Tools/Game/Build Game Map Scene", priority = 21)]
        public static void BuildGameMap()
        {
            // the scene is edited by hand now (tiles, platforms, props, water): a code rebuild throws that away
            if (!SkipConfirm && File.Exists(SceneDir + "/GameMap.unity") && !EditorUtility.DisplayDialog("Build Game Map Scene",
                "GameMap 씬을 코드 정의로 처음부터 다시 만듭니다. 에디터에서 칠한 타일, 옮긴 발판·소품, 고친 물 범위가 모두 사라집니다.\n\n"
                + "지형 그림만 다시 굽고 싶다면 Tools/Game/Rebake Map Look 을 쓰세요.", "다시 만들기", "취소")) return;
            BuildOne(GameMap());
        }
        /// <summary>Automation (dev command file) skips the rebuild confirmation.</summary>
        public static bool SkipConfirm;

        static void BuildOne(Def def)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            string prev = SceneManager.GetActiveScene().path;
            var oldLookup = StageArt.Lookup;
            StageArt.Lookup = Spr;
            try
            {
                EnsureFolder(SceneDir);
                Build(def, GroundTile());
                UpdateBuildSettings();
                AssetDatabase.SaveAssets();
                Debug.Log("[Game] scene built: " + def.scene);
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
            if (d.skinSurfaceRow >= 0)
            {
                var gtm = Object.FindFirstObjectByType<Tilemap>();
                TerrainSkinBuilder.NoGrass.Clear(); TerrainSkinBuilder.Wet.Clear();
                if (d.scene == "GameMap")
                {
                    TerrainSkinBuilder.NoGrass.Add(new Rect(6 * T, -138 * T, 70 * T, 2.2f * T));
                    TerrainSkinBuilder.NoGrass.Add(new Rect(131 * T, -138 * T, 62 * T, 2.2f * T));
                    TerrainSkinBuilder.NoGrass.Add(new Rect(10 * T, -45.2f * T, 8 * T, 3.4f * T));
                    // beds under water: stream, training hall pool, valley pool (x0, y0, w, h in world units)
                    TerrainSkinBuilder.Wet.Add(new Rect(10 * T + 0.2f, -45 * T - 0.25f, 8 * T - 0.4f, 3 * T + 0.25f - 0.45f));
                    TerrainSkinBuilder.Wet.Add(new Rect(6 * T + 0.2f, -137 * T - 0.25f, 70 * T - 0.4f, 1 * T + 0.25f + 0.1f));
                    TerrainSkinBuilder.Wet.Add(new Rect(131 * T + 0.2f, -137 * T - 0.25f, 62 * T - 0.4f, 1 * T + 0.25f + 0.1f));
                }
                if (gtm) TerrainSkinBuilder.Build(gtm, d.w, d.h, T, -d.skinSurfaceRow * T, d.scene, gtm.transform.parent);
                if (gtm)
                {
                    var ml = gtm.transform.parent.gameObject.AddComponent<MapLook>();
                    ml.key = d.scene; ml.widthTiles = d.w; ml.heightTiles = d.h; ml.tile = T; ml.surfaceY = -d.skinSurfaceRow * T;
                }
                GameMapLook.Build(par.transform.parent, -d.skinSurfaceRow * T, Camera.main);
                var zbt = GameObject.Find("ZoneBackdrop") ? GameObject.Find("ZoneBackdrop").transform : null;
                if (zbt && gtm) GameMapLook.PlaceForeground(zbt.GetComponent<ZoneBackdrop>(), gtm, d.w, d.h, T, -d.skinSurfaceRow * T);
                // (hero root / crystal pieces removed: they read as pasted blobs on the ledges)
                if (d.scene == "GameMap")
                {
                    // pools: the lip sits a little above the room floor, the basin (carved one tile deeper) holds the deep part
                    var pool = GameMapLook.AddWater(zbt, "Training", 12 * T - 0.3f, 74 * T + 0.3f, -136 * T - 0.1f, -137 * T, 0.12f); // in the pool between its banks, its surface just under the bank tops: no water slab lying on dry floor
                    GameMapLook.AddWaterfall(zbt, "Hall", 65.8f * T, 2.0f, -99 * T, -136 * T - 0.1f, pool);
                    GameMapLook.AddWater(zbt, "Valley", 145 * T - 0.3f, 175 * T + 0.3f, -136 * T - 0.1f, -137 * T, 0.12f);
                    GameMapLook.AddWater(zbt, "Stream", 10 * T, 18 * T, -42 * T - 0.38f, -45 * T, 0.1f, 0.55f);
                    GameMapLook.AddShaftLight(zbt, "Lift", 66 * T, -42 * T - 4f, 2.4f, 9f, new Color(1f, 0.95f, 0.75f, 0.32f)); // reaches well down the long shaft
                    GameMapLook.AddShaftLight(zbt, "Hatch", 139 * T, -42 * T, 2.4f, 4f, new Color(1f, 0.95f, 0.75f, 0.26f));
                    // soft cold light spilling down from the ceilings of the big cave rooms (mint and cyan, never yellow)
                    var caveMint = new Color(0.45f, 1f, 0.88f, 0.32f); var caveCyan = new Color(0.4f, 0.85f, 1f, 0.29f);
                    void CaveBeam(string n, float tx, float row, float bw, float len, Color col) => GameMapLook.AddShaftLight(zbt, "Cave " + n, tx * T, -row * T - len * 0.45f, bw * 0.85f, len * 1.15f, col);
                    CaveBeam("Descent Hall L", 54, 76, 2.2f, 5.5f, caveCyan); CaveBeam("Descent Hall R", 79, 76, 1.8f, 4.5f, caveMint);
                    CaveBeam("Waterfall Hall", 58, 104, 2.4f, 6.5f, caveMint); CaveBeam("Waterfall Hall R", 74, 107, 1.6f, 5f, caveCyan);
                    CaveBeam("Shrine", 113, 90, 2.6f, 6f, caveMint); CaveBeam("Shrine R", 130, 90, 1.8f, 5f, caveCyan);
                    CaveBeam("Training Hall", 24, 117, 2.6f, 7f, caveCyan); CaveBeam("Training Hall R", 44, 124, 2f, 5f, caveMint);
                    CaveBeam("Lower Passage", 98, 125, 2f, 4.5f, caveMint);
                    CaveBeam("Valley", 160, 110, 2.6f, 7f, caveMint); CaveBeam("Valley R", 178, 118, 2f, 6f, caveCyan);
                }
            }

            if (d.duel)
            {
                var duel = new GameObject("Duel").AddComponent<DuelDirector>();
                duel.parallax = par;
                duel.minX = 0; duel.maxX = d.w * T; duel.floorY = -15 * T; duel.levelBottom = -d.h * T;
                duel.playerX = d.sx * T;
            }
            else MakeStage(d, par, blocks);
            if (d.skinSurfaceRow >= 0)
            {
                GameMapLook.SkinPlatforms(-d.skinSurfaceRow * T);
                // bake the look once more from the finished scene (covers and platforms exist now)
                var mlk = Object.FindFirstObjectByType<MapLook>();
                if (mlk) MapLookBaker.Rebake(mlk);
            }
            if (d.scene == "GameMap")
            {
                var liftProp = GameObject.Find("Stage/Props/Prop 승강대 자리");
                var liftPlat = GameObject.Find("Level/Platforms/Plat 63,42");
                GameMapLook.WireLift(liftProp ? liftProp.transform : null, liftPlat ? liftPlat.GetComponent<OneWayPlatform>() : null, -42 * T, -97 * T);
                var bridge = GameObject.Find("Level/Platforms/Plat 9.5,42");
                if (bridge)
                {
                    // the painted footbridge is its deck, and it is solid: down + jump must not drop you into the stream
                    var ow = bridge.GetComponent<OneWayPlatform>();
                    if (ow) { ow.solid = true; ow.Configure(); if (ow.art) ow.art.enabled = false; }
                }
            }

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
            if (d.skinSurfaceRow >= 0)
            {
                // painted maps (Ori-style framing): no bobbing on jumps, the player a little higher on screen,
                // and room below the lowest rooms (the painted rock runs past the level edge)
                rig.holdJumpHeight = true; rig.orthoSize = 3.9f; rig.heightOffset = 1.1f; rig.bottomMargin = 2.0f; rig.levelBottom = -d.h * T - 2.0f;
            }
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
        static Parallax MakeParallax(Def d)
        {
            if (d.skinSurfaceRow < 0) return BuildParallax(d.theme, d.duel);
            // painted maps draw their own zone backdrop (GameMapLook); the bare Parallax keeps the director's theme hook
            var par = new GameObject("Parallax").AddComponent<Parallax>();
            par.theme = d.theme; par.light = true; par.levelTop = 0;
            return par;
        }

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

        /// <summary>
        /// Painted maps: break up the block-out's straight cave walls and ceilings so rooms read as
        /// caves. Floors and platform rows are never touched: ceilings sag in bumps only where a room
        /// is at least 8 tiles tall, walls bulge one tile only above head height of the floor below
        /// and where the space is at least 8 tiles wide, and upper room corners are rounded.
        /// </summary>
        static void Roughen(Tilemap tm, Def d)
        {
            int sr = Mathf.RoundToInt(d.skinSurfaceRow);
            var tile = tm.GetTile(new Vector3Int(0, -(d.h), 0)) ?? tm.GetTile(new Vector3Int(0, -(sr + 2), 0));
            bool S(int x, int y) => y >= 0 && (x < 0 || x >= d.w || y >= d.h || tm.HasTile(new Vector3Int(x, -(y + 1), 0)));
            void Set(int x, int y) { if (x > 0 && x < d.w - 1 && y > sr && y < d.h - 1) tm.SetTile(new Vector3Int(x, -(y + 1), 0), tile); }
            bool Kept(int x, int y) { foreach (var k in d.keeps) if (k.Contains(new Vector2Int(x, y))) return true; return false; }
            // a fill must leave at least six open tiles (2.4u, twice the player's height) above any floor beneath it
            bool Headroom(int x, int y)
            {
                for (int c = x - 2; c <= x + 2; c++) for (int k = 1; k <= 6; k++) if (S(c, y + k)) return false;
                // planks are floors too: a bump over one blocked the jump up through it
                foreach (var p in d.plats)
                    if (x >= p.x - 2 && x <= p.x + p.w + 2 && y < p.y && y >= p.y - 7) return false;
                return true;
            }
            int Clear(int x, int y, int dx, int dy, int max) { int n = 0; while (n < max && !S(x + dx * (n + 1), y + dy * (n + 1))) n++; return n; }
            float N(float x, float y) => Mathf.PerlinNoise(x * 0.23f + 11.3f, y * 0.23f + 5.7f);
            var add = new List<Vector2Int>();
            for (int y = sr + 2; y < d.h - 2; y++)
                for (int x = 1; x < d.w - 1; x++)
                {
                    if (!S(x, y)) continue;
                    // ceiling: empty below, a tall room under it
                    if (!S(x, y + 1) && Clear(x, y, 0, 1, 20) >= 8)
                    {
                        int n = Mathf.RoundToInt(N(x, y) * 3.2f - 0.6f);
                        for (int k = 1; k <= n; k++) add.Add(new Vector2Int(x, y + k));
                    }
                    // (walls stay straight: one-tile bulges made little ledges all over the cave walls)
                }
            // round the upper corners of rooms: a ceiling meeting a wall gets a 3-2-1 step fill
            for (int y = sr + 2; y < d.h - 2; y++)
                for (int x = 1; x < d.w - 1; x++)
                {
                    if (S(x, y)) continue;
                    foreach (int dx in new[] { 1, -1 })
                        if (S(x, y - 1) && S(x - dx, y) && Clear(x, y - 1, 0, 1, 20) >= 8 && Clear(x - dx, y, dx, 0, 12) >= 8)
                            for (int k = 0; k < 3; k++)
                                for (int j = 0; j < 3 - k; j++) add.Add(new Vector2Int(x + dx * j, y + k));
                }
            foreach (var c in add) if (!Kept(c.x, c.y) && Headroom(c.x, c.y)) Set(c.x, c.y);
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
            foreach (var c in d.carves)
            {
                int x0 = Mathf.RoundToInt(c.x), x1 = Mathf.RoundToInt(c.x + c.w), y0 = Mathf.RoundToInt(c.y), y1 = Mathf.RoundToInt(c.y + c.h);
                for (int cx = x0; cx < x1; cx++)
                    for (int ty = y0; ty < y1; ty++)
                        tm.SetTile(new Vector3Int(cx, -(ty + 1), 0), null);
            }
            if (d.skinSurfaceRow >= 0) Roughen(tm, d);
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
                if (b.plank)
                {
                    var art = StageArt.Child(go.transform, "Art", "prop_platform", "Terrain", 1);
                    art.drawMode = SpriteDrawMode.Tiled; art.tileMode = SpriteTileMode.Continuous;
                    float ph = art.sprite ? art.sprite.bounds.size.y : 0.48f;
                    art.size = new Vector2(b.w * T, ph);
                    art.transform.localPosition = new Vector3(0, OneWayPlatform.Thickness * 0.5f - ph, 0);
                    sb.showWhenOn.Add(art);
                    art.enabled = b.on;
                }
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
                z.boss = a.boss; z.opensGate = a.opensGate; z.endsRun = a.endsRun;
                if (a.switchOn != null)
                    foreach (var bid in a.switchOn)
                        if (blocks.TryGetValue(bid, out var sw)) z.switchOnDone.Add(sw); else Debug.LogWarning("[Game] arena block missing: " + bid);
                z.waves = ParseWaves(a.waves);
                if (a.reveal != null && pickups.TryGetValue(a.reveal, out var pk)) z.revealOnDone.Add(pk);
            }

            var gc = Group("Checkpoints");
            int ci = 0;
            foreach (var c in d.checks)
            {
                var cp = Child(gc, "Checkpoint " + ++ci, c.x, c.y).gameObject.AddComponent<Checkpoint>();
                cp.Rebuild();
                if (d.skinSurfaceRow < 0 || !GameMapLook.PlaceShrine(cp.transform, false, c.y > d.skinSurfaceRow + 1)) GreyboxShrine(cp.transform, false);
            }
            if (d.shrine.HasValue)
            {
                var sp = Child(root.transform, "Big Shrine", d.shrine.Value.x, d.shrine.Value.y).gameObject.AddComponent<ShrineSpot>();
                if (d.skinSurfaceRow < 0 || !GameMapLook.PlaceShrine(sp.transform, true, d.shrine.Value.y > d.skinSurfaceRow + 1)) GreyboxShrine(sp.transform, true);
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
                if (c.extra != null && c.extra.Length > 0)
                {
                    sc.extraBoxes = new Rect[c.extra.Length];
                    for (int k = 0; k < c.extra.Length; k++) { var wb = c.extra[k].InWorld; sc.extraBoxes[k] = new Rect(wb.xMin, wb.yMin, wb.Width, wb.Height); }
                }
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
                {
                    var at = Child(gpr, "Prop " + pr.name, pr.x, pr.y);
                    if (d.skinSurfaceRow < 0 || !GameMapLook.PlaceProp(at, pr.name)) GreyboxProp(at, pr.name, pr.w, pr.h, pr.solid);
                }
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

        class ArenaD { public string id, waves, reveal; public R trig; public float min, max, floor; public bool boss, opensGate, endsRun = true; public string[] switchOn; }
        class PickD { public string id, refId; public PickupKind kind; public float x, y; public bool hidden; }
        class JarD { public float x, y; public int souls; }
        class CoverD { public string id; public R box; public CoverStyle style; public R[] extra; }
        class FoeD { public EnemyKind kind; public float x, y; }
        class BlockD { public string id; public float x, y, w, h; public bool on, oneWay, plank; }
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
            /// <summary>Painted terrain (TerrainSkin) with the surface line at this tile row; negative keeps the plain tiles.</summary>
            public float skinSurfaceRow = -1;
            public string gate;
            public readonly List<PropD> props = new();
            public Vector2? shrine;
            public BambooD bamboo;
            public OathD oath;
            public readonly List<R> solids = new(), plats = new(), carves = new();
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
            /// <summary>Empty this box after the solids are laid (rooms cut into a filled underground).</summary>
            public void Carve(float x, float y, float w, float h) => carves.Add(B(x, y, w, h));
            /// <summary>Walkways the cave roughening never fills (landings, tunnel mouths).</summary>
            public void Keep(int x, int y, int w, int h) => keeps.Add(new RectInt(x, y, w, h));
            public readonly List<RectInt> keeps = new();
            /// <summary>One-way plank that is off (and hidden) until an arena switches it on.</summary>
            public void Plank(string id, float x, float y, float w) => blocks.Add(new BlockD { id = id, x = x, y = y, w = w, on = false, oneWay = true, plank = true });
            public void Block(string id, float x, float y, float w, float h, bool on = true) => blocks.Add(new BlockD { id = id, x = x, y = y, w = w, h = h, on = on });
            /// <summary>One-way block, off at the start (the bamboo bridge).</summary>
            public void Bridge(string id, float x, float y, float w) => blocks.Add(new BlockD { id = id, x = x, y = y, w = w, on = false, oneWay = true });

            /// <summary>Arena: trigger box, locked bounds and floor in tiles; waves "kind kind | kind" (one wave per |); reveal = hidden pickup id shown when cleared.</summary>
            public void Arena(string id, R trig, float min, float max, float floor, string waves, bool boss = false, bool opensGate = false, string reveal = null, bool endsRun = true, string[] switchOn = null)
                => arenas.Add(new ArenaD { id = id, trig = trig, min = min, max = max, floor = floor, waves = waves, boss = boss, opensGate = opensGate, reveal = reveal, endsRun = endsRun, switchOn = switchOn });
            public void Check(float x, float y) => checks.Add(new Vector2(x, y));
            public void ShrineAt(float x, float y) => shrine = new Vector2(x, y);
            public void Pick(string id, PickupKind kind, float x, float y, string refId = null, bool hidden = false) => picks.Add(new PickD { id = id, kind = kind, x = x, y = y, refId = refId, hidden = hidden });
            public void Jar(float x, float y, int souls) => jars.Add(new JarD { x = x, y = y, souls = souls });
            /// <summary>Secret cover over a box; extra boxes only shape the fake rock (steps for a sloped edge).</summary>
            public void Cover(string id, R box, CoverStyle style, params R[] extra) => covers.Add(new CoverD { id = id, box = box, style = style, extra = extra });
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
