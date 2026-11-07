#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Game.Core;

namespace Game.EditorTools
{
    /// <summary>
    /// Rebuilds generated assets from the files on disk. Re-run after replacing art or sounds:
    /// Tools/Game/Build All Assets.
    /// - Character sheets: Art/Characters/&lt;char&gt;/&lt;anim&gt;.png (+ _fx), frame grids sliced by chars.json into
    ///   Resources/Characters/&lt;char&gt;.asset. Frame size, feet pivot and height come from chars.json.
    /// - Sfx bank: Audio/Sfx/*.ogg grouped by name (swing_3 -> group "swing") into Resources/SfxBank.asset.
    /// - Materials and tuning assets in Resources.
    /// </summary>
    public static class AssetBuilder
    {
        const string Root = "Assets";

        [MenuItem("Tools/Game/Build All Assets", priority = 0)]
        public static void BuildAll()
        {
            BuildMaterials();
            BuildArtImport();
            BuildCharacterSheets();
            BuildSfxBank();
            BuildTuning();
            BuildIconSet();
            BuildFonts();
            AssetDatabase.SaveAssets();
            Debug.Log("[Game] assets built");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var a = AssetDatabase.LoadAssetAtPath<T>(path);
            if (a) return a;
            EnsureFolder(Path.GetDirectoryName(path).Replace('\\', '/'));
            a = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(a, path);
            return a;
        }

