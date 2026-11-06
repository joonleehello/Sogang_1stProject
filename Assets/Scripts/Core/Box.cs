using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Axis-aligned box in world units, +y up. Hit boxes in the spec are written for a
    /// character facing right, measured from the feet: "x -0.06~1.5, y 0.1~1.5".
    /// </summary>
    [System.Serializable]
    public struct Box
    {
        public float xMin, yMin, xMax, yMax;

        public Box(float x, float y, float w, float h) { xMin = x; yMin = y; xMax = x + w; yMax = y + h; }

        public float Width => xMax - xMin;
        public float Height => yMax - yMin;
        public Vector2 Center => new Vector2((xMin + xMax) * 0.5f, (yMin + yMax) * 0.5f);
        public Vector2 Size => new Vector2(Width, Height);

        public bool Overlaps(Box o) => xMin < o.xMax && xMax > o.xMin && yMin < o.yMax && yMax > o.yMin;
        public bool Contains(Vector2 p) => p.x >= xMin && p.x <= xMax && p.y >= yMin && p.y <= yMax;

        /// <summary>Earliest contact of a moving box centre with this box, in [0,1].</summary>
        public bool Sweep(Vector2 from, Vector2 to, Vector2 halfSize, out float time)
        {
            float enter = 0f, leave = 1f;
            Vector2 delta = to - from;
            bool Axis(float origin, float direction, float min, float max)
            {
                if (Mathf.Abs(direction) < 0.000001f) return origin >= min && origin <= max;
                float a = (min - origin) / direction, b = (max - origin) / direction;
                if (a > b) { float swap = a; a = b; b = swap; }
                enter = Mathf.Max(enter, a); leave = Mathf.Min(leave, b);
                return enter <= leave;
            }
            bool hit = Axis(from.x, delta.x, xMin - halfSize.x, xMax + halfSize.x)
                && Axis(from.y, delta.y, yMin - halfSize.y, yMax + halfSize.y);
            time = enter;
            return hit && enter <= 1f && leave >= 0f;
        }

        /// <summary>Spec box (x0..x1 forward, y0..y1 up from the feet) turned to the facing direction.</summary>
        public static Box FromFeet(Vector2 feet, int facing, float x0, float x1, float y0, float y1)
        {
            float a = facing > 0 ? feet.x + x0 : feet.x - x1;
            return new Box(a, feet.y + y0, x1 - x0, y1 - y0);
        }

        public static Box FromFeet(Vector2 feet, int facing, Vector4 reach) => FromFeet(feet, facing, reach.x, reach.y, reach.z, reach.w);

        public void DrawGizmo(Color c)
        {
            Gizmos.color = c;
            Gizmos.DrawWireCube(Center, Size);
        }
    }
}
