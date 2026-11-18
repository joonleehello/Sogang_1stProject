#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Game.Core;
using Game.Enemies;
using Game.FinalBoss;
using Game.Stages;

namespace Game.EditorTools
{
    /// <summary>
    /// Tools/Game/Final Boss: builds everything the final boss needs from new files only.
    ///  · Build Assets: slices Art/Characters/finalboss (cropped, downscaled copies of the team's
    ///    2000 px sheets, laid out by finalboss.json; RawSheetPrep makes them) into
    ///    Resources/Characters/finalboss.asset, and writes Resources/FinalBoss/FinalBoss.asset.
    ///  · Build Training Scene: copies Scenes/Duel.unity to Scenes/FinalBossTraining.unity and swaps
    ///    the copy's DuelDirector for a FinalBossArena (the Duel scene itself is untouched).
    /// </summary>
    public static class FinalBossBuilder
    {
        const string ArtDir = "Assets/Art/Characters/finalboss";
        const string SheetPath = "Assets/Resources/Characters/finalboss.asset";
        const string DefDir = "Assets/Resources/FinalBoss";
        const string DefPath = DefDir + "/FinalBoss.asset";
        const string DuelScene = "Assets/Scenes/Duel.unity";
        const string TrainingScene = "Assets/Scenes/FinalBossTraining.unity";

        /// <param name="fx">Effect overlays (white slash art) per animation, cut the same way as the body so they line up.</param>
        [System.Serializable] class Layout { public float ppu; public bool facesLeft, painted; public List<AnimLayout> anims, fx; public List<Derived> derived; }
        /// <summary>
        /// An animation cut from another one's frames (body and fx): frame i = source frame i * step. The brain's
        /// "rise" (the new appear, every other frame) and "atk2" (the power attack, every other frame) are made this
        /// way, so they always show the same art as their source sheet instead of an older cut of it.
        /// </summary>
        [System.Serializable] class Derived { public string name, source; public int step = 1; }
        /// <param name="firstFrame">fx only: the animation frame the sheet's first cell belongs to (a sheet may cover just a few frames).</param>
        [System.Serializable] class AnimLayout { public string name, file; public int frames, cellW, cellH, cols, firstFrame; public float pivotX, pivotY; }

        /// <summary>Walk frame-rate multiplier on the AI's 12 fps: 58 frames at 2.5x = 30 fps, a slow ~1.9 s stride cycle.</summary>
        const float WalkRate = 2.5f;

        [MenuItem("Tools/Game/Final Boss/Build Assets")]
        public static string BuildAssets()
        {
            var log = new System.Text.StringBuilder();
            var layout = JsonUtility.FromJson<Layout>(File.ReadAllText(ArtDir + "/finalboss.json"));
            var sheet = AssetDatabase.LoadAssetAtPath<CharacterSheet>(SheetPath);
            if (!sheet) { sheet = ScriptableObject.CreateInstance<CharacterSheet>(); AssetDatabase.CreateAsset(sheet, SheetPath); }
            sheet.painted = layout.painted;
            sheet.facesLeft = layout.facesLeft;
            sheet.anims.Clear();
            foreach (var a in layout.anims)
            {
                string path = ArtDir + "/" + a.file;
                Slice(path, a, layout.ppu);
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
                sheet.anims.Add(new CharacterSheet.Anim { name = a.name, body = sprites, rate = a.name == "run" ? WalkRate : 1f });
                log.AppendLine($"{a.name}: {sprites.Length} frames ({a.file})");
            }
            if (layout.fx != null)
                foreach (var f in layout.fx)
                {
                    var anim = sheet.anims.Find(x => x.name == f.name);
                    if (anim == null) { log.AppendLine($"fx {f.name}: no such animation, skipped"); continue; }
                    string path = ArtDir + "/" + f.file;
                    Slice(path, f, layout.ppu);
                    var cells = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                        .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
                    // indexed by animation frame; frames without art stay empty (nothing drawn)
                    anim.fx = new Sprite[Mathf.Max(anim.body.Length, f.firstFrame + cells.Length)];
                    for (int i = 0; i < cells.Length; i++) anim.fx[f.firstFrame + i] = cells[i];
                    log.AppendLine($"{f.name} fx: {cells.Length} cells from frame {f.firstFrame} ({f.file})");
                }
            if (layout.derived != null)
                foreach (var dv in layout.derived)
                {
                    var src = sheet.anims.Find(x => x.name == dv.source);
                    if (src == null) throw new System.Exception($"derived {dv.name}: no source animation {dv.source}");
                    int step = Mathf.Max(1, dv.step), n = (src.body.Length + step - 1) / step;
                    var body = new Sprite[n]; var fx = new Sprite[src.fx.Length > 0 ? n : 0];
                    for (int i = 0; i < n; i++)
                    {
                        body[i] = src.body[i * step];
                        if (fx.Length > 0 && i * step < src.fx.Length) fx[i] = src.fx[i * step];
                    }
                    sheet.anims.Add(new CharacterSheet.Anim { name = dv.name, body = body, fx = fx, rate = src.rate });
                    log.AppendLine($"{dv.name}: {n} frames = {dv.source} every {step}");
                }
            EditorUtility.SetDirty(sheet);

            if (!AssetDatabase.IsValidFolder(DefDir)) AssetDatabase.CreateFolder("Assets/Resources", "FinalBoss");
            var d = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(DefPath);
            if (!d) { d = ScriptableObject.CreateInstance<EnemyDefinition>(); AssetDatabase.CreateAsset(d, DefPath); FillDefinition(d); }
            d.sheet = sheet; d.sheetName = "finalboss";
            EditorUtility.SetDirty(d);
            AssetDatabase.SaveAssets();
            log.AppendLine("definition: " + DefPath);
            Debug.Log("[Game] final boss assets\n" + log);
            return log.ToString();
        }

