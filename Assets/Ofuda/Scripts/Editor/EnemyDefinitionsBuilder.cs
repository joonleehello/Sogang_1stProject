#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using Ofuda.Core;
using Ofuda.Enemies;

namespace Ofuda.EditorTools
{
    /// <summary>
    /// Tools/Ofuda/Build Enemy Definitions: writes Assets/Ofuda/Resources/Enemies/&lt;Kind&gt;.asset for
    /// every kind from the prototype table (<see cref="EnemyTable"/>), overwriting existing ones, and
    /// assigns the sheets from Assets/Ofuda/Resources/Characters/&lt;sheet&gt;.asset.
    /// </summary>
    public static class EnemyDefinitionsBuilder
    {
        const string Dir = "Assets/Ofuda/Resources/Enemies";
        const string SheetDir = "Assets/Ofuda/Resources/Characters";

        [MenuItem("Tools/Ofuda/Build Enemy Definitions")]
        public static void Build()
        {
            EnsureFolder("Assets/Ofuda/Resources");
            EnsureFolder(Dir);
            foreach (EnemyKind kind in System.Enum.GetValues(typeof(EnemyKind)))
            {
                var fresh = EnemyTable.Create(kind);
                fresh.name = kind.ToString();
                fresh.sheet = AssetDatabase.LoadAssetAtPath<CharacterSheet>($"{SheetDir}/{fresh.sheetName}.asset");
                if (!fresh.sheet) Debug.LogWarning($"[Enemies] {SheetDir}/{fresh.sheetName}.asset not found; {kind} has no sheet yet.");
                string path = $"{Dir}/{kind}.asset";
                var existing = AssetDatabase.LoadAssetAtPath<EnemyDefinition>(path);
                if (existing)
                {
                    EditorUtility.CopySerialized(fresh, existing);
                    existing.name = kind.ToString();
                    EditorUtility.SetDirty(existing);
                    Object.DestroyImmediate(fresh);
                }
                else AssetDatabase.CreateAsset(fresh, path);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            EnemyFactory.ClearCache();
            Debug.Log($"[Enemies] Wrote {System.Enum.GetValues(typeof(EnemyKind)).Length} definitions to {Dir}.");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            int i = path.LastIndexOf('/');
            string parent = path.Substring(0, i), leaf = path.Substring(i + 1);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }
    }
}
#endif
