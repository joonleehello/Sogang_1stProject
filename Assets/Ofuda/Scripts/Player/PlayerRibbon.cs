using System.Collections.Generic;
using UnityEngine;
using Ofuda.Core;

namespace Ofuda.Player
{
    /// <summary>
    /// The red headband tail: a Verlet rope pinned at the back of the head (prototype rig.ts Ribbon).
    /// World units, +y up. Updated and drawn on real time so it keeps moving in hitstop.
    /// </summary>
    public class PlayerRibbon
    {
        struct Pt { public Vector2 p, prev; }

        readonly List<Pt> pts = new();
        public int n;
        public float seg, width;
        const float Damping = 0.94f, Gravity = 9f;

        public PlayerRibbon(int n = 9, float seg = 0.08f, float width = 0.045f) { this.n = n; this.seg = seg; this.width = width; }

        /// <summary>Forget the points (after a teleport) so the rope does not stretch across the screen.</summary>
        public void Reset() => pts.Clear();

        /// <param name="wind">Sideways push in u/s (the prototype passes -vx * 0.9 - facing * 0.6).</param>
        public void Update(Vector2 anchor, float dt, float wind)
        {
            if (pts.Count != n)
            {
                pts.Clear();
                for (int i = 0; i < n; i++) { var q = anchor + new Vector2(0, -i * seg); pts.Add(new Pt { p = q, prev = q }); }
            }
            pts[0] = new Pt { p = anchor, prev = anchor };
            float d2 = Mathf.Min(dt, 1f / 30f); d2 *= d2;
            float ms = (float)(Time.realtimeSinceStartupAsDouble * 1000.0);
            for (int i = 1; i < n; i++)
            {
                var pt = pts[i];
                var v = (pt.p - pt.prev) * Damping;
                pt.prev = pt.p;
                pt.p.x += v.x + wind * d2 * 60f * (0.6f + Mathf.Sin(ms / 300f + i) * 0.4f);
                pt.p.y += v.y - Gravity * d2;
                pts[i] = pt;
            }
            for (int it = 0; it < 4; it++)
                for (int i = 1; i < n; i++)
                {
                    var a = pts[i - 1]; var b = pts[i];
                    var d = b.p - a.p; float len = d.magnitude; if (len < 1e-6f) len = 1f;
                    float diff = (len - seg) / len;
                    if (i == 1) b.p -= d * diff; // the pinned end never moves
                    else { a.p += d * (diff * 0.5f); b.p -= d * (diff * 0.5f); }
                    pts[i - 1] = a; pts[i] = b;
                }
            // keep the anchor pinned after the constraint pass
            pts[0] = new Pt { p = anchor, prev = anchor };
        }

        public void Draw(ShapeBatch g, Color color, float alpha = 1f)
        {
            if (pts.Count < 2) return;
            var c = new Color(color.r, color.g, color.b, alpha);
            for (int i = 1; i < pts.Count; i++)
            {
                float w = width * (1f - (float)i / pts.Count * 0.6f);
                g.Line(pts[i - 1].p, pts[i].p, w, c);
            }
        }
    }
}
