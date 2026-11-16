using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Game.Stages;
using Game.Core;

namespace Game.EditorTools
{
    /// <summary>
    /// Paints a built stage's terrain: bakes a signed distance field of the ground tiles, puts one
    /// quad with the Game/TerrainSkin material over the level (the tilemap keeps its collider but stops
    /// drawing), and grows grass blades on top faces and hanging roots / tufts under ceilings.
    /// Zone colours switch at <c>surfaceY</c> (world y): above is the bamboo forest, below the cave.
    /// </summary>
    public static class TerrainSkinBuilder
    {
        const string Dir = "Assets/Art/Generated";
        const int R = 4;      // SDF pixels per tile
        const int Margin = 6; // tiles of padding around the level (sides and bottom read as rock)

        /// <summary>World rects (x, y, w, h) where no grass grows, e.g. under pool water. Set before Build.</summary>
        public static readonly List<Rect> NoGrass = new();
        /// <summary>World rects of pool beds: painted without grass strips, in a dark wet tone (up to four).</summary>
        public static readonly List<Rect> Wet = new();

        const int BlurPx = 4; // three box passes of radius 4 px (one tile) round corners by about a tile

        static void BoxBlur(float[] f, int w, int h, int r)
        {
            var tmp = new float[Mathf.Max(w, h)];
            float inv = 1f / (2 * r + 1);
            for (int y = 0; y < h; y++)
            {
                int o = y * w; float acc = 0;
                for (int k = -r; k <= r; k++) acc += f[o + Mathf.Clamp(k, 0, w - 1)];
                for (int x = 0; x < w; x++)
                {
                    tmp[x] = acc * inv;
                    acc += f[o + Mathf.Min(x + r + 1, w - 1)] - f[o + Mathf.Max(x - r, 0)];
                }
                for (int x = 0; x < w; x++) f[o + x] = tmp[x];
            }
            for (int x = 0; x < w; x++)
            {
                float acc = 0;
                for (int k = -r; k <= r; k++) acc += f[Mathf.Clamp(k, 0, h - 1) * w + x];
                for (int y = 0; y < h; y++)
                {
                    tmp[y] = acc * inv;
                    acc += f[Mathf.Min(y + r + 1, h - 1) * w + x] - f[Mathf.Max(y - r, 0) * w + x];
                }
                for (int y = 0; y < h; y++) f[y * w + x] = tmp[y];
            }
        }

