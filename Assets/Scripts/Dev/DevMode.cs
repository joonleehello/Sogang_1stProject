using UnityEngine;
using UnityEngine.InputSystem;
using Game.Core;

namespace Game.Dev
{
    /// <summary>
    /// Developer mode for testers: F9 toggles player invincibility (no health lost to hits, guard chip or
    /// falling off the map; hits still land, so knockback-free testing of patterns is possible).
    /// A small label in the top-right corner shows while it is on. Lives for the whole session.
    /// </summary>
    public class DevMode : MonoBehaviour
    {
        /// <summary>True while the player takes no damage.</summary>
        public static bool Invincible { get; private set; }

        static DevMode instance;
        GUIStyle style;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (instance) return;
            var go = new GameObject("DevMode") { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(go);
            instance = go.AddComponent<DevMode>();
        }

        void Update()
        {
            if (!GameInput.DebugKeyDown(Key.F9)) return;
            Invincible = !Invincible;
            Debug.Log($"[Dev] invincible {(Invincible ? "ON" : "OFF")}");
        }

        void OnGUI()
        {
            if (!Invincible) return;
            style ??= new GUIStyle(GUI.skin.label) { fontSize = 16, fontStyle = FontStyle.Bold, alignment = TextAnchor.UpperCenter };
            var r = new Rect(Screen.width / 2f - 120, 12, 240, 26); // top centre: the HUD and the controls list use the corners
            style.normal.textColor = new Color(0, 0, 0, 0.7f);
            GUI.Label(new Rect(r.x + 1, r.y + 1, r.width, r.height), "GOD MODE (F9)", style);
            style.normal.textColor = new Color(1f, 0.85f, 0.3f);
            GUI.Label(r, "GOD MODE (F9)", style);
        }
    }
}