        /// <summary>First-time numbers. Edit the asset in the Inspector afterwards; rebuilding keeps them.</summary>
        static void FillDefinition(EnemyDefinition d)
        {
            d.kind = EnemyKind.Boss;          // boss rules: armour, knots, boss bar, execution
            d.height = 4.5f;          // 2.5 -> 3.0 -> 4.5 (feedback: more presence)
            d.idleFps = 12;
            d.kneelAnim = "death"; d.kneelFrame = 1;
            d.hp = 120;                       // per knot; the seal gauge is the usual way in
            d.speed = 1.5f;
            d.req = new List<int> { 5, 5 };
            d.pref = 1.7f;
            d.cooldown = new Vector2(0.6f, 1.1f);
            d.parriedTime = 0.75f;
            d.knockResist = 0.3f;
            d.armorAll = true;
            d.souls = 0;
            d.engageRange = 14f;
            d.evades = false;
            d.reactionDelay = 0.1f; d.eliteReactionDelay = 0.07f; d.repeatWeight = 0.35f; d.attackSpacing = 0.18f;
            // the only "ordinary" attack: the poise counter after a fourth unanswered hit (weight 0 = never picked on its own)
            d.attacks = new List<EnemyAttack>
            {
                new()
                {
                    id = "counter", red = false, wind = 0.34f, act = 0.14f, rec = 0.6f,
                    reach = new Vector4(-0.54f, 4.14f, 0f, 4.14f), dmg = 14, lunge = 2.2f,
                    anim = "atk1", wf = new Vector2Int(3, 6), af = new Vector2Int(7, 8), rf = new Vector2Int(9, 10),
                    range = new Vector2(0f, 4.68f), weight = 0f,
                },
            };
        }

#pragma warning disable 618 // TextureImporter.spritesheet, as the other sheet builders
        static void Slice(string path, AnimLayout a, float ppu)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!imp) throw new System.Exception("not imported yet: " + path);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.GetSourceTextureWidthAndHeight(out int texW, out int texH);
            // never downscaled on import: the power sheet is 7630 px wide
            imp.maxTextureSize = Mathf.Max(texW, texH) > 4096 ? 8192 : 4096;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(s);
            string baseName = Path.GetFileNameWithoutExtension(path);
            var metas = new SpriteMetaData[a.frames];
            for (int i = 0; i < a.frames; i++)
                metas[i] = new SpriteMetaData
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(i % a.cols * a.cellW, texH - (i / a.cols + 1) * a.cellH, a.cellW, a.cellH),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = new Vector2(a.pivotX, a.pivotY),
                };
            imp.spritesheet = metas;
            imp.SaveAndReimport();
        }
#pragma warning restore 618

        [MenuItem("Tools/Game/Final Boss/Build Training Scene")]
        public static string BuildTrainingScene()
        {
            if (!File.Exists(TrainingScene) && !AssetDatabase.CopyAsset(DuelScene, TrainingScene))
                throw new System.Exception("could not copy " + DuelScene);
            var scene = EditorSceneManager.OpenScene(TrainingScene, OpenSceneMode.Single);
            var duel = Object.FindAnyObjectByType<DuelDirector>();
            var arena = Object.FindAnyObjectByType<FinalBossArena>();
            if (duel)
            {
                var go = duel.gameObject;
                var parallax = duel.parallax;
                Object.DestroyImmediate(duel);
                if (!arena) arena = go.AddComponent<FinalBossArena>();
                arena.parallax = parallax;
                go.name = "FinalBossArena";
            }
            if (!arena) arena = new GameObject("FinalBossArena").AddComponent<FinalBossArena>();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "saved " + TrainingScene;
        }
    }
}
#endif
