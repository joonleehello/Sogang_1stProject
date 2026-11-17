using System.Collections.Generic;
using UnityEngine;

namespace Game.Stages
{
    /// <summary>
    /// A walkable incline drawn by the terrain skin over a staircase of tiles (the descent to the river).
    /// <see cref="points"/> is the line the feet follow, left to right, in world units. A walker that steps up
    /// (the player) is held exactly on this line while it walks here instead of riding the stair corners or a
    /// slope collider, so it never hops or slides; a jump (rising faster than walking) leaves the line.
    /// </summary>
    public class SlopeWalk : MonoBehaviour
    {
        public Vector2[] points = new Vector2[0];

        static readonly List<SlopeWalk> all = new();
        void OnEnable() => all.Add(this);
        void OnDisable() => all.Remove(this);

        /// <summary>The feet line's height and normal at <paramref name="x"/>, if any incline covers it.</summary>
        public static bool At(float x, out float y, out Vector2 normal)
        {
            foreach (var s in all)
            {
                var p = s.points;
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    if (x < p[i].x || x > p[i + 1].x) continue;
                    var a = p[i]; var b = p[i + 1];
                    float k = (x - a.x) / Mathf.Max(0.0001f, b.x - a.x);
                    y = Mathf.Lerp(a.y, b.y, k);
                    var d = (b - a).normalized;
                    normal = new Vector2(-d.y, d.x);
                    if (normal.y < 0) normal = -normal;
                    return true;
                }
            }
            y = 0; normal = Vector2.up;
            return false;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.4f, 1f, 0.4f, 0.9f);
            for (int i = 0; i + 1 < points.Length; i++) Gizmos.DrawLine(points[i], points[i + 1]);
        }
    }
}