        [MenuItem("Tools/Game/Build Materials")]
        public static void BuildMaterials()
        {
            EnsureFolder(Root + "/Resources");
            foreach (var (name, shader) in new[] { ("SilhouetteFill", "Game/SilhouetteFill"), ("VertexColor", "Game/VertexColor"), ("SpriteGradient", "Game/SpriteGradient"), ("SpriteAdditive", "Game/SpriteAdditive") })
            {
                string p = $"{Root}/Resources/{name}.mat";
                var sh = Shader.Find(shader);
                if (!sh) { Debug.LogError("shader missing: " + shader); continue; }
                var m = AssetDatabase.LoadAssetAtPath<Material>(p);
                if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); } else m.shader = sh;
            }
            AddBloomFeature();
            AddPauseGreyFeature();
        }

        /// <summary>Puts the pause menu's edge-in grey (<see cref="Game.Rendering.PauseGreyFeature"/>) on the PC renderer once.</summary>
        public static void AddPauseGreyFeature()
        {
            const string path = "Assets/Settings/PC_Renderer.asset";
            var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.ScriptableRendererData>(path);
            if (!data) { Debug.LogWarning("[Game] " + path + " not found; add PauseGreyFeature to the renderer by hand"); return; }
            var f = data.rendererFeatures.Find(x => x is Game.Rendering.PauseGreyFeature) as Game.Rendering.PauseGreyFeature;
            if (!f)
            {
                f = ScriptableObject.CreateInstance<Game.Rendering.PauseGreyFeature>();
                f.name = "PauseGrey";
                AssetDatabase.AddObjectToAsset(f, data);
                data.rendererFeatures.Add(f);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long id);
                var so = new SerializedObject(data);
                var map = so.FindProperty("m_RendererFeatureMap");
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            f.shader = Shader.Find("Hidden/Game/PauseGrey");
            f.SetActive(true);
            data.SetDirty();
            EditorUtility.SetDirty(f);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        /// <summary>Puts the prototype bloom (<see cref="Game.Rendering.PhaserBloomFeature"/>) on the PC renderer once.</summary>
        static void AddBloomFeature()
        {
            const string path = "Assets/Settings/PC_Renderer.asset";
            var data = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.ScriptableRendererData>(path);
            if (!data) { Debug.LogWarning("[Game] " + path + " not found; add PhaserBloomFeature to the renderer by hand"); return; }
            var f = data.rendererFeatures.Find(x => x is Game.Rendering.PhaserBloomFeature) as Game.Rendering.PhaserBloomFeature;
            if (!f)
            {
                f = ScriptableObject.CreateInstance<Game.Rendering.PhaserBloomFeature>();
                f.name = "PhaserBloom";
                AssetDatabase.AddObjectToAsset(f, data);
                data.rendererFeatures.Add(f);
                // the renderer keeps a parallel id map next to the list; without it the feature drops on reload
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out _, out long id);
                var so = new SerializedObject(data);
                var map = so.FindProperty("m_RendererFeatureMap");
                map.arraySize++;
                map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            f.shader = Shader.Find("Hidden/Game/PhaserBloom");
            f.SetActive(true);
            data.SetDirty();
            EditorUtility.SetDirty(f);
            EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Game/Build Tuning Assets")]
        public static void BuildTuning()
        {
            LoadOrCreate<CombatTuning>($"{Root}/Resources/CombatTuning.asset");
            var pt = System.Type.GetType("Game.Player.PlayerTuning, Assembly-CSharp");
            if (pt != null && !AssetDatabase.LoadAssetAtPath<ScriptableObject>($"{Root}/Resources/PlayerTuning.asset"))
            {
                var a = ScriptableObject.CreateInstance(pt);
                AssetDatabase.CreateAsset(a, $"{Root}/Resources/PlayerTuning.asset");
            }
        }

        // ---------------------------------------------------------------- fonts
        /// <summary>
        /// Dynamic TextMeshPro font assets (glyphs are added on demand, so all Hangul works):
        /// Resources/Fonts/Sans SDF (NanumGothic) and Serif SDF (NanumMyeongjo Bold). Nanum has no Hanja,
        /// so Symbols SDF (Fonts/NotoSerifKR-Symbols.ttf, a subset of Noto Serif KR) is the fallback for
        /// 一 二 三 朧 魂 竹 影 and the arrows. To add a character, re-subset Noto Serif KR with fontTools
        /// (pyftsubset NotoSerifKR[wght].ttf --text="...") into that file. OFL licences in Fonts/.
        /// </summary>
        [MenuItem("Tools/Game/Build Fonts")]
        public static void BuildFonts()
        {
            // TextMeshPro's essential resources (SDF shaders, TMP Settings) must be in the project first
            if (!AssetDatabase.IsValidFolder("Assets/TextMesh Pro"))
            {
                TMPro.TMP_PackageResourceImporter.ImportResources(true, false, false);
                Debug.Log("[Game] imported TMP Essential Resources; run Build Fonts again once the import finishes");
                return;
            }
            EnsureFolder($"{Root}/Resources/Fonts");
            foreach (var (asset, ttf) in new[] { ("Sans SDF", "NanumGothic-Regular.ttf"), ("Serif SDF", "NanumMyeongjo-Bold.ttf"), ("Symbols SDF", "NotoSerifKR-Symbols.ttf") })
            {
                string dst = $"{Root}/Resources/Fonts/{asset}.asset";
                if (AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>(dst)) continue;
                var font = AssetDatabase.LoadAssetAtPath<Font>($"{Root}/Fonts/{ttf}");
                if (!font) { Debug.LogError("font missing: " + ttf); continue; }
                var fa = TMPro.TMP_FontAsset.CreateFontAsset(font, 90, 9, UnityEngine.TextCore.LowLevel.GlyphRenderMode.SDFAA, 2048, 2048, TMPro.AtlasPopulationMode.Dynamic, true);
                fa.name = asset;
                AssetDatabase.CreateAsset(fa, dst);
                fa.atlasTextures[0].name = asset + " Atlas";
                AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
                fa.material.name = asset + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
                EditorUtility.SetDirty(fa);
            }
            var sym = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>($"{Root}/Resources/Fonts/Symbols SDF.asset");
            foreach (var asset in new[] { "Sans SDF", "Serif SDF" })
            {
                var fa = AssetDatabase.LoadAssetAtPath<TMPro.TMP_FontAsset>($"{Root}/Resources/Fonts/{asset}.asset");
                if (!fa || !sym) continue;
                fa.fallbackFontAssetTable ??= new List<TMPro.TMP_FontAsset>();
                if (!fa.fallbackFontAssetTable.Contains(sym)) fa.fallbackFontAssetTable.Add(sym);
                EditorUtility.SetDirty(fa);
            }
        }

        // ---------------------------------------------------------------- pictures
        /// <summary>
        /// Import settings for every replaceable picture. Props are drawn at 200 px per unit (QHD,
        /// spec 2-0) with the pivot at the bottom centre; UI and icons are plain sprites.
        /// </summary>
        [MenuItem("Tools/Game/Apply Art Import Settings")]
        public static void BuildArtImport()
        {
            void Apply(string folder, float ppu, Vector2 pivot, bool repeat = false)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { $"{Root}/Art/{folder}" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                    if (!imp) continue;
                    imp.textureType = TextureImporterType.Sprite;
                    imp.spriteImportMode = SpriteImportMode.Single;
                    imp.spritePixelsPerUnit = ppu;
                    imp.mipmapEnabled = false;
                    imp.alphaIsTransparency = true;
                    imp.maxTextureSize = 8192;
                    // glows and fog are single pictures; repeating would bleed their edges
                    imp.wrapMode = repeat && !Path.GetFileName(path).StartsWith("bg_fx_") ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
                    var s = new TextureImporterSettings(); imp.ReadTextureSettings(s);
                    s.spriteAlignment = (int)SpriteAlignment.Custom; s.spriteMeshType = SpriteMeshType.FullRect;
                    imp.SetTextureSettings(s);
                    imp.spritePivot = Path.GetFileName(path) == "prop_cover_leaf.png" ? new Vector2(0, 1) : pivot;
                    if (Path.GetFileName(path) == "prop_cover_leaf.png") imp.spritePixelsPerUnit = 150; // baked at 1.5x of 100 px/u
                    // the foreground fade samples this texture's alpha where the player stands
                    imp.isReadable = Path.GetFileName(path) == "bg_layer3_foreground_bamboo.png";
                    imp.SaveAndReimport();
                }
            }
            Apply("UI", 100, new Vector2(0.5f, 0.5f));
            Apply("Icons", 100, new Vector2(0.5f, 0.5f));
            Apply("Props", 200, new Vector2(0.5f, 0f), repeat: true);
            Apply("Backgrounds", 100, new Vector2(0f, 0f), repeat: true);
        }

        /// <summary>Resources/IconSet: one entry per PNG in Art/UI, Art/Icons and Art/Props, keyed by file name.</summary>
        [MenuItem("Tools/Game/Build Icon Set")]
        public static void BuildIconSet()
        {
            var set = LoadOrCreate<IconSet>($"{Root}/Resources/IconSet.asset");
            var keep = set.entries.Where(e => e.sprite).ToDictionary(e => e.id, e => e.sprite);
            foreach (var folder in new[] { "UI", "Icons", "Props" })
                foreach (var guid in AssetDatabase.FindAssets("t:Sprite", new[] { $"{Root}/Art/{folder}" }))
                {
                    var path = AssetDatabase.GUIDToAssetPath(guid);
                    var id = Path.GetFileNameWithoutExtension(path);
                    // keep a sprite someone already re-pointed by hand
                    if (!keep.ContainsKey(id)) keep[id] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                }
            set.entries = keep.OrderBy(k => k.Key).Select(k => new IconSet.Entry { id = k.Key, sprite = k.Value }).ToList();
            EditorUtility.SetDirty(set);
            Debug.Log($"[Game] icon set: {set.entries.Count} entries");
        }

        // ---------------------------------------------------------------- characters
        [System.Serializable] class CharInfo { public int fw, fh; public float ox, oy, h; public bool painted; }
        [System.Serializable] class AnimInfo { public int n, fw, fh; public bool fx; public float ox = -1, oy = -1; }

        [MenuItem("Tools/Game/Build Character Sheets")]
        public static void BuildCharacterSheets()
        {
            string json = File.ReadAllText($"{Root}/Art/Characters/chars.json");
            // chars.json: { name: { fw, fh, ox, oy, h, painted?, anims: { anim: { n, fx, fw?, fh?, ox?, oy? } } } }
            // painted: finished art, drawn as painted instead of filled with the silhouette colour
            var top = MiniJson(json);
            foreach (var (charName, body) in top)
            {
                var info = JsonUtility.FromJson<CharInfo>(body);
                var anims = MiniJson(ExtractObject(body, "anims"));
                var sheet = LoadOrCreate<CharacterSheet>($"{Root}/Resources/Characters/{charName}.asset");
                sheet.painted = info.painted;
                sheet.anims.Clear();
                foreach (var (anim, a) in anims)
                {
                    // an anim's own fw/fh/ox/oy override the character's, so each sheet can be cropped
                    // to its own frame size and keep its own feet anchor
                    var ai = JsonUtility.FromJson<AnimInfo>(a);
                    var ci = new CharInfo
                    {
                        fw = ai.fw > 0 ? ai.fw : info.fw, fh = ai.fh > 0 ? ai.fh : info.fh,
                        ox = ai.ox >= 0 ? ai.ox : info.ox, oy = ai.oy >= 0 ? ai.oy : info.oy, h = info.h,
                    };
                    var entry = new CharacterSheet.Anim { name = anim };
                    entry.body = Slice($"{Root}/Art/Characters/{charName}/{anim}.png", ci, ai.n);
                    if (ai.fx) entry.fx = Slice($"{Root}/Art/Characters/{charName}/{anim}_fx.png", ci, ai.n);
                    sheet.anims.Add(entry);
                }
                EditorUtility.SetDirty(sheet);
            }
        }

#pragma warning disable 618 // TextureImporter.spritesheet is the simplest slicing API and still works in Unity 6
        static Sprite[] Slice(string path, CharInfo info, int n)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!imp) { Debug.LogWarning("missing sheet " + path); return new Sprite[0]; }
            imp.textureType = TextureImporterType.Sprite;
            imp.spriteImportMode = SpriteImportMode.Multiple;
            imp.spritePixelsPerUnit = info.h; // one unit = full character height; SilhouetteSprite scales to the in-game height
            imp.filterMode = FilterMode.Bilinear;
            imp.mipmapEnabled = false;
            imp.textureCompression = TextureImporterCompression.Uncompressed;
            imp.alphaIsTransparency = true;
            imp.maxTextureSize = 8192; // sheets are wider than the 2048 default; a downscaled sheet loses its last frames
            // sheets are grids read left to right, top to bottom (Phaser spritesheet order)
            imp.GetSourceTextureWidthAndHeight(out int texW, out int texH);
            int cols = Mathf.Max(1, texW / info.fw);
            var metas = new SpriteMetaData[n];
            string baseName = Path.GetFileNameWithoutExtension(path);
            for (int i = 0; i < n; i++)
                metas[i] = new SpriteMetaData
                {
                    name = $"{baseName}_{i}",
                    rect = new Rect(i % cols * info.fw, texH - (i / cols + 1) * info.fh, info.fw, info.fh),
                    alignment = (int)SpriteAlignment.Custom,
                    pivot = new Vector2(info.ox, 1f - info.oy), // feet anchor (prototype origin is measured from the top)
                };
            imp.spritesheet = metas;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>()
                .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
        }
