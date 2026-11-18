using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Game.Core;

namespace Game.Stages
{
    /// <summary>
    /// Layered painted backdrop for a map with a surface and caves (GameMap): each zone has its own
    /// stack of parallax pictures (far plate, far / mid layers, a near occluder), screen-fixed fog
    /// bands and light shafts. Layers are cut by world height in Game/BackdropLayer, so the forest
    /// only shows above <see cref="surfaceY"/> and the cave only below it. Also cross-fades the two
    /// zone post-processing volumes and the zone particle emitters by the camera's height.
    /// </summary>
    [ExecuteAlways]
    public class ZoneBackdrop : MonoBehaviour, IRealTick
    {
        public enum Zone { Surface, Cave, Both }
        public enum Kind { Tiled, ScreenBand, Shafts }

        [System.Serializable]
        public class Layer
        {
            public SpriteRenderer renderer;
            public Zone zone;
            public Kind kind = Kind.Tiled;
            [Tooltip("Share of the camera's horizontal motion the picture moves on screen: 0 fixed, 1 like the terrain, >1 foreground.")]
            public float scroll = 0.3f;
            [Tooltip("Share of the camera's vertical motion the picture moves on screen.")]
            public float scrollY = 0.1f;
            [Tooltip("Units from the screen bottom to the picture's bottom with the camera at the zone's reference height.")]
            public float screenBottom;
            [Tooltip("Displayed height in units.")]
            public float height = 8f;
            public Color tint = Color.white;
            public Color fog = Color.white;
            [Range(0, 1)] public float haze;
            [Range(0, 1)] public float bottomFog;
            [Tooltip("Share of the picture's height that fades out at the top, so a lowered layer has no hard upper edge.")]
            [Range(0, 1)] public float topFade;
            public float brightness = 1f;
            public bool additive;
            [Tooltip("Slow horizontal drift (u/s), for fog bands.")]
            public float drift;
            [Tooltip("Alpha pulse amount, for light shafts.")]
            public float pulse;
            [Tooltip("Thin out around the player (foreground occluders).")]
            public bool seeThrough;
            [Tooltip("Belongs to a special region (Region.id): shown only there, faded in by the region's weight. Empty = the base forest/cave stack.")]
            public string region = "";
            [Tooltip("Screen band (viewport y from, to, min alpha, on) where the layer thins out: foreground occluders keep to the top and bottom of the frame.")]
            public Vector4 actionBand;
            [Tooltip("Extra clip below the ground line for this layer (u), so cave occluders stay off the surface.")]
            public float clipMargin;
            [HideInInspector] public float offset;
        }

        [Tooltip("World y of the ground line between the forest and the caves.")]
        public float surfaceY = -16.8f;
        [Tooltip("Camera y at which surface layers sit at their screenBottom.")]
        public float surfaceRefY = -15f;
        [Tooltip("Camera y at which cave layers sit at their screenBottom.")]
        public float caveRefY = -28f;
        public float clipSoft = 0.8f;
        public List<Layer> layers = new();
        public Volume surfaceVolume, caveVolume;
        public ParticleSystem[] surfaceFx, caveFx;
        [System.Serializable]
        public class Foreground
        {
            public SpriteRenderer renderer;
            [Tooltip("World point the piece sits at when the camera is centred on it.")]
            public Vector2 anchor;
            [Tooltip("Extra parallax: 0.35 moves 1.35 times as fast as the terrain, on both axes.")]
            public float depth = 0.35f;
            [Tooltip("Vertical share of the extra parallax (smaller than horizontal so jumps do not make pieces slide).")]
            public float depthY = 0.2f;
        }
        [Tooltip("Foreground occluders placed in the level (leaves, ferns, stalactites), nearer than the terrain.")]
        public List<Foreground> foreground = new();

        /// <summary>
        /// A special place with its own mood (the giant tree grotto, the wraith's hollow, the night grove):
        /// its own backdrop layers, post volume, particles and rim light, faded in over the base stack
        /// while the camera is inside <see cref="area"/> (soft by <see cref="feather"/> on each side).
        /// </summary>
        [System.Serializable]
        public class Region
        {
            public string id;
            [Tooltip("World rectangle where the region is at full strength.")]
            public Rect area;
            [Tooltip("Fade distance outside the area: left, right, bottom, top (world units).")]
            public Vector4 feather = new(4, 4, 3, 3);
            public Volume volume;
            public ParticleSystem[] fx;
            public Color rim = Color.white;
            [Range(0, 1)] public float rimWeight = 1f;
            [System.NonSerialized] public float weight;

