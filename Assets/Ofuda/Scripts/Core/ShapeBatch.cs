using System.Collections.Generic;
using UnityEngine;

namespace Ofuda.Core
{
    /// <summary>
    /// Immediate-mode 2D shapes rebuilt into one mesh each frame: lines, arcs, circles, rects,
    /// polygons and stars in world units with per-shape colour. Used for hit effects, enemy
    /// talisman gauges and the execution overlay (motion and meters, not art: art is PNG).
    /// Call <see cref="Clear"/>, add shapes, then <see cref="Flush"/>.
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class ShapeBatch : MonoBehaviour
    {
        public string sortingLayer = "FX";
        public int sortingOrder;
        [Tooltip("Draw in screen-fixed camera space instead of the world (overlay).")]
        public bool followCamera;

        Mesh mesh;
        readonly List<Vector3> verts = new();
        readonly List<Color> cols = new();
        readonly List<int> tris = new();
        static Material mat;

        void Awake()
        {
            mesh = new Mesh { name = "ShapeBatch" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>();
            if (!mat) mat = Resources.Load<Material>("VertexColor");
            r.sharedMaterial = mat;
            r.sortingLayerName = sortingLayer;
            r.sortingOrder = sortingOrder;
        }

        public void SetSorting(string layer, int order)
        {
            sortingLayer = layer; sortingOrder = order;
            var r = GetComponent<MeshRenderer>();
            r.sortingLayerName = layer; r.sortingOrder = order;
        }

        public void Clear() { verts.Clear(); cols.Clear(); tris.Clear(); }

        public void Flush()
        {
            if (!mesh) return;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            // never culled: the mesh lives in world space at the object origin
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }

        void LateUpdate()
        {
            if (followCamera && Camera.main) { var p = Camera.main.transform.position; transform.position = new Vector3(p.x, p.y, 0); }
        }

        int V(Vector2 p, Color c) { verts.Add(new Vector3(p.x - (followCamera ? transform.position.x : 0), p.y - (followCamera ? transform.position.y : 0), 0)); cols.Add(c); return verts.Count - 1; }

        public void Tri(Vector2 a, Vector2 b, Vector2 c, Color col) { int i = V(a, col), j = V(b, col), k = V(c, col); tris.Add(i); tris.Add(j); tris.Add(k); }

        public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color col) { Tri(a, b, c, col); Tri(a, c, d, col); }

        public void Rect(float x, float y, float w, float h, Color col) => Quad(new(x, y), new(x + w, y), new(x + w, y + h), new(x, y + h), col);

        public void Line(Vector2 a, Vector2 b, float width, Color col)
        {
            var d = b - a; if (d.sqrMagnitude < 1e-10f) return;
            var n = new Vector2(-d.y, d.x).normalized * (width * 0.5f);
            Quad(a + n, b + n, b - n, a - n, col);
        }

        public void Circle(Vector2 c, float r, Color col, int seg = 20)
        {
            int ci = V(c, col), first = -1, prev = -1;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                int vi = V(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r, col);
                if (prev >= 0) { tris.Add(ci); tris.Add(prev); tris.Add(vi); } else first = vi;
                prev = vi;
            }
        }

        /// <summary>Filled ellipse with radii rx, ry.</summary>
        public void Ellipse(Vector2 c, float rx, float ry, Color col, int seg = 16)
        {
            int ci = V(c, col), prev = -1;
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                int vi = V(c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry), col);
                if (prev >= 0) { tris.Add(ci); tris.Add(prev); tris.Add(vi); }
                prev = vi;
            }
        }

        /// <summary>Stroked arc from a0 to a1 (radians, CCW). <paramref name="flat"/> squashes vertically.</summary>
        public void Arc(Vector2 c, float r, float a0, float a1, float width, Color col, float flat = 1f, int seg = 0)
        {
            if (seg <= 0) seg = Mathf.Max(4, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / (Mathf.PI * 2) * 32));
            Vector2 P(float a, float rr) => c + new Vector2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr * flat);
            for (int i = 0; i < seg; i++)
            {
                float t0 = a0 + (a1 - a0) * i / seg, t1 = a0 + (a1 - a0) * (i + 1) / seg;
                Quad(P(t0, r - width / 2), P(t1, r - width / 2), P(t1, r + width / 2), P(t0, r + width / 2), col);
            }
        }

        /// <summary>Filled convex or star-shaped polygon (fan from the first point's centroid).</summary>
        public void Poly(IReadOnlyList<Vector2> pts, Color col)
        {
            if (pts.Count < 3) return;
            var cen = Vector2.zero; foreach (var p in pts) cen += p; cen /= pts.Count;
            int ci = V(cen, col), start = verts.Count;
            foreach (var p in pts) V(p, col);
            for (int i = 0; i < pts.Count; i++) { tris.Add(ci); tris.Add(start + i); tris.Add(start + (i + 1) % pts.Count); }
        }

        /// <summary>Filled polygon given as two edges (a strip), e.g. a crescent: top and bottom have the same count.</summary>
        public void Strip(IReadOnlyList<Vector2> outer, IReadOnlyList<Vector2> inner, Color col)
        {
            int n = Mathf.Min(outer.Count, inner.Count);
            for (int i = 0; i < n - 1; i++) Quad(outer[i], outer[i + 1], inner[i + 1], inner[i], col);
        }

        static readonly List<Vector2> tmp = new();

        /// <summary>Eight-point star (prototype drawStar): outer radius R, inner r.</summary>
        public void Star(Vector2 c, float R, float r, Color col)
        {
            tmp.Clear();
            for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; float rad = i % 2 == 0 ? R : r; tmp.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad); }
            Poly(tmp, col);
        }

        /// <summary>Stroked open polyline.</summary>
        public void Polyline(IReadOnlyList<Vector2> pts, float width, Color col)
        {
            for (int i = 0; i < pts.Count - 1; i++) Line(pts[i], pts[i + 1], width, col);
        }
    }
}
