using System.Collections.Generic;
using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Painted effect sprites rebuilt into one mesh each frame, like <see cref="ShapeBatch"/> but textured:
    /// every quad shows one cell of the effect atlas (Resources/FxAtlas: ink drops, torn talisman paper,
    /// jar shards, soft lights, a talisman, a knot), tinted by its vertex colour. Two blends: normal
    /// (Resources/FxAtlas material) and additive light (Resources/FxAtlasAdd).
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public class SpriteBatch : MonoBehaviour
    {
        /// <summary>Atlas grid (FxAtlas.png: 8 x 4 cells of 256 px).</summary>
        public const int Cols = 8, Rows = 4;

        // atlas cells (see the atlas builder in the art scripts)
        public const int InkFirst = 0, InkCount = 9;
        public const int PaperFirst = 9, PaperCount = 9;
        public const int ShardFirst = 18, ShardCount = 9;
        public const int Glow = 27, Streak = 28, Twinkle = 29, Talisman = 30, Knot = 31;

        public bool additive;
        public string sortingLayer = "FX";
        public int sortingOrder;

        Mesh mesh;
        readonly List<Vector3> verts = new();
        readonly List<Vector2> uvs = new();
        readonly List<Color> cols = new();
        readonly List<int> tris = new();

        void Awake()
        {
            mesh = new Mesh { name = "SpriteBatch" };
            mesh.MarkDynamic();
            GetComponent<MeshFilter>().sharedMesh = mesh;
            var r = GetComponent<MeshRenderer>();
            r.sharedMaterial = Resources.Load<Material>(additive ? "FxAtlasAdd" : "FxAtlas");
            r.sortingLayerName = sortingLayer;
            r.sortingOrder = sortingOrder;
        }

        public void SetSorting(string layer, int order)
        {
            sortingLayer = layer; sortingOrder = order;
            var r = GetComponent<MeshRenderer>();
            r.sortingLayerName = layer; r.sortingOrder = order;
        }

        public void Clear() { verts.Clear(); uvs.Clear(); cols.Clear(); tris.Clear(); }

        public void Flush()
        {
            if (!mesh) return;
            mesh.Clear();
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.SetTriangles(tris, 0);
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 100000f);
        }

        /// <summary>Atlas cell <paramref name="cell"/> centred on <paramref name="c"/>, <paramref name="w"/> x <paramref name="h"/> world units, turned by <paramref name="rot"/> radians.</summary>
        public void Sprite(int cell, Vector2 c, float w, float h, float rot, Color col)
        {
            if (col.a <= 0.002f) return;
            float cs = Mathf.Cos(rot), sn = Mathf.Sin(rot);
            Vector2 ax = new Vector2(cs, sn) * (w * 0.5f), ay = new Vector2(-sn, cs) * (h * 0.5f);
            int cx = cell % Cols, cy = cell / Cols;
            // a hair inside the cell so neighbours never bleed in
            const float e = 0.004f;
            float u0 = (cx + e) / Cols, u1 = (cx + 1 - e) / Cols;
            float v1 = 1f - (cy + e) / Rows, v0 = 1f - (cy + 1 - e) / Rows;
            int i = verts.Count;
            verts.Add(c - ax - ay); uvs.Add(new Vector2(u0, v0));
            verts.Add(c + ax - ay); uvs.Add(new Vector2(u1, v0));
            verts.Add(c + ax + ay); uvs.Add(new Vector2(u1, v1));
            verts.Add(c - ax + ay); uvs.Add(new Vector2(u0, v1));
            cols.Add(col); cols.Add(col); cols.Add(col); cols.Add(col);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>A stable variant of a cell range for <paramref name="seed"/>.</summary>
        public static int Pick(int first, int count, int seed) => first + (int)((uint)seed % (uint)count);
    }
}