            public float WeightAt(Vector2 c)
            {
                float dx = c.x < area.xMin ? (area.xMin - c.x) / Mathf.Max(0.01f, feather.x) : c.x > area.xMax ? (c.x - area.xMax) / Mathf.Max(0.01f, feather.y) : 0f;
                float dy = c.y < area.yMin ? (area.yMin - c.y) / Mathf.Max(0.01f, feather.z) : c.y > area.yMax ? (c.y - area.yMax) / Mathf.Max(0.01f, feather.w) : 0f;
                float w = 1f - Mathf.Clamp01(Mathf.Max(dx, dy));
                return w * w * (3 - 2 * w);
            }
        }
        public List<Region> regions = new();
        /// <summary>Strength of the strongest special region at the camera (0 none).</summary>
        public static float RegionWeight;
        /// <summary>Id of that region, or null.</summary>
        public static string RegionId;
        public static float WeightOf(string id) { if (Instance) foreach (var r in Instance.regions) if (r.id == id) return r.weight; return 0f; }
        public static ZoneBackdrop Instance { get; private set; }

        [Tooltip("Read by other scripts: 0 forest, 1 cave, from the camera's height.")]
        public float caveWeight;
        /// <summary>How far into the caves the view is (0 forest, 1 cave), for props that should take the cave's light.</summary>
        public static float CaveLight;
        [Tooltip("Rim light on the player and enemies underground (the forest keeps the theme's warm rim).")]
        public Color caveRim = new(0.52f, 1f, 0.86f);
        Color surfaceRim; bool rimCaptured;

        MaterialPropertyBlock mpb;
        static readonly int FogId = Shader.PropertyToID("_FogColor"), HazeId = Shader.PropertyToID("_Haze"), BottomId = Shader.PropertyToID("_BottomFog"),
            LoId = Shader.PropertyToID("_ClipLo"), HiId = Shader.PropertyToID("_ClipHi"), SoftId = Shader.PropertyToID("_ClipSoft"),
            BrightId = Shader.PropertyToID("_Brightness"), AddId = Shader.PropertyToID("_Additive"), HoleId = Shader.PropertyToID("_Hole"), TopId = Shader.PropertyToID("_TopFade"), PlayerPosId = Shader.PropertyToID("_GamePlayerPos"), BandId = Shader.PropertyToID("_ActionBand");
        readonly Dictionary<ParticleSystem, float> baseRate = new();

        public int TickOrder => Core.TickOrder.Camera + 5;
        void OnEnable() { Instance = this; if (Application.isPlaying) GameLoop.Register(this); }
        void OnDisable() { if (Instance == this) Instance = null; if (Application.isPlaying) GameLoop.Unregister(this); }

        void LateUpdate()
        {
            if (!Application.isPlaying || !GameLoop.Instance) Layout(Camera.main, Application.isPlaying ? Time.unscaledDeltaTime : 0f);
        }

        public void RealTick(float dtR)
        {
            var cam = World.Camera ? World.Camera.GetComponent<Camera>() : Camera.main;
            Layout(cam, dtR);
        }

        void Layout(Camera cam, float dt)
        {
            if (!cam) return;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            // when the view grows past its normal size (the lift ride pulls the camera back), grow the
            // backdrop pictures with it so their edges never show as black bands
            float design = World.Camera ? World.Camera.orthoSize : halfH;
            zoomK = Mathf.Max(1f, halfH / Mathf.Max(0.01f, design));
            Vector2 c = cam.transform.position;
            float t = Application.isPlaying ? Time.unscaledTime : 0f;
            // grading, particles and sound hand over slowly while going down (the lift shaft is ~20u deep)
            caveWeight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.InverseLerp(surfaceY + 1.0f, surfaceY - 9f, c.y)));
            CaveLight = caveWeight;
            mpb ??= new MaterialPropertyBlock();
            // special regions: the strongest one at the camera takes over (they never overlap by design)
            float rw = 0f; Region top = null;
            foreach (var rg in regions)
            {
                rg.weight = rg.WeightAt(c);
                if (rg.weight > rw) { rw = rg.weight; top = rg; }
            }
            RegionWeight = rw; RegionId = top?.id;
            // rim light follows the zone: the theme's warm rim in the forest, mint in the caves
            if (Application.isPlaying)
            {
                if (!rimCaptured) { surfaceRim = World.Rim; rimCaptured = true; }
                var baseRim = Color.Lerp(surfaceRim, caveRim, caveWeight);
                World.Rim = top != null ? Color.Lerp(baseRim, top.rim, rw * top.rimWeight) : baseRim;
            }

