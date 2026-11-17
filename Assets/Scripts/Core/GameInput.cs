using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Core
{
    /// <summary>Game actions. Bindings live in Resources/GameControls.inputactions (spec 3-11).</summary>
    public enum Act { Left, Right, Up, Down, Jump, Attack, Parry, Dodge, Throw1, Throw2, Execute, Heal, Confirm, Back, Bag, PrevTab, NextTab, Ultimate }

    /// <summary>
    /// Reads the Input System once per frame and keeps the time each action was last pressed,
    /// so actions can be buffered ("pressed within the last 0.12 s"). Presses are taken from
    /// WasPressedThisFrame, so a tap that goes down and up between two frames still counts.
    /// <see cref="Injected"/> lets test bots hold actions without a keyboard.
    /// </summary>
    /// <summary>
    /// Keyboard layouts the player picks at the start (binding groups in GameControls.inputactions).
    /// Wasd: move W A S D, J K L H for cut, parry, dash, talisman. Arrows: move with the arrow keys,
    /// Z X C V for the same. Space, Shift, F, R, Enter, Esc, Tab, Q, E and the gamepad work in both.
    /// </summary>
    public enum ControlScheme { Wasd, Arrows }

    public static class GameInput
    {
        static readonly int N = System.Enum.GetValues(typeof(Act)).Length;
        static InputActionAsset asset;
        static InputAction[] actions;

        const string SchemePref = "controls";
        static ControlScheme scheme = ControlScheme.Wasd;
        static bool schemeLoaded;

        /// <summary>Binding group name of a scheme in GameControls.inputactions.</summary>
        public static string Group(ControlScheme s) => s == ControlScheme.Arrows ? "Arrows" : "WASD";

        /// <summary>The layout in use (saved between sessions).</summary>
        public static ControlScheme Scheme
        {
            get { LoadScheme(); return scheme; }
        }

        /// <summary>Use this layout from now on and remember it. Keys of the other layout stop working.</summary>
        public static void SetScheme(ControlScheme s)
        {
            schemeLoaded = true;
            scheme = s;
            PlayerPrefs.SetInt(SchemePref, (int)s);
            PlayerPrefs.Save();
            ApplyMask();
        }

        /// <summary>Let every key of both layouts work (the title, before a layout is picked).</summary>
        public static void UseAllKeys()
        {
            if (actions == null) Init();
            if (asset) asset.bindingMask = null;
        }

        /// <summary>Back to the saved layout's keys only.</summary>
        public static void UseSchemeKeys()
        {
            if (actions == null) Init();
            ApplyMask();
        }

        static void LoadScheme()
        {
            if (schemeLoaded) return;
            schemeLoaded = true;
            scheme = (ControlScheme)Mathf.Clamp(PlayerPrefs.GetInt(SchemePref, 0), 0, 1);
        }

        static void ApplyMask()
        {
            if (asset) asset.bindingMask = InputBinding.MaskByGroup(Group(Scheme));
        }

        // actions whose shared key (Space, F, R, Enter...) is the one to name, rather than the layout's own
        static readonly HashSet<Act> SharedFirst = new() { Act.Jump, Act.Execute, Act.Heal, Act.Confirm, Act.Back, Act.Bag, Act.PrevTab, Act.NextTab };

        /// <summary>
        /// The key to show for an action in a layout (default: the one in use), e.g. "J" or "Z", "Space",
        /// "←". Keyboard only. Empty if the action has no key in that layout.
        /// </summary>
        public static string KeyName(Act a, ControlScheme? s = null)
        {
            if (actions == null) Init();
            if (actions == null) return "";
            string group = Group(s ?? Scheme);
            string own = null, shared = null;
            foreach (var b in actions[(int)a].bindings)
            {
                if (b.isComposite || !b.effectivePath.StartsWith("<Keyboard>")) continue;
                var groups = b.groups ?? "";
                bool mine = System.Array.IndexOf(groups.Split(';'), group) >= 0;
                if (!mine) continue;
                bool both = groups.Contains("WASD") && groups.Contains("Arrows");
                string name = Pretty(b.effectivePath.Substring("<Keyboard>/".Length));
                if (both) shared ??= name; else own ??= name;
            }
            return SharedFirst.Contains(a) ? shared ?? own ?? "" : own ?? shared ?? "";
        }

        static string Pretty(string key) => key switch
        {
            "leftArrow" => "←", "rightArrow" => "→", "upArrow" => "↑", "downArrow" => "↓",
            "space" => "Space", "leftShift" => "Shift", "rightShift" => "Shift",
            "enter" => "Enter", "numpadEnter" => "Enter", "escape" => "Esc", "tab" => "Tab",
            _ => key.Length == 1 ? key.ToUpperInvariant() : char.ToUpperInvariant(key[0]) + key.Substring(1),
        };
        static readonly bool[] held = new bool[N], prev = new bool[N];
        static readonly float[] pressedAt = new float[N];
        static readonly bool[] hasPress = new bool[N];

        /// <summary>Test hook: actions forced down by a bot.</summary>
        public static readonly bool[] Injected = new bool[N];

        public static bool Ready => actions != null;

        static void Init()
        {
            asset = Resources.Load<InputActionAsset>("GameControls");
            if (!asset) { Debug.LogError("GameControls.inputactions not found in a Resources folder"); return; }
            var map = asset.FindActionMap("Game", true);
            actions = new InputAction[N];
            for (int i = 0; i < N; i++) actions[i] = map.FindAction(((Act)i).ToString(), true);
            ApplyMask();
            map.Enable();
        }

        /// <summary>Forget every press, e.g. on scene start so keys pressed in a menu do not leak in.</summary>
        public static void ClearPresses()
        {
            for (int i = 0; i < N; i++) { hasPress[i] = false; Injected[i] = false; }
        }

        public static void Update(float now)
        {
            if (actions == null) Init();
            if (actions == null) return;
            for (int i = 0; i < N; i++)
            {
                var a = actions[i];
                bool h = a.IsPressed() || Injected[i];
                bool pressed = a.WasPressedThisFrame() || (h && !prev[i]);
                if (pressed) { pressedAt[i] = now; hasPress[i] = true; }
                prev[i] = h; held[i] = h;
            }
        }

        public static bool Held(Act a) => held[(int)a];

        /// <summary>True if pressed within <paramref name="buffer"/> seconds; consumes the press.</summary>
        public static bool Take(Act a, float now, float buffer = 0.001f)
        {
            int i = (int)a;
            if (hasPress[i] && now - pressedAt[i] <= buffer) { hasPress[i] = false; return true; }
            return false;
        }

        /// <summary>Like <see cref="Take"/> but leaves the press in the buffer.</summary>
        public static bool Peek(Act a, float now, float buffer)
        {
            int i = (int)a;
            return hasPress[i] && now - pressedAt[i] <= buffer;
        }

        /// <summary>-1, 0 or 1 from Left/Right.</summary>
        public static int Axis() => (held[(int)Act.Right] ? 1 : 0) - (held[(int)Act.Left] ? 1 : 0);

        /// <summary>Raw key access for debug shortcuts (F1, F2, F4, number keys).</summary>
        public static bool DebugKeyDown(Key k) => Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame;
    }
}