        public static void Build(Tilemap tm, int wTiles, int hTiles, float T, float surfaceY, string key, Transform parent)
        {
            EnsureDir();
            bool Solid(int tx, int ty)
            {
                if (ty < 0) return false;                           // sky above the level
                if (tx < 0 || tx >= wTiles || ty >= hTiles) return true; // walls and floor beyond the edges
                return tm.HasTile(new Vector3Int(tx, -(ty + 1), 0));
            }

            // ---------------------------------------------------------------- signed distance field
            int gw = (wTiles + 2 * Margin) * R, gh = (hTiles + 2 * Margin) * R;
            var inside = new bool[gw * gh];
            for (int py = 0; py < gh; py++)
            {
                int ty = hTiles + Margin - 1 - py / R; // texture row 0 is the bottom
                for (int px = 0; px < gw; px++)
                    inside[py * gw + px] = Solid(px / R - Margin, ty);
            }
            var dIn = Edt(inside, gw, gh, true);   // inside pixels: distance to nearest outside pixel
            var dOut = Edt(inside, gw, gh, false); // outside pixels: distance to nearest inside pixel
            var tex = new Texture2D(gw, gh, TextureFormat.RHalf, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = key + "_TerrainSDF" };
            var px2 = new Color[gw * gh];
            float toWorld = T / R;
            var sd = new float[gw * gh];
            for (int i = 0; i < sd.Length; i++) sd[i] = inside[i] ? Mathf.Sqrt(dIn[i]) - 0.5f : -(Mathf.Sqrt(dOut[i]) - 0.5f);
            var sd0 = (float[])sd.Clone();
            // blur the distance field: flat walls and floors stay exactly where the tiles are (a distance
            // field is linear across them), while square corners and the 3-2-1 corner steps round off,
            // so tunnels and rooms read as carved rock instead of tile boxes
            for (int pass = 0; pass < 3; pass++) BoxBlur(sd, gw, gh, BlurPx);
            // a tile that collides always draws as rock: the blur may round room corners into fillets but
            // must never thin a two-tile wall or a ledge lip into open air
            for (int i = 0; i < sd.Length; i++) if (inside[i] && sd[i] < sd0[i]) sd[i] = sd0[i]; // max(blurred, exact): a flat clamp stretched the strips at convex corners
            for (int i = 0; i < px2.Length; i++) px2[i] = new Color(Mathf.Clamp(sd[i] * toWorld, -60, 60), 0, 0, 1);
            tex.SetPixels(px2); tex.Apply(false, false);
            string texPath = $"{Dir}/{key}_TerrainSDF.asset";
            var old = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (old)
            {
                if (old.width != gw || old.height != gh || old.format != TextureFormat.RHalf) old.Reinitialize(gw, gh, TextureFormat.RHalf, false);
                old.wrapMode = TextureWrapMode.Clamp; old.filterMode = FilterMode.Bilinear;
                old.SetPixels(px2); old.Apply(false, false);
                Object.DestroyImmediate(tex); tex = old; EditorUtility.SetDirty(old);
            }
            else AssetDatabase.CreateAsset(tex, texPath);

            // ---------------------------------------------------------------- material and quad
            var rock = RockTexture();
            string matPath = $"{Dir}/{key}_TerrainSkin.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Game/TerrainSkin")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = Shader.Find("Game/TerrainSkin");
            mat.SetTexture("_SDF", tex);
            mat.SetTexture("_RockTex", rock);
            float x0 = -Margin * T, y0 = -(hTiles + Margin) * T, w = (wTiles + 2 * Margin) * T, h = (hTiles + 2 * Margin) * T;
            mat.SetVector("_Rect", new Vector4(x0, y0, w, h));
            mat.SetFloat("_SurfaceY", surfaceY);
            mat.SetColor("_SurfBase", new Color(0.14f, 0.15f, 0.09f));
            mat.SetColor("_CaveBase", new Color(0.075f, 0.12f, 0.17f));
            mat.SetColor("_SurfMoss", new Color(0.45f, 0.62f, 0.2f));
            mat.SetColor("_CaveMoss", new Color(0.2f, 0.7f, 0.65f));
            mat.SetColor("_SurfRim", new Color(1f, 0.88f, 0.58f));
            mat.SetColor("_CaveRim", new Color(0.4f, 0.9f, 1f));
            mat.SetFloat("_InkDepth", 2.4f);
            mat.SetFloat("_EdgeNoise", 0.16f);
            mat.SetFloat("_MossWidth", 0.13f);
            for (int i = 0; i < 4; i++)
            {
                var r = i < Wet.Count ? Wet[i] : new Rect();
                mat.SetVector("_Wet" + i, i < Wet.Count ? new Vector4(r.xMin, r.yMin, r.xMax, r.yMax) : Vector4.zero);
            }
            // painted edge strips (Assets/Art/Backgrounds/GameMap/gm_kit_*.png): x height u, y surface line, z tile width u
            Texture2D Kit(string n, string fallback = null)
            {
                string path = $"Assets/Art/Backgrounds/GameMap/{n}.png";
                if (!File.Exists(path) && fallback != null) path = $"Assets/Art/Backgrounds/GameMap/{fallback}.png";
                var imp = AssetImporter.GetAtPath(path) as TextureImporter;
                if (imp && (imp.textureType != TextureImporterType.Default || imp.wrapModeU != TextureWrapMode.Repeat || imp.wrapModeV != TextureWrapMode.Clamp || imp.npotScale != TextureImporterNPOTScale.None))
                {
                    imp.textureType = TextureImporterType.Default; imp.alphaIsTransparency = true; imp.mipmapEnabled = true;
                    imp.npotScale = TextureImporterNPOTScale.None; // keep the strip's aspect (tile width is computed from it)
                    imp.wrapModeU = TextureWrapMode.Repeat; imp.wrapModeV = TextureWrapMode.Clamp;
                    imp.maxTextureSize = 2048; imp.textureCompression = TextureImporterCompression.CompressedHQ;
                    imp.SaveAndReimport();
                }
                return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            }
            Vector4 P(Texture2D t, float height, float line) => new(height, line, t ? height * t.width / (float)t.height : 4f, 0);
            var ledgeS = Kit("gm_kit_ledge_s"); var ledgeC = Kit("gm_kit_ledge_c");
            var wallS = Kit("gm_kit_wall_s"); var wallC = Kit("gm_kit_wall_c", "gm_kit_ledge_c");
            var ceilC = Kit("gm_kit_ceil_c");
            mat.SetTexture("_LedgeS", ledgeS); mat.SetVector("_LedgeSP", P(ledgeS, 1.5f, 0.135f));
            mat.SetTexture("_LedgeC", null); mat.SetVector("_LedgeCP", P(ledgeC, 1.25f, 0.095f)); // caves keep the procedural moss lip
            mat.SetTexture("_WallS", wallS); mat.SetVector("_WallSP", P(wallS, 1.1f, 0.158f));
            mat.SetTexture("_WallC", null); // cave walls stay plain rock (the painted wall strip read as streaky and busy) mat.SetVector("_WallCP", P(wallC, 1.1f, File.Exists("Assets/Art/Backgrounds/GameMap/gm_kit_wall_c.png") ? KitLine("gm_kit_wall_c", 0.1f) : 0.095f));
            mat.SetTexture("_CeilC", null); mat.SetVector("_CeilCP", P(ceilC, 1.9f, 0.43f));
            mat.SetTexture("_CeilS", ceilC); mat.SetVector("_CeilSP", P(ceilC, 1.9f, 0.43f));
            mat.SetColor("_StripTintS", new Color(0.92f, 0.95f, 0.88f, 1f));
            mat.SetColor("_StripTintC", new Color(0.9f, 0.95f, 1f, 1f));
            EditorUtility.SetDirty(mat);

