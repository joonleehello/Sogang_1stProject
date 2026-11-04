using System.Collections.Generic;
using UnityEngine;
using Ofuda.Core;
using Ofuda.Enemies;

namespace Ofuda.Combat
{
    // Kills (prototype killEnemy): the silhouette splits along the cut line into two halves
    // that slide apart and fade, ink, paper and ash fly, and the enemy is removed one second later.
    public partial class CombatDirector
    {
        readonly List<SplitHalf> splits = new();
        readonly List<(Enemy e, float at)> dying = new();

        /// <summary>Kill an enemy outright, splitting its silhouette along <paramref name="angle"/> (radians, CCW, +y up).</summary>
        public void KillEnemy(Enemy e, float angle)
        {
            if (!e || !e.Alive()) return;
            if (e.hasToken) World.ReleaseToken(e);
            e.Set("dying");
            var c = e.Feet + new Vector2(0, e.H * 0.55f);
            var n = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            if (e.Sprite)
            {
                var snap = e.Sprite.Snapshot(Palette.Silhouette);
                if (snap)
                {
                    if (snap.sprite)
                        foreach (int sgn in new[] { 1, -1 })
                        {
                            var h = SplitHalf.Build(snap, c, n, sgn);
                            if (h != null) splits.Add(h);
                        }
                    Destroy(snap.gameObject);
                }
            }
            var fx = World.Fx;
            if (fx)
            {
                fx.Burst(c, 34, Palette.Hex(0x0a0a0d), 3.8f, PartKind.Ink, new PartOpts(size: 0.07f, grav: -3f, max: 0.9f));
                fx.Burst(c, 18, Palette.Talisman, 3f, PartKind.Paper, new PartOpts(size: 0.035f, grav: -2.2f, max: 1.1f));
                fx.Burst(c, 20, Palette.Hex(0xff7a30), 2f, PartKind.Ash, new PartOpts(size: 0.03f, grav: 1.4f, max: 1.2f));
            }
            dying.Add((e, GameClock.Real + 1f));
            OnKill?.Invoke(e);
            World.Telemetry("kill", J("kind", KindName(e)));
        }

        /// <summary>Real-time part of kills: slide the halves, then mark the enemy dead and removed.</summary>
        void UpdateSplits(float dtR)
        {
            for (int i = splits.Count - 1; i >= 0; i--)
                if (splits[i].Step(dtR)) { splits[i].Dispose(); splits.RemoveAt(i); }
            for (int i = dying.Count - 1; i >= 0; i--)
            {
                var (e, at) = dying[i];
                if (GameClock.Real < at) continue;
                dying.RemoveAt(i);
                if (!e) continue;
                e.Set("dead"); e.Removed = true;
            }
        }

        /// <summary>
        /// One half of a split silhouette: the snapshot sprite's mesh clipped against the cut line,
        /// drawn with the same material, texture and sorting, then moved away from the cut and faded
        /// (0.12 s delay, 0.9 s cubic ease-in, like the prototype tween).
        /// </summary>
        sealed class SplitHalf
        {
            GameObject go; Mesh mesh; Color[] cols;
            Vector3 basePos; Vector2 offset; float t;
            static readonly Color Ink = Palette.Silhouette;
            static Material fallback;

            public static SplitHalf Build(SpriteRenderer snap, Vector2 c, Vector2 n, int sgn)
            {
                var spr = snap.sprite;
                var sv = spr.vertices; var suv = spr.uv; var st = spr.triangles;
                var tr = snap.transform;
                // this half's side of the cut (the prototype's (-ny, nx) * sgn, converted to +y up)
                var side = new Vector2(n.y, -n.x) * sgn;
                var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
                var poly = new List<(Vector2 p, Vector2 uv)>(6); var next = new List<(Vector2 p, Vector2 uv)>(6);
                Vector2 W(int i)
                {
                    var v = sv[i];
                    if (snap.flipX) v.x = -v.x;
                    if (snap.flipY) v.y = -v.y;
                    return tr.TransformPoint(v);
                }
                for (int k = 0; k + 2 < st.Length; k += 3)
                {
                    poly.Clear();
                    for (int j = 0; j < 3; j++) poly.Add((W(st[k + j]), suv[st[k + j]]));
                    // Sutherland-Hodgman against the half plane dot(p - c, side) >= 0
                    next.Clear();
                    for (int j = 0; j < poly.Count; j++)
                    {
                        var a = poly[j]; var b = poly[(j + 1) % poly.Count];
                        float da = Vector2.Dot(a.p - c, side), db = Vector2.Dot(b.p - c, side);
                        if (da >= 0) next.Add(a);
                        if ((da >= 0) != (db >= 0))
                        {
                            float u = da / (da - db);
                            next.Add((Vector2.Lerp(a.p, b.p, u), Vector2.Lerp(a.uv, b.uv, u)));
                        }
                    }
                    if (next.Count < 3) continue;
                    int start = verts.Count;
                    foreach (var q in next) { verts.Add(q.p - c); uvs.Add(q.uv); }
                    for (int j = 1; j + 1 < next.Count; j++) { tris.Add(start); tris.Add(start + j); tris.Add(start + j + 1); }
                }
                if (tris.Count == 0) return null;

                var h = new SplitHalf();
                h.go = new GameObject("SplitHalf");
                h.basePos = new Vector3(c.x, c.y, tr.position.z);
                h.go.transform.position = h.basePos;
                h.mesh = new Mesh { name = "SplitHalf" };
                h.mesh.SetVertices(verts); h.mesh.SetUVs(0, uvs); h.mesh.SetTriangles(tris, 0);
                h.cols = new Color[verts.Count];
                for (int i = 0; i < h.cols.Length; i++) h.cols[i] = Ink;
                h.mesh.colors = h.cols;
                h.go.AddComponent<MeshFilter>().sharedMesh = h.mesh;
                var mr = h.go.AddComponent<MeshRenderer>();
                var mat = snap.sharedMaterial;
                if (!mat) mat = fallback ? fallback : fallback = new Material(Shader.Find("Sprites/Default"));
                mr.sharedMaterial = mat;
                mr.sortingLayerID = snap.sortingLayerID; mr.sortingOrder = snap.sortingOrder;
                var mpb = new MaterialPropertyBlock();
                mpb.SetTexture("_MainTex", spr.texture);
                mr.SetPropertyBlock(mpb);
                // the lower half also drops
                h.offset = side * 0.26f + (sgn > 0 ? new Vector2(0, -0.3f) : Vector2.zero);
                return h;
            }

            /// <summary>Advance on real time. True when finished.</summary>
            public bool Step(float dt)
            {
                if (!go) return true;
                t += dt;
                float k = Mathf.Clamp01((t - 0.12f) / 0.9f), ez = k * k * k;
                go.transform.position = basePos + (Vector3)(offset * ez);
                float a = 1 - ez;
                for (int i = 0; i < cols.Length; i++) cols[i].a = Ink.a * a;
                mesh.colors = cols;
                return k >= 1;
            }

            public void Dispose()
            {
                if (mesh) Object.Destroy(mesh);
                if (go) Object.Destroy(go);
            }
        }
    }
}