#pragma warning restore 618

        // tiny JSON helpers for chars.json (flat object of objects)
        static List<(string, string)> MiniJson(string obj)
        {
            var r = new List<(string, string)>();
            int i = obj.IndexOf('{') + 1;
            while (true)
            {
                int k0 = obj.IndexOf('"', i); if (k0 < 0) break;
                int k1 = obj.IndexOf('"', k0 + 1);
                string key = obj.Substring(k0 + 1, k1 - k0 - 1);
                int b0 = obj.IndexOf('{', k1);
                int depth = 0, j = b0;
                for (; j < obj.Length; j++) { if (obj[j] == '{') depth++; else if (obj[j] == '}' && --depth == 0) break; }
                r.Add((key, obj.Substring(b0, j - b0 + 1)));
                i = j + 1;
                int next = obj.IndexOf('"', i);
                if (next < 0) break;
            }
            return r;
        }

        static string ExtractObject(string obj, string key)
        {
            int k = obj.IndexOf($"\"{key}\"");
            int b0 = obj.IndexOf('{', k);
            int depth = 0, j = b0;
            for (; j < obj.Length; j++) { if (obj[j] == '{') depth++; else if (obj[j] == '}' && --depth == 0) break; }
            return obj.Substring(b0, j - b0 + 1);
        }

        // ---------------------------------------------------------------- sound
        [MenuItem("Tools/Game/Build Sfx Bank")]
        public static void BuildSfxBank()
        {
            var bank = LoadOrCreate<SfxBank>($"{Root}/Resources/SfxBank.asset");
            var groups = new SortedDictionary<string, List<AudioClip>>();
            foreach (var guid in AssetDatabase.FindAssets("t:AudioClip", new[] { $"{Root}/Audio/Sfx" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var file = Path.GetFileNameWithoutExtension(path);
                string g = Regex.Replace(file, "_\\d+$", "");
                g = g switch { "amb_day" => "ambDay", "amb_wind" => "ambWind", _ => g };
                var imp = AssetImporter.GetAtPath(path) as AudioImporter;
                if (imp)
                {
                    var s = imp.defaultSampleSettings;
                    bool amb = g.StartsWith("amb");
                    s.loadType = amb ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
                    imp.defaultSampleSettings = s;
                    imp.loadInBackground = amb;
                    imp.SaveAndReimport();
                }
                if (!groups.TryGetValue(g, out var l)) groups[g] = l = new List<AudioClip>();
                l.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
            }
            bank.groups = groups.Select(kv => new SfxBank.Group { name = kv.Key, clips = kv.Value.OrderBy(c => c.name).ToArray() }).ToList();
            EditorUtility.SetDirty(bank);
            Debug.Log($"[Game] sfx bank: {bank.groups.Count} groups");
        }
    }
}
#endif
