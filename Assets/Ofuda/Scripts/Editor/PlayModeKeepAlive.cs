#if UNITY_EDITOR
using UnityEditor;
using UnityEditorInternal;

namespace Ofuda.EditorTools
{
    /// <summary>
    /// Keeps Play mode running while the editor window is in the background, so automated test
    /// bots (and a second monitor) see the game advance. Toggle with
    /// Tools/Ofuda/Keep Playing In Background (on by default).
    /// </summary>
    [InitializeOnLoad]
    public static class PlayModeKeepAlive
    {
        const string Key = "Ofuda.KeepPlayingInBackground";
        const string Menu = "Tools/Ofuda/Keep Playing In Background";

        static PlayModeKeepAlive() => EditorApplication.update += Tick;

        static bool On => EditorPrefs.GetBool(Key, true);

        static void Tick()
        {
            if (On && EditorApplication.isPlaying && !EditorApplication.isPaused && !InternalEditorUtility.isApplicationActive)
                EditorApplication.QueuePlayerLoopUpdate();
        }

        [MenuItem(Menu)]
        static void Toggle() => EditorPrefs.SetBool(Key, !On);

        [MenuItem(Menu, true)]
        static bool ToggleCheck() { UnityEditor.Menu.SetChecked(Menu, On); return true; }
    }
}
#endif
