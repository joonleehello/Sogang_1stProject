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
    /// Art/Characters/shieldman (Enemy_Shieldman_{anim}_{n}f_{cell}..png, 1000 px cells in one row) and
    /// writes Resources/Characters/shieldman.asset, then points the Monk (the shield soldier placed in
    /// GameMap and the stages) at it. Same rules as SwordsmanSheetBuilder: pivot on the feet, one unit =
    /// the character's height, SilhouetteSprite scales it to the enemy's in-game height.
    /// The sheet has one attack (attack1, 7 frames), so the red smash uses it too.
    /// </summary>
    public static class ShieldmanSheetBuilder
    {
        const string Dir = "Assets/Art/Characters/shieldman";
        const string SheetPath = "Assets/Resources/Characters/shieldman.asset";
        const string MonkPath = "Assets/Resources/Enemies/Monk.asset";

        /// <summary>Pixels per unit = the soldier's height in source pixels (crouched stance: helmet 407 px to feet 690 px).</summary>
        public const float Ppu = 285f;
        /// <summary>Feet anchor in every 1000 px cell: x 542 px (between the feet), y 310 px from the cell bottom.</summary>
        public static readonly Vector2 Pivot = new(0.542f, 0.31f);
        /// <summary>Strips up to 9000 px wide: imported at half size (cells ~455 px, the soldier ~130 px), about its size on a 1080p screen.</summary>
        public const int MaxSize = 4096;
        /// <summary>Death: frame 3 is the soldier down on one knee (the kneel pose of a sealed enemy).</summary>
        public const int KneelFrame = 3;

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
                sheet.anims.Add(new CharacterSheet.Anim { name = GameName(anim), body = sprites, rate = 1f });
                log.AppendLine($"{GameName(anim)} ({anim}): {sprites.Length} frames, {cols}x{rows} grid of {cw}x{ch}");
            }
            EditorUtility.SetDirty(sheet);

            // the shield soldier (EnemyKind.Monk) wears the new sheet
            var monk = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(MonkPath);
            if (monk)
            {
                monk.sheet = sheet; monk.sheetName = "shieldman";
                monk.kneelAnim = "death"; monk.kneelFrame = KneelFrame;
                foreach (var a in monk.attacks) if (a.anim == "atk2") a.anim = "atk1"; // no atk2 on this sheet
                EditorUtility.SetDirty(monk);
                log.AppendLine("Monk -> shieldman");
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[Game] shieldman sheet\n" + log);
            return log.ToString();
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
