#if UNITY_EDITOR
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Game.Core;

namespace Game.EditorTools
{
    /// <summary>
    /// Tools/Game/Build Swordsman Sheet: slices the team's hand-drawn swordsman sheets in
    /// Art/Characters/swordsman (Enemy_Swardman_{anim}_{n}f_{cell}..png) on an exact cell grid and
    /// writes Resources/Characters/swordsman.asset. Cell size and frame count come from the file
    /// name and are checked against the picture size; the grid is read left to right, top to bottom.
    /// Same rules as the other character sheets (AssetBuilder.Slice): pivot on the feet, one unit =
    /// the character's full height, SilhouetteSprite scales it to the enemy's in-game height.
    /// </summary>
    public static class SwordsmanSheetBuilder
    {
        const string Dir = "Assets/Art/Characters/swordsman";
        const string SheetPath = "Assets/Resources/Characters/swordsman.asset";

        // Tunables (see the summary of the change for how they were measured)
        /// <summary>Pixels per unit = the character's height in source pixels (feet 322 px to the top of the topknot ~670 px).</summary>
        public const float Ppu = 350f;
        /// <summary>Feet anchor inside every 1000 px cell: x 506 px, y 322 px from the cell bottom.</summary>
        public static readonly Vector2 Pivot = new(0.506f, 0.322f);
        /// <summary>The 8000 px sheets are imported at half size (cells 512 px, character ~180 px): about its size on a 1080p screen.</summary>
        public const int MaxSize = 4096;
        /// <summary>Wider strips (walk: 22 frames = 22000 px) get Unity's largest size, or 4096 would leave ~65 px per character.</summary>
        public const int MaxSizeWide = 16384;

        /// <summary>
        /// Walk frame-rate multiplier. Enemy.AI advances "run" by distance walked (9 fps per 2 u at walking pace),
        /// tuned for short run cycles; 22 frames need about 4.5x so one cycle covers ~1.1 u and the feet do not slide.
        /// </summary>
        public const float WalkRate = 4.5f;

        // sheet file anim -> game anim name used by Enemy.AI (atk1/atk2 like the other sheets; the walk plays as "run")
        static string GameName(string anim) => anim switch { "attack1" => "atk1", "attack2" => "atk2", "walk" => "run", _ => anim };

        [MenuItem("Tools/Game/Build Swordsman Sheet")]
        public static string Build()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<CharacterSheet>(SheetPath);
            if (!sheet) { sheet = ScriptableObject.CreateInstance<CharacterSheet>(); AssetDatabase.CreateAsset(sheet, SheetPath); }
            sheet.painted = true;   // finished colour art: drawn as painted, like the player
            sheet.facesLeft = true; // the drawings face left
            sheet.anims.Clear();
            var log = new System.Text.StringBuilder();
            var re = new Regex(@"^Enemy_Swardman_([a-z0-9]+)_(\d+)f_(\d+)x(\d+)", RegexOptions.IgnoreCase);
            foreach (var path in Directory.GetFiles(Dir, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p))
            {
                var m = re.Match(Path.GetFileName(path));
                if (!m.Success) { log.AppendLine("skip " + path); continue; }
                string anim = m.Groups[1].Value.ToLowerInvariant();
                int n = int.Parse(m.Groups[2].Value), cw = int.Parse(m.Groups[3].Value), ch = int.Parse(m.Groups[4].Value);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.GetSourceTextureWidthAndHeight(out int w, out int h);
                int cols = w / cw, rows = h / ch;
                if (w % cw != 0 || h % ch != 0 || cols * rows < n)
                    throw new System.Exception($"{path}: {w}x{h} does not hold {n} cells of {cw}x{ch}");
                Slice(imp, path, n, cw, ch, cols, h);
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
                float rate = anim == "walk" ? WalkRate : 1f;
                var fx = SliceFx(anim, n, log);
                sheet.anims.Add(new CharacterSheet.Anim { name = GameName(anim), body = sprites, fx = fx, rate = rate });
                log.AppendLine($"{GameName(anim)} ({anim}): {sprites.Length} frames, {cols}x{rows} grid of {cw}x{ch} ({w}x{h}), import max {imp.maxTextureSize}, rate {rate}");
            }
            EditorUtility.SetDirty(sheet);
            AssetDatabase.SaveAssets();
            Debug.Log("[Game] swordsman sheet\n" + log);
            return log.ToString();
        }

        /// <summary>
        /// Effect overlay for one animation: fx/Enemy_Swardman_{anim}_effect_{n}f_{cell}..png, the team's white
        /// slash art drawn on the same 1000 px cells, so it is sliced exactly like the body and lines up with it.
        /// Drawn on top of the body during the attack's active frames (red attacks fill it red).
        /// </summary>
        static Sprite[] SliceFx(string anim, int bodyFrames, System.Text.StringBuilder log)
        {
            string fxDir = Dir + "/fx";
            if (!Directory.Exists(fxDir)) return new Sprite[0];
            var re = new Regex($@"^Enemy_Swardman_{anim}_effect_(\d+)f_(\d+)x(\d+)", RegexOptions.IgnoreCase);
            foreach (var path in Directory.GetFiles(fxDir, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p))
            {
                var m = re.Match(Path.GetFileName(path));
                if (!m.Success) continue;
                int n = int.Parse(m.Groups[1].Value), cw = int.Parse(m.Groups[2].Value), ch = int.Parse(m.Groups[3].Value);
                if (n != bodyFrames) throw new System.Exception($"{path}: {n} effect frames for {bodyFrames} body frames");
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.GetSourceTextureWidthAndHeight(out int w, out int h);
                int cols = w / cw;
                if (w % cw != 0 || h % ch != 0 || cols * (h / ch) < n)
                    throw new System.Exception($"{path}: {w}x{h} does not hold {n} cells of {cw}x{ch}");
                Slice(imp, path, n, cw, ch, cols, h);
                log.AppendLine($"  fx: {Path.GetFileName(path)}");
                return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
            }
            return new Sprite[0];
        }

#pragma warning disable 618 // TextureImporter.spritesheet, as AssetBuilder.Slice
        static void Slice(TextureImporter imp, string path, int n, int cw, int ch, int cols, int texH)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = Ppu;
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.GetSourceTextureWidthAndHeight(out int srcW, out int srcH);
            imp.maxTextureSize = Mathf.Max(srcW, srcH) > 8192 ? MaxSizeWide : MaxSize;
            imp.textureCompression = TextureImporterCompression.CompressedHQ; // BC7 on desktop: keeps the brush edges
            var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect; // whole cells: every frame has the same size and anchor
            imp.SetTextureSettings(s);
            string baseName = Path.GetFileNameWithoutExtension(path);
            var metas = new SpriteMetaData[n];
            for (int i = 0; i < n; i++)
                metas[i] = new SpriteMetaData
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(i % cols * cw, texH - (i / cols + 1) * ch, cw, ch),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = Pivot,
                };
            imp.spritesheet = metas;
            imp.SaveAndReimport();
        }
#pragma warning restore 618
    }
}
#endif
