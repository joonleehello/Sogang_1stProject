#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Game.Core;

namespace Game.EditorTools
{
    /// <summary>
    /// Tools/Game/Build Ultimate Art: slices the ultimate's effect (Art/Characters/ultimate, a cropped 0.33x copy
    /// of the team's 2500 px Player_ultimate_effect sheet made with RawSheetPrep) into
    /// Resources/Characters/ultimate_fx.asset, anim "fx". The player's own frames are the "ult" anim of the
    /// ronin sheet (chars.json, Build Character Sheets). Pixels per unit keep the effect at the player art's
    /// scale: the hero is ~344 px tall in the source and 1.32 u in game.
    /// </summary>
    public static class UltimateArtBuilder
    {
        const string FxPath = "Assets/Art/Characters/ultimate/Ultimate_fx_25f_806x764.png";
        const string SheetPath = "Assets/Resources/Characters/ultimate_fx.asset";
        const int Frames = 25, CellW = 806, CellH = 764, Cols = 5;
        /// <summary>344 source px = 1.32 u, and the sheet is the source at 0.33x.</summary>
        const float Ppu = 344f * 0.33f / 1.32f;
        /// <summary>Where the hand lands on the floor: x 800 of the 2441 px crop, floor 22 px above the crop bottom.</summary>
        static readonly Vector2 Pivot = new(800f / 2441f, 22f / 2314f);

        [MenuItem("Tools/Game/Build Ultimate Art")]
        public static string Build()
        {
            var imp = (TextureImporter)AssetImporter.GetAtPath(FxPath);
            if (!imp) throw new System.Exception("not imported yet: " + FxPath);
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = Ppu;
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = false;
            imp.alphaIsTransparency = true;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.maxTextureSize = 4096;
            imp.textureCompression = TextureImporterCompression.CompressedHQ;
            var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
            s.spriteMeshType = SpriteMeshType.FullRect;
            imp.SetTextureSettings(s);
            imp.GetSourceTextureWidthAndHeight(out _, out int texH);
            string baseName = Path.GetFileNameWithoutExtension(FxPath);
#pragma warning disable 618
            var metas = new SpriteMetaData[Frames];
            for (int i = 0; i < Frames; i++)
                metas[i] = new SpriteMetaData
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(i % Cols * CellW, texH - (i / Cols + 1) * CellH, CellW, CellH),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = Pivot,
                };
            imp.spritesheet = metas;
#pragma warning restore 618
            imp.SaveAndReimport();
            var sprites = AssetDatabase.LoadAllAssetsAtPath(FxPath).OfType<Sprite>()
                .OrderBy(x => int.Parse(x.name.Substring(x.name.LastIndexOf('_') + 1))).ToArray();
            var sheet = AssetDatabase.LoadAssetAtPath<CharacterSheet>(SheetPath);
            if (!sheet) { sheet = ScriptableObject.CreateInstance<CharacterSheet>(); AssetDatabase.CreateAsset(sheet, SheetPath); }
            sheet.painted = true;
            sheet.anims.Clear();
            sheet.anims.Add(new CharacterSheet.Anim { name = "fx", body = sprites });
            EditorUtility.SetDirty(sheet);
            AssetDatabase.SaveAssets();
            return $"ultimate fx: {sprites.Length} frames";
        }
    }
}
#endif
