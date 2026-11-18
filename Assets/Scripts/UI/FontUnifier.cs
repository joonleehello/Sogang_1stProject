using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.UI
{
    /// <summary>
    /// Every piece of game text uses one font: the dialogue's serif (NanumMyeongjo, Fonts/Serif SDF).
    /// The HUD prefab, the title and the training ground are saved with it (Tools/Game/Use Serif Font In
    /// UI); this catches the rest at runtime, i.e. text saved with the old sans font in scenes other
    /// people own (the stage scenes), without touching those files. A text with an outline keeps its
    /// outline width and colour on a serif copy of its material.
    /// </summary>
    public static class FontUnifier
    {
        static readonly Dictionary<Material, Material> swapped = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            SceneManager.sceneLoaded -= OnLoaded;
            SceneManager.sceneLoaded += OnLoaded;
            Apply();
        }

        static void OnLoaded(Scene s, LoadSceneMode m) => Apply();

        /// <summary>Switch every sans text in the loaded scenes to the serif font.</summary>
        public static void Apply()
        {
            var serif = UiFonts.Serif;
            if (!serif) return;
            foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Swap(t, serif);
        }

        public static void Swap(TMP_Text t, TMP_FontAsset serif)
        {
            if (!t || !t.font || t.font == serif || !t.font.name.Contains("Sans")) return;
            var old = t.fontSharedMaterial;
            bool outline = old && old != t.font.material && (old.IsKeywordEnabled(ShaderUtilities.Keyword_Outline) || old.IsKeywordEnabled(ShaderUtilities.Keyword_Underlay));
            Material mat = serif.material;
            if (outline && !swapped.TryGetValue(old, out mat))
            {
                mat = new Material(serif.material) { name = old.name.Replace("Sans", "Serif") + " (runtime)" };
                mat.shaderKeywords = serif.material.shaderKeywords;
                UiFonts.SoftShadow(mat);
                swapped[old] = mat;
            }
            t.font = serif;
            t.fontSharedMaterial = mat;
        }
    }
}