            var root = new GameObject("TerrainSkin");
            root.transform.SetParent(parent, false);
            var q = new GameObject("Rock", typeof(MeshFilter), typeof(MeshRenderer));
            q.transform.SetParent(root.transform, false);
            q.GetComponent<MeshFilter>().sharedMesh = SaveMesh(Quad(x0, y0, w, h), key + "_TerrainQuad");
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat; mr.sortingLayerName = "Terrain"; mr.sortingOrder = 0;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;

            var tr = tm.GetComponent<TilemapRenderer>();
            if (tr) tr.enabled = false;

            // ---------------------------------------------------------------- grass, roots, tufts
            var rnd = new System.Random(key.GetHashCode());
            float Rand() => (float)rnd.NextDouble();
            var grass = new MeshBuilder();
            var grassBack = new MeshBuilder();
            var plantSpots = new List<Vector2>();
            var hang = new MeshBuilder();
            for (int ty = 0; ty < hTiles; ty++)
                for (int tx = 0; tx < wTiles; tx++)
                {
                    if (!Solid(tx, ty)) continue;
                    float wx = tx * T, wyTop = -ty * T, wyBot = -(ty + 1) * T;
                    bool cave = wyTop < surfaceY - 0.6f;
                    bool wet = false;
                    foreach (var nr in NoGrass) if (nr.Contains(new Vector2(wx + T * 0.5f, wyTop - 0.01f))) { wet = true; break; }
                    if (!Solid(tx, ty - 1) && !wet && !cave && Rand() < 0.42f) plantSpots.Add(new Vector2(wx + Rand() * T, wyTop));
                    if (!Solid(tx, ty - 1) && !wet && cave) // top face: soft, dense cave grass in two layers
                    {
                        // a gap now and then so it reads as tufts, not a hedge
                        float clump = Mathf.PerlinNoise(tx * 0.37f + 3.1f, ty * 0.21f);
                        // near a ledge end the grass thins out and stays short, so nothing pokes out past the lip
                        bool edgeL = !Solid(tx - 1, ty) || Solid(tx - 1, ty - 1), edgeR = !Solid(tx + 1, ty) || Solid(tx + 1, ty - 1);
                        bool edge = edgeL || edgeR;
                        if (edge) clump *= 0.45f;
                        int nBack = clump < 0.28f ? 2 : 7, nFront = clump < 0.28f ? 1 : 3;
                        for (int k = 0; k < nBack; k++) // behind the rock's lip: taller, darker, growing out from behind it
                        {
                            float bx = wx + (edgeL ? 0.35f : 0f) * T + (k + Rand()) / nBack * T * (edge ? 0.65f : 1f);
                            float hgt = (0.11f + Rand() * 0.14f) * (0.6f + clump * 0.6f);
                            float lean = (Rand() - 0.5f) * hgt * 0.6f;
                            float shade = 0.75f + Rand() * 0.3f;
                            grassBack.SoftBlade(new Vector2(bx, wyTop - 0.06f), 0.03f + Rand() * 0.024f, hgt, lean,
                                new Color(0.19f, 0.64f, 0.6f, 1) * shade, new Color(0.16f, 0.56f, 0.53f, 1) * shade, new Color(0.12f, 0.44f, 0.43f, 1) * shade, Rand(), 0.1f);
                        }
                        for (int k = 0; k < nFront; k++) // in front: shorter, lighter, catching the glow
                        {
                            float bx = wx + (edgeL ? 0.35f : 0f) * T + (k + Rand()) / nFront * T * (edge ? 0.65f : 1f);
                            float hgt = (0.07f + Rand() * 0.11f) * (0.6f + clump * 0.6f);
                            float lean = (Rand() - 0.5f) * hgt * 0.8f;
                            grass.SoftBlade(new Vector2(bx, wyTop - 0.02f), 0.026f + Rand() * 0.02f, hgt, lean,
                                new Color(0.22f, 0.72f, 0.66f, 1), new Color(0.19f, 0.64f, 0.6f, 1), new Color(0.15f, 0.53f, 0.51f, 1), Rand(), 0.15f);
                        }
                    }
                    if (!Solid(tx, ty + 1) && ty + 1 < hTiles) // ceiling: roots and stalactites
                    {
                        if (Rand() < (cave ? 0.75f : 0.55f))
                        {
                            float bx = wx + Rand() * T;
                            float len = cave ? 0.08f + Rand() * Rand() * 0.75f : 0.1f + Rand() * Rand() * 0.9f;
                            Color top = cave ? new Color(0.02f, 0.04f, 0.06f, 1) : new Color(0.05f, 0.05f, 0.03f, 1);
                            Color end = cave ? (Rand() < 0.22f ? new Color(0.3f, 1f, 0.95f, 1) : new Color(0.06f, 0.12f, 0.16f, 1)) : new Color(0.12f, 0.16f, 0.07f, 1);
                            hang.Blade(new Vector2(bx, wyBot + 0.05f), cave ? 0.05f + Rand() * 0.07f : 0.02f + Rand() * 0.02f, -len, (Rand() - 0.5f) * 0.05f, top, end, Rand(), end.g > 0.9f ? 1 : 0);
                        }
                    }
                }
            MakeLayer(root.transform, "Grass Back", grassBack, key + "_GrassBack", "Terrain", -1, 0.06f, 1.25f); // behind the rock: grows from behind the lip
            MakeLayer(root.transform, "Grass", grass, key + "_Grass", "Terrain", 2, 0.05f, 1.5f);
            // a clump needs flat ground under its whole width: true when the top face runs on at the same height
            bool FlatAt(float wx, float wyTop)
            {
                int tx = Mathf.FloorToInt(wx / T), ty = Mathf.RoundToInt(-wyTop / T);
                return Solid(tx, ty) && !Solid(tx, ty - 1);
            }
            Plants(root.transform, plantSpots, rnd, FlatAt);
            MakeLayer(root.transform, "Hanging", hang, key + "_Hang", "Terrain", 1, 0.012f, 0.6f);
        }