            foreach (var l in layers)
            {
                var r = l.renderer;
                if (!r || !r.sprite) continue;
                bool cave = l.zone == Zone.Cave;
                float refY = cave ? caveRefY : surfaceRefY;
                bool special = !string.IsNullOrEmpty(l.region);
                float lw = 1f; // fade by the special region: its own layers come in, the base stack's go out
                if (special) { lw = 0f; foreach (var rg in regions) if (rg.id == l.region) { lw = rg.weight; break; } }
                // a far plate (sorting layer Sky) of the base stack stays opaque under a region's own plate,
                // so the cross-fade never shows the camera's clear colour through both
                else if (rw > 0f && r.sortingLayerName != "Sky") lw = 1f - rw;
                // skip layers whose zone is far off screen
                float lo = special ? -1e5f : l.zone == Zone.Cave ? -1e5f : l.zone == Zone.Surface ? surfaceY - 0.2f : -1e5f;
                // the forest fades out just under the ground line; the cave only fades in a few units lower, so
                // the top of a shaft reads as dark rock and the glow grows as you go down
                float hi = special ? 1e5f : l.zone == Zone.Cave ? surfaceY - 3.6f - l.clipMargin : 1e5f;
                float soft = l.zone == Zone.Cave ? 3.0f : 1.2f;
                bool visible = lw > 0.001f && c.y - halfH < hi + soft && c.y + halfH > lo - soft;
                if (r.enabled != visible) r.enabled = visible;
                if (!visible) continue;

                l.offset += l.drift * dt;
                switch (l.kind)
                {
                    case Kind.Tiled:
                        PlaceTiled(r, l, c, halfW, halfH, refY);
                        break;
                    case Kind.ScreenBand:
                    case Kind.Shafts:
                    {
                        float bottom = c.y - halfH + l.screenBottom * zoomK - (c.y - refY) * l.scrollY;
                        PlaceTiled(r, l, c, halfW, halfH, refY, bottom);
                        break;
                    }
                }

                var col = l.tint;
                if (l.pulse > 0) col.a *= 1 - l.pulse * (0.5f + 0.5f * Mathf.Sin(t * 0.35f + l.offset * 0.1f + l.screenBottom));
                col.a *= lw;
                if (r.color != col) r.color = col;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(FogId, l.fog);
                mpb.SetFloat(HazeId, l.haze);
                mpb.SetFloat(BottomId, l.bottomFog);
                mpb.SetFloat(TopId, l.topFade);
                mpb.SetVector(BandId, l.actionBand);
                mpb.SetFloat(LoId, lo); mpb.SetFloat(HiId, hi); mpb.SetFloat(SoftId, soft);
                mpb.SetFloat(BrightId, l.brightness);
                mpb.SetFloat(AddId, l.additive ? 1 : 0);
                var pl = World.Player;
                if (l.seeThrough && pl && Application.isPlaying) { var f = pl.Feet; mpb.SetVector(HoleId, new Vector4(f.x, f.y + 0.6f, 2.2f, 0.28f)); }
                else mpb.SetVector(HoleId, new Vector4(0, 0, 0, 1));
                r.SetPropertyBlock(mpb);
            }

