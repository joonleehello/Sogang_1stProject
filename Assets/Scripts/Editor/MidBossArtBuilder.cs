#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Game.Core;
using Game.Enemies;

namespace Game.EditorTools
{
    /// <summary>
    /// Tools/Game/Build Mid Boss Art: the team's ronin (Lonin) sheets for the mid boss in Arena M and the
    /// masked hermit for the ultimate NPC in the bottom-right valley (WraithEncounter).
    ///
    /// The source strips (1000 px cells, the character only ~200-350 px of it) were cropped to a fixed window
    /// per character so they stay sharp without huge textures: Art/Characters/lonin (560x320 cells, body and
    /// fx/…_effect cropped with the same window so they line up) and Art/Characters/npc_ult (300x390 cells).
    /// Cell size and frame count come from the file name, like SwordsmanSheetBuilder.
    ///
    /// · lonin: writes Resources/Characters/lonin.asset and points Enemies/Boss.asset at it, with the attack
    ///   frames remapped (see <see cref="Remap"/>). The attack strips have the white slash painted in; the
    ///   effect strips are the same pixels, laid over them: white for normal attacks, filled red for red ones.
    /// · npc_ult: slices the idle strip (sprites are assigned to WraithEncounter.idleFrames in the scene).
    /// </summary>
    public static class MidBossArtBuilder
    {
        const string LoninDir = "Assets/Art/Characters/lonin";
        const string LoninSheet = "Assets/Resources/Characters/lonin.asset";
        const string BossPath = "Assets/Resources/Enemies/Boss.asset";
        public const string NpcIdlePath = "Assets/Art/Characters/npc_ult/NpcUlt_idle_24f_300x390.png";
        public const string NpcPortraitPath = "Assets/Art/Portraits/portrait_npc_ult.png";

        /// <summary>Ronin height in source pixels (hat top ~602 px to feet 396 px of the 1000 px cell).</summary>
        public const float LoninPpu = 206f;
        /// <summary>Feet anchor in the cropped 560x320 cell (crop window x 330, y 380 of the source cell; feet at 505, 396).</summary>
        public static readonly Vector2 LoninPivot = new(0.3125f, 0.05f);
        /// <summary>Death: frame 3 is down on one knee (the kneel pose of a sealed enemy).</summary>
        public const int LoninKneelFrame = 3;

        /// <summary>Hermit height in source pixels (feet 326 px to the topknot 678 px): ~1.5 u tall at scale 1.</summary>
        public const float NpcPpu = 235f;
        /// <summary>Feet anchor in the cropped 300x390 cell (crop x 340, y 310; feet centred at 490, 326).</summary>
        public static readonly Vector2 NpcPivot = new(0.5f, 0.041f);

        // sheet file anim -> game anim. The boss also uses atk3 (thrust, kunai, spikes): the attack2 strip doubles for it.
        static string GameName(string anim) => anim switch { "attack1" => "atk1", "attack2" => "atk2", _ => anim };

        [MenuItem("Tools/Game/Build Mid Boss Art")]
        public static string Build()
        {
            var log = new System.Text.StringBuilder();
            BuildLonin(log);
            BuildNpc(log);
            AssetDatabase.SaveAssets();
            Debug.Log("[Game] mid boss art\n" + log);
            return log.ToString();
        }