        /// <summary>
        /// Painted grass and fern clumps on forest top faces: sparse, mixed sizes and kinds, mirrored at
        /// random, swaying (Game/SpriteSway) and parting around the player. Drawn in front of the
        /// terrain and behind the actors.
        /// </summary>
        static void Plants(Transform parent, List<Vector2> spots, System.Random rnd, System.Func<float, float, bool> flatAt)
        {
            var sprites = new List<Sprite>();
            foreach (var n in new[] { "gm_plant_grass", "gm_plant_fern", "gm_plant_tuft" })
            {
                var sp = AssetDatabase.LoadAssetAtPath<Sprite>($"Assets/Art/Backgrounds/GameMap/{n}.png");
                if (sp) sprites.Add(sp);
            }
            if (sprites.Count == 0) return;
            string mp = $"{Dir}/GameMap_PlantSway.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (!mat) { mat = new Material(Shader.Find("Game/SpriteSway")); AssetDatabase.CreateAsset(mat, mp); }
            mat.shader = Shader.Find("Game/SpriteSway");
            EditorUtility.SetDirty(mat);
            var root = new GameObject("Plants").transform;
            root.SetParent(parent, false);
            float last = -99;
            foreach (var p in spots)
            {
                if (Mathf.Abs(p.x - last) < 0.55f) continue;   // keep clumps apart so they never line up into a fence
                last = p.x;
                var spr = sprites[rnd.Next(sprites.Count)];
                var go = new GameObject(spr.name);
                go.transform.SetParent(root, false);
                var r = go.AddComponent<SpriteRenderer>();
                r.sprite = spr; r.sharedMaterial = mat; r.flipX = rnd.NextDouble() < 0.5;
                float tone = 0.78f + (float)rnd.NextDouble() * 0.25f;
                r.color = new Color(tone, tone, tone * 0.95f, 1f);
                r.sortingLayerName = "Props"; r.sortingOrder = -3;
                float h = 0.32f + (float)rnd.NextDouble() * (float)rnd.NextDouble() * 0.45f;
                float sc = h / spr.bounds.size.y;
                // never wider than a metre, and only where the ground continues under both ends (no clump hanging off a ledge)
                if (spr.bounds.size.x * sc > 1.0f) sc = 1.0f / spr.bounds.size.x;
                float half = spr.bounds.size.x * sc * 0.5f + 0.12f;
                if (!flatAt(p.x - half, p.y) || !flatAt(p.x + half, p.y) || !flatAt(p.x, p.y)) { Object.DestroyImmediate(go); continue; }
                go.transform.localScale = new Vector3(sc, sc, 1);
                go.transform.position = new Vector3(p.x - spr.bounds.center.x * sc, p.y - 0.06f - spr.bounds.min.y * sc, 0);
            }
        }