            // foreground pieces: anchored in the world, pushed away from the view centre by their depth
            var pl2 = World.Player;
            if (pl2 && pl2.Motor) Shader.SetGlobalVector(PlayerPosId, new Vector4(pl2.Feet.x, pl2.Feet.y, Mathf.Clamp(pl2.Motor.Vx, -6, 6), 0));
            foreach (var f in foreground)
            {
                var r = f.renderer;
                if (!r) continue;
                var p = f.anchor + Vector2.Scale(f.anchor - c, new Vector2(f.depth, f.depthY));
                bool vis = Mathf.Abs(p.x - c.x) < halfW + 5f && Mathf.Abs(p.y - c.y) < halfH + 5f;
                if (r.enabled != vis) r.enabled = vis;
                if (!vis) continue;
                var tp = new Vector3(p.x, p.y, r.transform.position.z);
                if (r.transform.position != tp) r.transform.position = tp;
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(LoId, -1e5f); mpb.SetFloat(HiId, 1e5f); mpb.SetFloat(HazeId, 0); mpb.SetFloat(BottomId, 0); mpb.SetFloat(TopId, 0);
                mpb.SetFloat(BrightId, 1); mpb.SetFloat(AddId, 0); mpb.SetVector(BandId, Vector4.zero);
                if (pl2 && Application.isPlaying) { var ft = pl2.Feet; mpb.SetVector(HoleId, new Vector4(ft.x, ft.y + 0.6f, 1.8f, 0.3f)); }
                else mpb.SetVector(HoleId, new Vector4(0, 0, 0, 1));
                r.SetPropertyBlock(mpb);
            }

            if (surfaceVolume) surfaceVolume.weight = (1 - caveWeight) * (1 - rw);
            if (caveVolume) caveVolume.weight = caveWeight * (1 - rw);
            foreach (var rg in regions) if (rg.volume) rg.volume.weight = rg.weight;
            if (Application.isPlaying)
            {
                Emit(surfaceFx, (1 - caveWeight) * (1 - rw), c);
                Emit(caveFx, caveWeight * (1 - rw), c);
                foreach (var rg in regions) Emit(rg.fx, rg.weight, c);
            }
        }

        void Emit(ParticleSystem[] list, float w, Vector2 c)
        {
            if (list == null) return;
            foreach (var ps in list)
            {
                if (!ps) continue;
                if (!baseRate.ContainsKey(ps)) baseRate[ps] = ps.emission.rateOverTimeMultiplier;
                var em = ps.emission;
                em.rateOverTimeMultiplier = baseRate[ps] * w;
                var p = ps.transform.position;
                ps.transform.position = new Vector3(c.x, c.y, p.z);
            }
        }

        // horizontally tiled picture scaled to l.height, scrolled by l.scroll, covering the view
        static float zoomK = 1f;
        /// <summary>How much the backdrop layers are grown this frame because the view is pulled back (1 = normal).</summary>
        public static float ZoomK => zoomK;

        static void PlaceTiled(SpriteRenderer r, Layer l, Vector2 c, float halfW, float halfH, float refY, float? fixedBottom = null)
        {
            var sz = r.sprite.bounds.size;
            float s = l.height * zoomK / Mathf.Max(0.01f, sz.y), tileW = sz.x * s;
            if (r.drawMode != SpriteDrawMode.Tiled) { r.drawMode = SpriteDrawMode.Tiled; r.tileMode = SpriteTileMode.Continuous; }
            // the picture's world x origin: moving l.scroll of the camera's motion on screen
            // scaled about the view centre: the picture point under the centre stays put when zoomK changes
            // (scaling about the picture origin slid the whole backdrop sideways while the lift zoomed)
            float originX = c.x - (c.x * l.scroll - l.offset) * zoomK;
            float viewL = c.x - halfW - tileW * 0.25f;
            float left = originX + Mathf.Floor((viewL - originX) / tileW) * tileW;
            int n = Mathf.CeilToInt((c.x + halfW + tileW * 0.25f - left) / tileW) + 1;
            var size = new Vector2(n * sz.x, sz.y);
            if (r.size != size) r.size = size;
            var scale = new Vector3(s, s, 1);
            if (r.transform.localScale != scale) r.transform.localScale = scale;
            float bottom = fixedBottom ?? c.y - halfH + l.screenBottom * zoomK - (c.y - refY) * l.scrollY;
            var spr = r.sprite;
            var piv = new Vector2(spr.pivot.x / spr.rect.width, spr.pivot.y / spr.rect.height);
            var min = -Vector2.Scale(piv, r.size);
            var pos = new Vector3(left - min.x * s, bottom - min.y * s, r.transform.position.z);
            if (r.transform.position != pos) r.transform.position = pos;
        }
    }
}
