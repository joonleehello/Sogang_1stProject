using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.UI
{
    /// <summary>
    /// Mouse support for the keyboard-driven menus (pause menu, bag). The HUD canvas is Screen Space
    /// Overlay, so rects are tested against the raw mouse position with no camera.
    /// <see cref="Moved"/> keeps a resting cursor from fighting the arrow keys: hover only selects
    /// after the mouse has actually moved.
    /// </summary>
    public static class UiPointer
    {
        static Vector2 last = new(-1, -1);
        static int lastFrame = -1;
        static bool moved;

        public static Vector2 Position => Mouse.current != null ? Mouse.current.position.ReadValue() : new Vector2(-9999, -9999);

        /// <summary>True on frames where the mouse moved since the previous frame.</summary>
        public static bool Moved
        {
            get
            {
                if (lastFrame != Time.frameCount)
                {
                    lastFrame = Time.frameCount;
                    var p = Position;
                    moved = last.x >= 0 && (p - last).sqrMagnitude > 1f;
                    last = p;
                }
                return moved;
            }
        }

        public static bool Clicked => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        public static bool Over(RectTransform rt) =>
            rt && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, Position, null);

        /// <summary>Index of the first of the first <paramref name="count"/> items whose rect is under the mouse, or -1.</summary>
        public static int Hit<T>(IList<T> items, int count, System.Func<T, RectTransform> rect)
        {
            for (int i = 0; i < count && i < items.Count; i++)
                if (Over(rect(items[i]))) return i;
            return -1;
        }
    }
}