        /// <summary>Surface line (share from the picture's top) of a kit strip, written by the kit processing script into gm_kit_lines.txt.</summary>
        static float KitLine(string name, float fallback)
        {
            const string f = "Assets/Art/Backgrounds/GameMap/gm_kit_lines.txt";
            if (!File.Exists(f)) return fallback;
            foreach (var line in File.ReadAllLines(f))
            {
                var p = line.Split(' ');
                if (p.Length == 2 && p[0] == name && float.TryParse(p[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v)) return v;
            }
            return fallback;
        }

        static void MakeLayer(Transform parent, string name, MeshBuilder mb, string meshKey, string layer, int order, float sway, float glow)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = SaveMesh(mb.Mesh(), meshKey);
            string matPath = $"{Dir}/{meshKey}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (!mat) { mat = new Material(Shader.Find("Game/GrassSway")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetFloat("_Sway", sway); mat.SetFloat("_Glow", glow);
            EditorUtility.SetDirty(mat);
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat; mr.sortingLayerName = layer; mr.sortingOrder = order;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        class MeshBuilder
        {
            readonly List<Vector3> v = new(); readonly List<Color> c = new(); readonly List<Vector2> uv = new(), uv2 = new(); readonly List<int> t = new();
            /// <summary>
            /// A soft grass blade: three segments tapering to a point, bending more toward the tip (lean grows
            /// with the square of the height), shaded from root through mid to tip, the tip slightly see-through.
            /// </summary>
            public void SoftBlade(Vector2 b, float halfW, float h, float lean, Color root, Color mid, Color tip, float phase, float glow)
            {
                int i = v.Count;
                float[] ts = { 0f, 0.38f, 0.72f, 1f };
                float[] ws = { 1f, 0.8f, 0.45f, 0f };
                for (int k = 0; k < 4; k++)
                {
                    float tt = ts[k];
                    var p = b + new Vector2(lean * tt * tt, h * tt);
                    var col = tt < 0.5f ? Color.Lerp(root, mid, tt / 0.5f) : Color.Lerp(mid, tip, (tt - 0.5f) / 0.5f);
                    if (k == 3) col.a *= 0.8f;
                    float g = glow * tt * tt;
                    if (k < 3)
                    {
                        v.Add(p + new Vector2(-halfW * ws[k], 0)); v.Add(p + new Vector2(halfW * ws[k], 0));
                        c.Add(col); c.Add(col);
                        uv.Add(new Vector2(tt, phase)); uv.Add(new Vector2(tt, phase));
                        uv2.Add(new Vector2(g, 0)); uv2.Add(new Vector2(g, 0));
                    }
                    else { v.Add(p); c.Add(col); uv.Add(new Vector2(1, phase)); uv2.Add(new Vector2(g, 0)); }
                }
                t.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2, i + 2, i + 3, i + 5, i + 2, i + 5, i + 4, i + 4, i + 5, i + 6 });
            }
            /// <summary>A tapered blade: base centre, half width, height (negative hangs down), tip lean.</summary>
            public void Blade(Vector2 b, float halfW, float h, float lean, Color root, Color tip, float phase, float glow)
            {
                int i = v.Count;
                Vector2 mid = b + new Vector2(lean * 0.4f, h * 0.55f), top = b + new Vector2(lean, h);
                v.Add(b + new Vector2(-halfW, 0)); v.Add(b + new Vector2(halfW, 0));
                v.Add(mid + new Vector2(-halfW * 0.55f, 0)); v.Add(mid + new Vector2(halfW * 0.55f, 0));
                v.Add(top);
                Color m = Color.Lerp(root, tip, 0.45f);
                c.Add(root); c.Add(root); c.Add(m); c.Add(m); c.Add(tip);
                uv.Add(new Vector2(0, phase)); uv.Add(new Vector2(0, phase)); uv.Add(new Vector2(0.55f, phase)); uv.Add(new Vector2(0.55f, phase)); uv.Add(new Vector2(1, phase));
                uv2.Add(Vector2.zero); uv2.Add(Vector2.zero); uv2.Add(new Vector2(glow * 0.3f, 0)); uv2.Add(new Vector2(glow * 0.3f, 0)); uv2.Add(new Vector2(glow, 0));
                t.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2, i + 2, i + 3, i + 4 });
            }
            public Mesh Mesh()
            {
                var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetUVs(1, uv2); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static Mesh Quad(float x0, float y0, float w, float h)
        {
            var m = new Mesh();
            m.vertices = new[] { new Vector3(x0, y0), new Vector3(x0 + w, y0), new Vector3(x0, y0 + h), new Vector3(x0 + w, y0 + h) };
            m.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Overwrites a saved mesh in place. CopySerialized changes the asset's data but leaves the GPU
        /// buffers alone, so a rebaked mesh kept drawing its old shape until the editor restarted.
        /// </summary>
        public static void CopyMesh(Mesh src, Mesh dst)
        {
            dst.Clear();
            dst.indexFormat = src.indexFormat;
            dst.SetVertices(src.vertices);
            if (src.colors.Length > 0) dst.SetColors(src.colors);
            var uv = new List<Vector2>(); src.GetUVs(0, uv); if (uv.Count > 0) dst.SetUVs(0, uv);
            var uv2 = new List<Vector2>(); src.GetUVs(1, uv2); if (uv2.Count > 0) dst.SetUVs(1, uv2);
            dst.SetTriangles(src.triangles, 0);
            dst.RecalculateBounds();
            EditorUtility.SetDirty(dst);
        }

        /// <summary>
        /// Rock secret covers on a painted map: draw the terrain's own rock over the hidden room (an SDF
        /// of the tiles with the room filled in), masked to the room, so the false wall reads as the
        /// cave wall around it instead of a flat black box. SecretCover fades it like its old art.
        /// </summary>
        public static void SkinCovers(Tilemap tm, int wTiles, int hTiles, float T, string key)
        {
            var baseMat = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/{key}_TerrainSkin.mat");
            if (!baseMat) return;
            foreach (var cv in Object.FindObjectsByType<SecretCover>(FindObjectsSortMode.None))
            {
                if (cv.style != CoverStyle.Rock) continue;
                var old = cv.transform.Find("Skin");
                if (old) Object.DestroyImmediate(old.gameObject);
                var b0 = cv.WorldBox;
                // the box plus any extra pieces, as tile rects (y down); b is their world bounds
                var pieces = new List<RectInt>();
                var worldRects = new List<Rect> { new Rect(b0.xMin, b0.yMin, b0.Width, b0.Height) };
                if (cv.extraBoxes != null) worldRects.AddRange(cv.extraBoxes);
                float bx0 = 1e9f, by0 = 1e9f, bx1 = -1e9f, by1 = -1e9f;
                foreach (var wr in worldRects)
                {
                    int ax0 = Mathf.RoundToInt(wr.xMin / T), ax1 = Mathf.RoundToInt(wr.xMax / T);
                    int ay0 = Mathf.RoundToInt(-wr.yMax / T), ay1 = Mathf.RoundToInt(-wr.yMin / T);
                    pieces.Add(new RectInt(ax0, ay0, ax1 - ax0, ay1 - ay0));
                    bx0 = Mathf.Min(bx0, wr.xMin); by0 = Mathf.Min(by0, wr.yMin); bx1 = Mathf.Max(bx1, wr.xMax); by1 = Mathf.Max(by1, wr.yMax);
                }
                var b = new Box(bx0, by0, bx1 - bx0, by1 - by0);
                int rx0 = Mathf.RoundToInt(b.xMin / T), rx1 = Mathf.RoundToInt((b.xMin + b.Width) / T);
                int ry0 = Mathf.RoundToInt(-(b.yMin + b.Height) / T), ry1 = Mathf.RoundToInt(-b.yMin / T);
                int m = 10, gx0 = rx0 - m, gy0 = ry0 - m, tw = rx1 - rx0 + 2 * m, th = ry1 - ry0 + 2 * m;
                bool Solid(int tx, int ty)
                {
                    foreach (var pc in pieces) if (tx >= pc.xMin && tx < pc.xMax && ty >= pc.yMin && ty < pc.yMax) return true;
                    if (ty < 0) return false;
                    if (tx < 0 || tx >= wTiles || ty >= hTiles) return true;
                    return tm.HasTile(new Vector3Int(tx, -(ty + 1), 0));
                }
                int gw = tw * R, gh = th * R;
                var inside = new bool[gw * gh];
                for (int py = 0; py < gh; py++)
                {
                    int ty = gy0 + th - 1 - py / R;
                    for (int px = 0; px < gw; px++) inside[py * gw + px] = Solid(gx0 + px / R, ty);
                }
                var dIn = Edt(inside, gw, gh, true);
                var dOut = Edt(inside, gw, gh, false);
                var sd = new float[gw * gh];
                for (int i = 0; i < sd.Length; i++) sd[i] = inside[i] ? Mathf.Sqrt(dIn[i]) - 0.5f : -(Mathf.Sqrt(dOut[i]) - 0.5f);
            var sd0 = (float[])sd.Clone();
                for (int pass = 0; pass < 3; pass++) BoxBlur(sd, gw, gh, BlurPx);
            // a tile that collides always draws as rock: the blur may round room corners into fillets but
            // must never thin a two-tile wall or a ledge lip into open air
            for (int i = 0; i < sd.Length; i++) if (inside[i] && sd[i] < sd0[i]) sd[i] = sd0[i]; // max(blurred, exact): a flat clamp stretched the strips at convex corners
                var px2 = new Color[gw * gh];
                float toWorld = T / R;
                for (int i = 0; i < px2.Length; i++) px2[i] = new Color(Mathf.Clamp(sd[i] * toWorld, -60, 60), 0, 0, 1);
                string id = string.IsNullOrEmpty(cv.secretId) ? cv.name.Replace(" ", "") : cv.secretId;
                string texPath = $"{Dir}/{key}_Cover_{id}_SDF.asset";
                var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (!tex) { tex = new Texture2D(gw, gh, TextureFormat.RHalf, false, true); AssetDatabase.CreateAsset(tex, texPath); }
                else if (tex.width != gw || tex.height != gh) tex.Reinitialize(gw, gh, TextureFormat.RHalf, false);
                tex.wrapMode = TextureWrapMode.Clamp; tex.filterMode = FilterMode.Bilinear;
                tex.SetPixels(px2); tex.Apply(false, false); EditorUtility.SetDirty(tex);

                string matPath = $"{Dir}/{key}_Cover_{id}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat) { mat = new Material(baseMat); AssetDatabase.CreateAsset(mat, matPath); }
                else mat.CopyPropertiesFromMaterial(baseMat);
                float wx0 = gx0 * T, wy0 = -(gy0 + th) * T;
                mat.SetTexture("_SDF", tex);
                mat.SetVector("_Rect", new Vector4(wx0, wy0, tw * T, th * T));
                // the room plus a little of the wall around it, so the fill meets the real rock softly
                float pad = 2.5f; // the rock darkens over 2.4u from any edge (_InkDepth): cover that whole band
                mat.SetVector("_Mask", new Vector4(b.xMin - pad, b.yMin - pad, b.xMin + b.Width + pad, b.yMin + b.Height + pad));
                mat.SetFloat("_Fade", 1); mat.SetFloat("_SolidOnly", 1);
                EditorUtility.SetDirty(mat);

                var q = new GameObject("Skin", typeof(MeshFilter), typeof(MeshRenderer));
                q.transform.SetParent(cv.transform, false);
                q.transform.position = Vector3.zero;
                float qp = pad + 0.3f;
                q.GetComponent<MeshFilter>().sharedMesh = SaveMesh(Quad(b.xMin - qp, b.yMin - qp, b.Width + 2 * qp, b.Height + 2 * qp), $"{key}_Cover_{id}_Quad");
                var mr = q.GetComponent<MeshRenderer>();
                mr.sharedMaterial = mat; mr.sortingLayerName = "FX"; mr.sortingOrder = 0;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
                cv.skin = mr;
                if (cv.art) cv.art.enabled = false;
                EditorUtility.SetDirty(cv);
            }
        }

        static Mesh SaveMesh(Mesh m, string key)
        {
            string p = $"{Dir}/{key}.asset";
            m.name = key;
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(p);
            if (old) { CopyMesh(m, old); old.name = key; return old; }
            AssetDatabase.CreateAsset(m, p);
            return m;
        }

        /// <summary>Tileable grey rock detail (periodic value noise with ridges), made once.</summary>
        static Texture2D RockTexture()
        {
            string p = $"{Dir}/RockDetail.png";
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t) return t;
            const int N = 512;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            float Hash(int x, int y, int per) { x = ((x % per) + per) % per; y = ((y % per) + per) % per; uint h = (uint)(x * 374761393 + y * 668265263); h = (h ^ (h >> 13)) * 1274126177; return (h & 0xffff) / 65535f; }
            float Noise(float x, float y, int per)
            {
                int ix = Mathf.FloorToInt(x), iy = Mathf.FloorToInt(y); float fx = x - ix, fy = y - iy;
                fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
                return Mathf.Lerp(Mathf.Lerp(Hash(ix, iy, per), Hash(ix + 1, iy, per), fx), Mathf.Lerp(Hash(ix, iy + 1, per), Hash(ix + 1, iy + 1, per), fx), fy);
            }
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float s = 0, a = 0.5f, f = 8; int per = 8;
                    for (int o = 0; o < 5; o++) { s += a * Noise(x / (float)N * f, y / (float)N * f, per); a *= 0.5f; f *= 2; per *= 2; }
                    float ridge = 1 - Mathf.Abs(Noise(x / (float)N * 16, y / (float)N * 16, 16) * 2 - 1);
                    float v = Mathf.Clamp01(s * 0.9f + 0.1f - Mathf.Pow(ridge, 12) * 0.35f);
                    px[y * N + x] = new Color(v, v, v, 1);
                }
            tex.SetPixels(px); tex.Apply();
            File.WriteAllBytes(p, tex.EncodeToPNG());
            AssetDatabase.ImportAsset(p);
            var imp = (TextureImporter)AssetImporter.GetAtPath(p);
            imp.textureType = TextureImporterType.Default; imp.sRGBTexture = false; imp.wrapMode = TextureWrapMode.Repeat; imp.mipmapEnabled = true;
            imp.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(p);
        }

        // Felzenszwalb squared Euclidean distance transform; target = pixels whose distance we want
        static float[] Edt(bool[] inside, int w, int h, bool forInside)
        {
            const float INF = 1e12f;
            var f = new float[w * h];
            for (int i = 0; i < f.Length; i++) f[i] = (inside[i] != forInside) ? 0 : INF; // seeds are the other side
            var tmp = new float[Mathf.Max(w, h)]; var d = new float[Mathf.Max(w, h)];
            var v = new int[Mathf.Max(w, h)]; var z = new float[Mathf.Max(w, h) + 1];
            for (int x = 0; x < w; x++)
            {
                for (int y = 0; y < h; y++) tmp[y] = f[y * w + x];
                Dt1(tmp, h, d, v, z);
                for (int y = 0; y < h; y++) f[y * w + x] = d[y];
            }
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++) tmp[x] = f[y * w + x];
                Dt1(tmp, w, d, v, z);
                for (int x = 0; x < w; x++) f[y * w + x] = d[x];
            }
            return f;
        }

        static void Dt1(float[] f, int n, float[] d, int[] v, float[] z)
        {
            int k = 0; v[0] = 0; z[0] = float.NegativeInfinity; z[1] = float.PositiveInfinity;
            for (int q = 1; q < n; q++)
            {
                double s = (((double)f[q] + q * q) - ((double)f[v[k]] + (double)v[k] * v[k])) / (2.0 * q - 2.0 * v[k]);
                while (s <= z[k])
                {
                    k--;
                    s = (((double)f[q] + q * q) - ((double)f[v[k]] + (double)v[k] * v[k])) / (2.0 * q - 2.0 * v[k]);
                }
                k++; v[k] = q; z[k] = (float)s; z[k + 1] = float.PositiveInfinity;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                d[q] = (q - v[k]) * (q - v[k]) + f[v[k]];
            }
        }

        static void EnsureDir()
        {
            if (AssetDatabase.IsValidFolder(Dir)) return;
            AssetDatabase.CreateFolder("Assets/Art", "Generated");
        }
    }
}
