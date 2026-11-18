using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Combat
{
    // Body of FxSystem (prototype fx.ts). Lengths in units, speeds u/s, angles CCW radians (+y up).
    // PartOpts.grav is a vertical acceleration on the Unity axis in u/s²: the prototype's
    // grav 600 (falls) is -6 here, grav -200 (rises) is +2. Drag is 1/s and unchanged.
    [RequireComponent(typeof(ShapeBatch))]
    public partial class FxSystem
    {
        [Tooltip("True for the layer in front of actors (World.FxTop).")]
        public bool top;

        interface ILife { float Life { get; set; } }
        struct Part { public Vector2 p, v; public float life, max, size, rot, vr, grav, drag; public Color color; public PartKind kind; public int seed; }
        struct ArcFx : ILife { public Vector2 c; public int f; public float r, a0, a1, life, max, width, tilt; public Color color; public float Life { get => life; set => life = value; } }
        struct StarFx : ILife { public Vector2 c; public float life, max, size; public Color color; public float Life { get => life; set => life = value; } }
        struct CrossFx : ILife { public Vector2 c; public float life, max, flickerAt, size; public float Life { get => life; set => life = value; } }
        struct SwirlFx : ILife { public Vector2 c; public float life, max, size; public float Life { get => life; set => life = value; } }
        struct RingFx : ILife { public Vector2 c; public float life, max, r0, r1, width, flat; public Color color; public float Life { get => life; set => life = value; } }
        struct LineFx : ILife { public Vector2 a, b; public float life, max, width; public Color color; public float Life { get => life; set => life = value; } }

        readonly List<Part> parts = new();
        readonly List<ArcFx> arcs = new();
        readonly List<StarFx> stars = new();
        readonly List<CrossFx> crosses = new();
        readonly List<SwirlFx> swirls = new();
        readonly List<RingFx> rings = new();
        readonly List<LineFx> lines = new();

        static readonly List<Vector2> outerPts = new(), innerPts = new();

        ShapeBatch batch;
        /// <summary>The ShapeBatch this layer draws into (same GameObject).</summary>
        public ShapeBatch Batch => batch ? batch : batch = GetComponent<ShapeBatch>();

        /// <summary>Live particle count (debug).</summary>
        public int Count => parts.Count + arcs.Count + stars.Count + crosses.Count + swirls.Count + rings.Count + lines.Count;

        // painted particles: normal blend (ink, paper, shards) and additive light (sparks, glows, flashes)
        SpriteBatch sprites, lights;

        void Awake()
        {
            if (top) World.FxTop = this; else World.Fx = this;
            sprites = MakeSprites("Fx Sprites", false, 1);
            lights = MakeSprites("Fx Lights", true, 2);
        }

        SpriteBatch MakeSprites(string name, bool additive, int above)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(transform, false);
            go.SetActive(false);
            var sb = go.AddComponent<SpriteBatch>();
            sb.additive = additive;
            var b = Batch;
            sb.sortingLayer = b ? b.sortingLayer : "FX";
            sb.sortingOrder = (b ? b.sortingOrder : 0) + above;
            go.SetActive(true);
            return sb;
        }

        /// <summary>Drop every live effect (scene restart, respawn).</summary>
        public void ClearAll()
        {
            parts.Clear(); arcs.Clear(); stars.Clear(); crosses.Clear(); swirls.Clear(); rings.Clear(); lines.Clear();
            if (Batch) { Batch.Clear(); Batch.Flush(); }
            if (sprites) { sprites.Clear(); sprites.Flush(); }
            if (lights) { lights.Clear(); lights.Flush(); }
        }

        // ---- spawning --------------------------------------------------------------
        partial void BurstImpl(Vector2 p, int n, Color color, float speed, PartKind kind, PartOpts o)
        {
            for (int i = 0; i < n; i++)
            {
                float a = Random.value * Mathf.PI * 2, sp = speed * (0.35f + Random.value * 0.65f);
                float max = (o.max ?? 0.5f) * (0.6f + Random.value * 0.6f);
                // an explicit size is used as is; only the default is randomized (prototype spread order)
                float size = o.size ?? 0.03f * (0.6f + Random.value * 0.8f);
                parts.Add(new Part
                {
                    p = p, v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp, size = size, color = color, kind = kind,
                    rot = Random.value * 6, vr = (Random.value - 0.5f) * 12, grav = o.grav ?? -6f, drag = o.drag ?? 2.5f,
                    life = max, max = max, seed = Random.Range(0, 1 << 20),
                });
            }
        }

        partial void DirectionalImpl(Vector2 p, int n, Color color, int dirX, float spread, float speed, PartKind kind, PartOpts o)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (dirX > 0 ? 0 : Mathf.PI) + (Random.value - 0.5f) * spread, sp = speed * (0.4f + Random.value * 0.6f);
                float max = (o.max ?? 0.35f) * (0.6f + Random.value * 0.6f);
                float size = o.size ?? 0.025f * (0.6f + Random.value * 0.8f);
                parts.Add(new Part
                {
                    p = p, v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp, size = size, color = color, kind = kind,
                    rot = a, vr = kind == PartKind.Spark ? 0 : (Random.value - 0.5f) * 10, grav = o.grav ?? -3f, drag = o.drag ?? 4f,
                    life = max, max = max, seed = Random.Range(0, 1 << 20),
                });
            }
        }

        partial void SlashImpl(Vector2 center, int f, float r, float a0, float a1, Color color, float width, float max, float tilt) =>
            arcs.Add(new ArcFx { c = center, f = f, r = r, a0 = a0, a1 = a1, life = max, max = max, color = color, width = width, tilt = tilt });

        partial void StarImpl(Vector2 p, float size, Color color, float max) =>
            stars.Add(new StarFx { c = p, life = max, max = max, size = size, color = color });

        partial void RedWarnImpl(Vector2 p, float total, float size)
        {
            float sw = Mathf.Min(0.16f, total * 0.3f);
            swirls.Add(new SwirlFx { c = p, life = sw, max = sw, size = 0.34f * size });
            crosses.Add(new CrossFx { c = p, life = total, max = total, flickerAt = 0.09f, size = 1.1f * size });
        }

        partial void RingImpl(Vector2 p, float r0, float r1, Color color, float max, float width, float flat) =>
            rings.Add(new RingFx { c = p, life = max, max = max, r0 = r0, r1 = r1, color = color, width = width, flat = flat });

        partial void LineImpl(Vector2 a, Vector2 b, Color color, float width, float max) =>
            lines.Add(new LineFx { a = a, b = b, life = max, max = max, color = color, width = width });

        // ---- update + draw ---------------------------------------------------------
        partial void StepImpl(float dt)
        {
            if (dt > 0)
            {
                for (int i = parts.Count - 1; i >= 0; i--)
                {
                    var q = parts[i];
                    float k = Mathf.Exp(-q.drag * dt);
                    q.v *= k;
                    q.v.y += q.grav * dt;
                    q.p += q.v * dt; q.rot += q.vr * dt;
                    q.life -= dt;
                    if (q.life <= 0) parts.RemoveAt(i); else parts[i] = q;
                }
                Age(arcs, dt);
                Age(stars, dt);
                Age(crosses, dt);
                Age(swirls, dt);
                Age(rings, dt);
                Age(lines, dt);
            }
            Draw();
        }

        static void Age<T>(List<T> list, float dt) where T : struct, ILife
        {
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var x = list[i];
                x.Life -= dt;
                if (x.Life <= 0) list.RemoveAt(i); else list[i] = x;
            }
        }

        static Color A(Color c, float a) => new(c.r, c.g, c.b, c.a * Mathf.Clamp01(a));
        static int Seg(float r) => Mathf.Clamp(Mathf.CeilToInt(r * 60f) + 6, 6, 24);

        void Draw()
        {
            var g = Batch;
            if (!g) return;
            g.Clear();
            if (sprites) sprites.Clear();
            if (lights) lights.Clear();
            foreach (var r in rings)
            {
                float t = 1 - r.life / r.max;
                float w = r.width * (1 - t);
                if (w > 0.0005f) g.Arc(r.c, r.r0 + (r.r1 - r.r0) * t, 0, Mathf.PI * 2, w, A(r.color, 1 - t), r.flat, 32);
            }
            foreach (var a in arcs)
            {
                float t = 1 - a.life / a.max;
                float span = a.a1 - a.a0;
                float head = a.a0 + span * Mathf.Min(1, t * 2.2f);
                float tail = a.a0 + span * Mathf.Max(0, t * 1.4f - 0.2f);
                const int n = 14;
                outerPts.Clear(); innerPts.Clear();
                for (int i = 0; i <= n; i++)
                {
                    float ang = tail + (head - tail) * (i / (float)n);
                    float w = Mathf.Sin(i / (float)n * Mathf.PI) * a.width * (1 - t * 0.6f);
                    float c = Mathf.Cos(ang), s = Mathf.Sin(ang);
                    outerPts.Add(a.c + new Vector2(c * (a.r + w * 0.5f) * a.f, s * (a.r + w * 0.5f) * (1 - a.tilt)));
                    innerPts.Add(a.c + new Vector2(c * (a.r - w * 0.5f) * a.f, s * (a.r - w * 0.5f) * (1 - a.tilt)));
                }
                g.Strip(outerPts, innerPts, A(a.color, 1 - t * 0.7f));
            }
            foreach (var l in lines)
            {
                float t = 1 - l.life / l.max;
                g.Line(l.a, l.b, l.width * (1 - t * 0.5f), A(l.color, 1 - t * t));
            }
            foreach (var q in parts)
            {
                float t = q.life / q.max;
                // painted pieces from the effect atlas (sizes: the old shapes' radius times the picture's margin)
                if (!sprites || !lights)
                {
                    g.Circle(q.p, q.size, A(q.color, t), Seg(q.size));
                    continue;
                }
                switch (q.kind)
                {
                    case PartKind.Ink:
                    {
                        // a drop that spreads a little as it lands and fades
                        float r = q.size * (0.5f + t * 0.6f) * 2.9f;
                        sprites.Sprite(SpriteBatch.Pick(SpriteBatch.InkFirst, SpriteBatch.InkCount, q.seed), q.p, r, r, q.seed * 0.37f, A(q.color, Mathf.Min(1, t * 1.6f)));
                        break;
                    }
                    case PartKind.Paper:
                    {
                        // torn talisman paper keeps its own yellow and red; the call's colour only tints it
                        var tint = Color.Lerp(q.color, Color.white, 0.7f);
                        float w = q.size * 4.2f;
                        // flutter: the scrap narrows as it turns edge-on
                        float flip = 0.35f + 0.65f * Mathf.Abs(Mathf.Cos(q.rot * 1.3f));
                        sprites.Sprite(SpriteBatch.Pick(SpriteBatch.PaperFirst, SpriteBatch.PaperCount, q.seed), q.p, w * flip, w, q.rot, A(tint, t));
                        break;
                    }
                    case PartKind.Shard:
                    {
                        float w = q.size * 3.3f;
                        sprites.Sprite(SpriteBatch.Pick(SpriteBatch.ShardFirst, SpriteBatch.ShardCount, q.seed), q.p, w, w, q.rot, A(q.color, Mathf.Min(1, t * 3f)));
                        break;
                    }
                    case PartKind.Spark:
                    {
                        // a streak of light along the flight, with a soft head
                        float sp = q.v.magnitude, len = 0.1f + sp * 0.035f;
                        var dir = sp > 1e-5f ? q.v / sp : Vector2.right;
                        float ang = Mathf.Atan2(dir.y, dir.x);
                        lights.Sprite(SpriteBatch.Streak, q.p - dir * len * 0.4f, len * 1.6f, Mathf.Max(0.05f, q.size * 6f), ang, A(q.color, t));
                        lights.Sprite(SpriteBatch.Glow, q.p, q.size * 7f, q.size * 7f, 0, A(q.color, t * 0.55f));
                        break;
                    }
                    case PartKind.Ash:
                        sprites.Sprite(SpriteBatch.Pick(SpriteBatch.InkFirst, SpriteBatch.InkCount, q.seed), q.p, q.size * 2.4f, q.size * 2.4f, q.rot, A(q.color, t * 0.8f));
                        break;
                    default:
                        // motes of light
                        lights.Sprite(SpriteBatch.Glow, q.p, q.size * 6f, q.size * 6f, 0, A(q.color, t));
                        break;
                }
            }
            foreach (var s in swirls)
            {
                float t = 1 - s.life / s.max;
                if (lights)
                {
                    // the red warning opens as a burst of red light instead of drawn spiral lines
                    float k0 = Mathf.SmoothStep(0, 1, t);
                    float sz0 = s.size * (1.2f + k0 * 2.2f);
                    if (sprites) sprites.Sprite(SpriteBatch.Glow, s.c, sz0 * 2.6f, sz0 * 2.6f, 0, A(Palette.RedDark, 0.55f * (1 - t)));
                    if (sprites) sprites.Sprite(SpriteBatch.Twinkle, s.c, sz0 * 1.6f, sz0 * 1.6f, t * 2f, A(Palette.Red, 0.9f * (1 - t)));
                    lights.Sprite(SpriteBatch.Glow, s.c, sz0 * 1.4f, sz0 * 1.4f, 0, A(new Color(1f, 0.05f, 0.06f), 0.4f * (1 - t)));
                    continue;
                }
                for (int k = 0; k < 3; k++)
                {
                    float b = t * 5 + k * 2.09f;
                    outerPts.Clear();
                    for (int i = 0; i <= 10; i++)
                    {
                        // negated so the swirl turns the same way on screen as the prototype (y down)
                        float a = -(b + i * 0.22f);
                        float r = s.size * (0.3f + i / 10f * 0.8f) * (1 - t * 0.4f);
                        outerPts.Add(s.c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                    }
                    g.Polyline(outerPts, (6 - k) / 100f, A(k == 0 ? Palette.RedDark : Palette.Red, 0.95f));
                }
            }
            foreach (var c in crosses)
            {
                float remain = c.life, t = 1 - c.life / c.max;
                bool white = remain <= c.flickerAt && remain > c.flickerAt - 0.06f;
                var col = white ? Color.white : Palette.Red;
                float pulse = 0.85f + Mathf.Sin(t * 40) * 0.15f;
                float sz = c.size * Mathf.Min(1, t * 6) * pulse;
                if (sz <= 0.0005f) continue;
                if (lights)
                {
                    // painted like the white glint: a soft bloom, a long horizontal streak and a twinkle,
                    // in red, flashing white for a moment just before the blow lands
                    float spin = 0.785f + Mathf.Sin(t * 9f) * 0.12f;
                    // additive red alone turns pink over the teal cave, so a blended red halo goes underneath
                    if (sprites && !white)
                    {
                        sprites.Sprite(SpriteBatch.Glow, c.c, sz * 3.2f, sz * 3.2f, 0, A(Palette.RedDark, 0.6f));
                        sprites.Sprite(SpriteBatch.Streak, c.c, sz * 5f, sz * 0.55f, 0, A(Palette.Red, 0.85f));
                        sprites.Sprite(SpriteBatch.Twinkle, c.c, sz * 1.9f, sz * 1.9f, spin, A(Palette.Red, 0.95f));
                    }
                    // the additive part only lights the red; it never adds green or blue, so it cannot go pink or white
                    var hot = white ? Color.white : new Color(1f, 0.05f, 0.06f, 1f);
                    lights.Sprite(SpriteBatch.Glow, c.c, sz * 1.4f, sz * 1.4f, 0, A(hot, white ? 0.8f : 0.35f));
                    lights.Sprite(SpriteBatch.Streak, c.c, sz * 5.2f, sz * (white ? 0.55f : 0.22f), 0, A(hot, white ? 1f : 0.5f));
                    lights.Sprite(SpriteBatch.Twinkle, c.c, sz * 1.5f, sz * 1.5f, spin, A(hot, white ? 1f : 0.55f));
                    continue;
                }
                g.Star(c.c, sz, sz * 0.12f, col);
                g.Line(c.c - new Vector2(sz * 2.4f, 0), c.c + new Vector2(sz * 2.4f, 0), white ? 0.03f : 0.02f, A(col, 0.8f));
                if (!white) g.Circle(c.c, sz * 0.12f, A(Palette.RedDark, 0.9f), Seg(sz * 0.12f));
            }
            foreach (var s in stars)
            {
                float t = 1 - s.life / s.max;
                float sz = s.size * (t < 0.3f ? t / 0.3f : 1 - (t - 0.3f) * 0.8f);
                if (sz <= 0.0005f) continue;
                if (lights)
                {
                    // a painted twinkle over a soft bloom instead of the hard eight-point star
                    float spin = (s.c.x * 13.1f + s.c.y * 7.7f) % 6.28f;
                    lights.Sprite(SpriteBatch.Glow, s.c, sz * 3.2f, sz * 3.2f, 0, A(s.color, 0.55f));
                    lights.Sprite(SpriteBatch.Twinkle, s.c, sz * 2.6f, sz * 2.6f, spin, s.color);
                }
                else
                {
                    g.Star(s.c, sz, sz * 0.14f, s.color);
                    g.Circle(s.c, sz * 0.35f, A(s.color, 0.35f), Seg(sz * 0.35f));
                }
            }
            g.Flush();
            if (sprites) sprites.Flush();
            if (lights) lights.Flush();
        }
    }
}
