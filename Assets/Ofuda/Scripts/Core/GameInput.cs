using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Ofuda.Core
{
    /// <summary>Game actions. Bindings live in Resources/OfudaControls.inputactions (spec 3-11).</summary>
    public enum Act { Left, Right, Up, Down, Jump, Attack, Parry, Dodge, Throw1, Throw2, Execute, Heal, Confirm, Back, Bag, PrevTab, NextTab }

    /// <summary>
    /// Reads the Input System once per frame and keeps the time each action was last pressed,
    /// so actions can be buffered ("pressed within the last 0.12 s"). Presses are taken from
    /// WasPressedThisFrame, so a tap that goes down and up between two frames still counts.
    /// <see cref="Injected"/> lets test bots hold actions without a keyboard.
    /// </summary>
    public static class GameInput
    {
        static readonly int N = System.Enum.GetValues(typeof(Act)).Length;
        static InputActionAsset asset;
        static InputAction[] actions;
        static readonly bool[] held = new bool[N], prev = new bool[N];
        static readonly float[] pressedAt = new float[N];
        static readonly bool[] hasPress = new bool[N];

        /// <summary>Test hook: actions forced down by a bot.</summary>
        public static readonly bool[] Injected = new bool[N];

        public static bool Ready => actions != null;

        static void Init()
        {
            asset = Resources.Load<InputActionAsset>("OfudaControls");
            if (!asset) { Debug.LogError("OfudaControls.inputactions not found in a Resources folder"); return; }
            var map = asset.FindActionMap("Game", true);
            actions = new InputAction[N];
            for (int i = 0; i < N; i++) actions[i] = map.FindAction(((Act)i).ToString(), true);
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