        static void BuildLonin(System.Text.StringBuilder log)
        {
            var sheet = AssetDatabase.LoadAssetAtPath<CharacterSheet>(LoninSheet);
            if (!sheet) { sheet = ScriptableObject.CreateInstance<CharacterSheet>(); AssetDatabase.CreateAsset(sheet, LoninSheet); }
            sheet.painted = true;    // finished colour art
            sheet.facesLeft = false; // the slashes go to the right
            sheet.anims.Clear();
            var re = new Regex(@"^Lonin_([a-z0-9]+)_(\d+)f_(\d+)x(\d+)", RegexOptions.IgnoreCase);
            var bodies = new System.Collections.Generic.Dictionary<string, Sprite[]>();
            var fxs = new System.Collections.Generic.Dictionary<string, Sprite[]>();
            foreach (var path in Directory.GetFiles(LoninDir, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p))
            {
                var m = re.Match(Path.GetFileName(path));
                if (!m.Success) { log.AppendLine("skip " + path); continue; }
                string anim = m.Groups[1].Value.ToLowerInvariant();
                int n = int.Parse(m.Groups[2].Value), cw = int.Parse(m.Groups[3].Value), ch = int.Parse(m.Groups[4].Value);
                bodies[anim] = Slice(path, n, cw, ch, LoninPpu, LoninPivot);
                string fxPath = $"{LoninDir}/fx/Lonin_{anim}_effect_{n}f_{cw}x{ch}.png";
                if (File.Exists(fxPath)) fxs[anim] = Slice(fxPath, n, cw, ch, LoninPpu, LoninPivot);
            }
            if (!bodies.TryGetValue("recover", out var recover) || recover.Length == 0)
                throw new System.Exception($"{LoninDir}/Lonin_recover_1f_*.png missing (attack1 frame 5 with the slash removed)");
            foreach (var (anim, body) in bodies)
            {
                if (anim == "recover") continue;
                fxs.TryGetValue(anim, out var fx);
                fx ??= new Sprite[0];
                if (anim is "attack1" or "attack2")
                {
                    // The attack strips carry the slash painted into frames 4-5 and the _effect strip is exactly
                    // those pixels: drawn on the same cell, unscaled (fxBounds 0), it lies over the painted slash
                    // (white as painted, red attacks fill it red). Frame 6 is the clean recovery pose, so the
                    // slash is gone once the blade is (the attack2 slash crosses the body, so both share attack1's).
                    var b = body.Concat(recover).ToArray();
                    var f = fx.Concat(new Sprite[] { null }).ToArray();
                    sheet.anims.Add(new CharacterSheet.Anim { name = GameName(anim), body = b, fx = f, rate = 1f });
                    if (anim == "attack2") sheet.anims.Add(new CharacterSheet.Anim { name = "atk3", body = b, fx = f, rate = 1f });
                    log.AppendLine($"{GameName(anim)} ({anim}): {body.Length} frames + recover, fx {fx.Length}");
                    continue;
                }
                sheet.anims.Add(new CharacterSheet.Anim { name = GameName(anim), body = body, fx = fx, rate = 1f });
                log.AppendLine($"{GameName(anim)} ({anim}): {body.Length} frames");
            }
            EditorUtility.SetDirty(sheet);

            var boss = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(BossPath);
            if (!boss) { log.AppendLine("Boss.asset not found"); return; }
            boss.sheet = sheet; boss.sheetName = "lonin";
            boss.height = Height;
            boss.kneelAnim = "death"; boss.kneelFrame = LoninKneelFrame;
            foreach (var a in boss.attacks) Remap(a);
            EditorUtility.SetDirty(boss);
            log.AppendLine($"Boss -> lonin, height {Height}");
        }

        /// <summary>
        /// In-game height: the painted slash reaches ~1.7 ronin heights ahead, so at 1.6 u it ends where the
        /// blade boxes do (reach x1 2.5-2.7 u). Kept in step with EnemyTable (Boss).
        /// </summary>
        public const float Height = 1.6f;

        /// <summary>
        /// Attack frames (7: wind-up 0-3, the painted slash 4-5, clean recovery 6). Blade attacks swing on 4-5
        /// and recover on 6; the throws (no slash) release on the recovery pose. Kept in step with EnemyTable (Boss).
        /// </summary>
        public static void Remap(EnemyAttack a)
        {
            a.wf = new Vector2Int(a.id == "sweep3" ? 2 : 0, 3);
            a.af = a.noFx ? new Vector2Int(6, 6) : new Vector2Int(4, 5);
            a.rf = new Vector2Int(6, 6);
            a.fxBounds = Vector4.zero; // the effect lies exactly over the painted slash
        }

        static void BuildNpc(System.Text.StringBuilder log)
        {
            var idle = Slice(NpcIdlePath, 24, 300, 390, NpcPpu, NpcPivot);
            log.AppendLine($"npc idle: {idle.Length} frames");

            // the portrait: one sprite, imported like the other dialogue portraits
            var src = (TextureImporter)AssetImporter.GetAtPath("Assets/Art/Portraits/portrait_wraith.png");
            var imp = (TextureImporter)AssetImporter.GetAtPath(NpcPortraitPath);
            if (!imp) throw new System.Exception("not imported yet: " + NpcPortraitPath);
            if (src)
            {
                var s = new TextureImporterSettings(); src.ReadTextureSettings(s); imp.SetTextureSettings(s);
                imp.maxTextureSize = src.maxTextureSize; imp.textureCompression = src.textureCompression;
            }
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Single;
            imp.SaveAndReimport();
            log.AppendLine("npc portrait: " + NpcPortraitPath);
        }

#pragma warning disable 618 // TextureImporter.spritesheet, as AssetBuilder.Slice
        static Sprite[] Slice(string path, int n, int cw, int ch, float ppu, Vector2 pivot)
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (!imp) throw new System.Exception("not imported yet: " + path);
            imp.GetSourceTextureWidthAndHeight(out int w, out int h);
            int cols = w / cw;
            if (w % cw != 0 || h % ch != 0 || cols * (h / ch) < n)
                throw new System.Exception($"{path}: {w}x{h} does not hold {n} cells of {cw}x{ch}");
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = ppu;
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 4096; // the cropped strips are all under 4096 px: imported at full size
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect; // whole cells: every frame has the same size and anchor
            imp.SetTextureSettings(s);
            string baseName = Path.GetFileNameWithoutExtension(path);
            var metas = new SpriteMetaData[n];
            for (int i = 0; i < n; i++)
                metas[i] = new SpriteMetaData
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(i % cols * cw, h - (i / cols + 1) * ch, cw, ch),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = pivot,
                };
            imp.spritesheet = metas;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(sp => int.Parse(sp.name.Substring(sp.name.LastIndexOf('_') + 1))).ToArray();
        }
#pragma warning restore 618
    }
}
#endif
