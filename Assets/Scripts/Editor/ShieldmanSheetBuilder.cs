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
    /// Tools/Game/Build Shieldman Sheet: slices the team's hand-drawn shield soldier sheets in
    /// Art/Characters/shieldman (Enemy_Shieldman_{anim}_{n}f_{cell}..png, cells in one row) and
    /// writes Resources/Characters/shieldman.asset, then points the Monk (the shield soldier placed in
    /// GameMap and the stages) at it. Same rules as SwordsmanSheetBuilder: pivot on the feet, one unit =
    /// the character's height, SilhouetteSprite scales it to the enemy's in-game height.
    /// The team draws 1000 px cells; they are cropped to the 640x460 px window the soldier and his slashes
    /// use (x 200-840, y 240-700 of each cell), so every strip fits one texture at full resolution.
    /// fx/Enemy_Shieldman_{anim}_effect_..png holds the white slash art on the same cells: drawn white on
    /// the jab (atk1), filled red on the red smash (atk2) by Enemy.Draw.
    /// </summary>
    public static class ShieldmanSheetBuilder
    {
        const string Dir = "Assets/Art/Characters/shieldman";
        const string SheetPath = "Assets/Resources/Characters/shieldman.asset";
        const string MonkPath = "Assets/Resources/Enemies/Monk.asset";

        /// <summary>Pixels per unit = the soldier's height in source pixels (crouched stance: topknot 406 px to feet 616 px of the 1000 px cell).</summary>
        public const float Ppu = 210f;
        /// <summary>Feet anchor in every 640x460 cell: x 310 px (between the feet), y 84 px from the cell bottom.</summary>
        public static readonly Vector2 Pivot = new(310f / 640f, 84f / 460f);
        /// <summary>Strips up to 7040 px wide (death, 11 cells): imported at full size.</summary>
        public const int MaxSize = 8192;
        /// <summary>Death: frame 2 is the soldier down on one knee behind his shield (the kneel pose of a sealed enemy).</summary>
        public const int KneelFrame = 2;

        static string GameName(string anim) => anim switch { "attack1" => "atk1", "attack2" => "atk2", "walk" => "run", _ => anim };

        [MenuItem("Tools/Game/Build Shieldman Sheet")]
        public static string Build()
        {
            var sheet = AssetDatabase.LoadAssetAtPath<CharacterSheet>(SheetPath);
            if (!sheet) { sheet = ScriptableObject.CreateInstance<CharacterSheet>(); AssetDatabase.CreateAsset(sheet, SheetPath); }
            sheet.painted = true;    // finished colour art
            sheet.facesLeft = false; // these drawings face right (attack1 lunges right)
            sheet.anims.Clear();
            var log = new System.Text.StringBuilder();
            var re = new Regex(@"^Enemy_Shieldman_([a-z0-9]+)_(\d+)f_(\d+)x(\d+)", RegexOptions.IgnoreCase);
            foreach (var path in Directory.GetFiles(Dir, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p))
            {
                var m = re.Match(Path.GetFileName(path));
                if (!m.Success) { log.AppendLine("skip " + path); continue; }
                string anim = m.Groups[1].Value.ToLowerInvariant();
                int n = int.Parse(m.Groups[2].Value), cw = int.Parse(m.Groups[3].Value), ch = int.Parse(m.Groups[4].Value);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (!imp) throw new System.Exception("not imported yet: " + path);
                imp.GetSourceTextureWidthAndHeight(out int w, out int h);
                int cols = w / cw, rows = h / ch;
                if (w % cw != 0 || h % ch != 0 || cols * rows < n)
                    throw new System.Exception($"{path}: {w}x{h} does not hold {n} cells of {cw}x{ch}");
                Slice(imp, path, n, cw, ch, cols, h);
                var sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                    .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
                var fx = SliceFx(anim, n, log);
                sheet.anims.Add(new CharacterSheet.Anim { name = GameName(anim), body = sprites, fx = fx, rate = 1f });
                log.AppendLine($"{GameName(anim)} ({anim}): {sprites.Length} frames, {cols}x{rows} grid of {cw}x{ch}, fx {fx.Length}");
            }
            EditorUtility.SetDirty(sheet);

            // the shield soldier (EnemyKind.Monk) wears the new sheet
            var monk = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(MonkPath);
            if (monk)
            {
                monk.sheet = sheet; monk.sheetName = "shieldman";
                monk.kneelAnim = "death"; monk.kneelFrame = KneelFrame;
                EditorUtility.SetDirty(monk);
                log.AppendLine("Monk -> shieldman");
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Game] shieldman sheet\n" + log);
            return log.ToString();
        }

        /// <summary>White slash overlay for one animation (fx/Enemy_Shieldman_{anim}_effect_..png), sliced like the body.</summary>
        static Sprite[] SliceFx(string anim, int bodyFrames, System.Text.StringBuilder log)
        {
            string fxDir = Dir + "/fx";
            if (!Directory.Exists(fxDir)) return new Sprite[0];
            var re = new Regex($@"^Enemy_Shieldman_{anim}_effect_(\d+)f_(\d+)x(\d+)", RegexOptions.IgnoreCase);
            foreach (var path in Directory.GetFiles(fxDir, "*.png").Select(p => p.Replace('\\', '/')).OrderBy(p => p))
            {
                var m = re.Match(Path.GetFileName(path));
                if (!m.Success) continue;
                int n = int.Parse(m.Groups[1].Value), cw = int.Parse(m.Groups[2].Value), ch = int.Parse(m.Groups[3].Value);
                if (n != bodyFrames) throw new System.Exception($"{path}: {n} effect frames for {bodyFrames} body frames");
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                if (!imp) throw new System.Exception("not imported yet: " + path);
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

#pragma warning disable 618 // TextureImporter.spritesheet, as the other sheet builders
        static void Slice(TextureImporter imp, string path, int n, int cw, int ch, int cols, int texH)
        {
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = Ppu;
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = MaxSize;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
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
