using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Stages
{
    /// <summary>
    /// Background layers (prototype parallax.ts): day and night sky plates cross-faded by the
    /// time of day, far and mid bamboo with a vertical tint gradient, the sun glow and light
    /// shafts (additive), two fog bands, the painted ground strip (flat duel only), drifting
    /// petals / embers / fireflies, and the near bamboo in front of everything, which fades while
    /// it covers the player. Tiled layers follow the camera and scroll by their factor; the glow,
    /// shaft and fog pictures are fixed to the screen like the prototype's. Previews in edit mode.
    /// </summary>
    [ExecuteAlways]
    public class Parallax : MonoBehaviour, IRealTick
    {
        public enum Kind { SkyDay, SkyNight, Far, Mid, Ground, Near, SunFar, FogFar, Shafts, SunMid, FogMid }

        [System.Serializable]
        public class Layer
        {
            public Kind kind;
            public SpriteRenderer renderer;
            [Tooltip("Share of the camera's horizontal motion the picture scrolls by (prototype tilePositionX factor).")]
            public float factor = 0.5f;
            [Tooltip("Units from the screen bottom to the layer's bottom edge, with the camera at the level top.")]
            public float bottom;
            [Tooltip("Share of the camera's vertical motion the layer follows on screen (far 0.05, mid 0.11).")]
            public float drift;
            [Tooltip("Displayed height in units (the width follows the picture's aspect).")]
            public float height = 7.2f;
        }

        [Tooltip("Time of day: 0 day, 1 dusk, 2 night. Set by the stage director.")]
        [Range(0, 2)] public float theme;
        [Tooltip("Tiered maps: the foreground stays faint (0.2, 0.06 over the player). Off for the flat duel (0.95, 0.38).")]
        public bool light = true;
        [Tooltip("Level top in world y; vertical drift is measured from here.")]
        public float levelTop;
        public List<Layer> layers = new();
        [Tooltip("Petals, embers and fireflies behind the terrain and in front of the near bamboo.")]
        public ShapeBatch motesBack, motesFront;

        // the prototype's view is 1280 x 720 px = 12.8 x 7.2 u and its layers are laid out from that
        // view's left edge, so a wider window shows more picture without shifting what is under the centre
        const float RefHalfW = 6.4f, RefHalfH = 3.6f;

        float nearFade = 0.95f;
        static readonly int TopColorId = Shader.PropertyToID("_TopColor");
        MaterialPropertyBlock mpb;

        struct Mote { public float x, y, vx, vy, ph, size, depth; }
        readonly List<Mote> motes = new();

        public int TickOrder => Core.TickOrder.Camera + 5; // after the camera moved

        void OnEnable() { if (Application.isPlaying) GameLoop.Register(this); }
        void OnDisable() { if (Application.isPlaying) GameLoop.Unregister(this); }

        void LateUpdate()
        {
            if (!Application.isPlaying) Layout(Camera.main, 0f, true);
            // scenes without a game loop (the title) drive the layers themselves
            else if (!GameLoop.Instance) { float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f); Layout(Camera.main, dt, false); Motes(Camera.main, dt); }
        }

        public void RealTick(float dtR)
        {
            var cam = World.Camera ? World.Camera.GetComponent<Camera>() : Camera.main;
            Layout(cam, dtR, false);
            Motes(cam, dtR);
        }

        static Color Lerp(uint a, uint b, float t) => Color.Lerp(Palette.Hex(a), Palette.Hex(b), t);
        static Color WithA(Color c, float a) { c.a = a; return c; }

        void Layout(Camera cam, float dt, bool preview)
        {
            if (!cam) return;
            float halfH = cam.orthographicSize, halfW = halfH * cam.aspect;
            Vector2 c = cam.transform.position;
            float sy = Mathf.Max(0, levelTop - (c.y + halfH)); // how far the view is below the level top
            // CameraRig.ViewScale (a wider boss-fight view): everything but the ground strip is laid out for
            // the normal view, then scaled by k about the view centre, so the pictures still fill the frame
            float k = Application.isPlaying && World.Camera ? World.Camera.ViewScale : 1f;
            float vHalfH = halfH / k, vHalfW = halfW / k;
            float viewLeft = c.x - RefHalfW;                     // prototype cam.scrollX, in units
            float viewTop = c.y + RefHalfH;
            float sxPx = viewLeft * 100f, syPx = sy * 100f;
            float real = !Application.isPlaying ? 0f : GameLoop.Instance ? GameClock.Real : Time.unscaledTime;
            var th = Palette.At(theme);
            float nightA = Mathf.Clamp01(theme - 1);
            float sun = (1 - nightA) * (theme < 1 ? 1 : 1 - (theme - 1) * 0.4f);
            Color sunTint = nightA > 0.5f ? Palette.Hex(0x8ea4e8) : Lerp(0xffc870, 0xff9040, Mathf.Min(1, theme));
            float wideHalf = Mathf.Max(RefHalfW, vHalfW);

            foreach (var l in layers)
            {
                var r = l.renderer;
                if (!r || !r.sprite) continue;
                Color tint = r.color;
                switch (l.kind)
                {
                    // screen-fixed pictures, placed in prototype pixels from the view's top-left
                    case Kind.FogFar:
                        PlaceRect(r, c.x - wideHalf, viewTop - (330 - syPx * 0.05f) / 100f, wideHalf * 2, 3.6f);
                        tint = WithA(th.fog, th.fogA * 2.2f);
                        break;
                    case Kind.FogMid:
                        PlaceRect(r, c.x - wideHalf, viewTop - (430 - syPx * 0.11f) / 100f, wideHalf * 2, 2.6f);
                        tint = WithA(th.fog, th.fogA * 1.6f);
                        break;
                    case Kind.Shafts:
                        PlaceRect(r, viewLeft + (1280 * 0.55f - (sxPx * 0.1f) % 400f) / 100f - 4.5f, viewTop + 0.4f, 9f, 7f);
                        tint = WithA(th.ambient, (1 - nightA) * 0.5f + 0.06f + Mathf.Sin(real / 1700f) * 0.04f);
                        break;
                    case Kind.SunFar:
                        PlaceCentred(r, viewLeft + (1280 * 0.7f - (sxPx * 0.02f) % 60f) / 100f, viewTop - (-syPx * 0.05f + 720 * 0.18f) / 100f, 26f, 18f);
                        tint = WithA(sunTint, sun + nightA * 0.12f + Mathf.Sin(real / 2600f) * 0.03f);
                        break;
                    case Kind.SunMid:
                        PlaceCentred(r, viewLeft + 1280 * 0.72f / 100f, viewTop - (-syPx * 0.11f + 720 * 0.1f) / 100f, 28f, 19f);
                        tint = WithA(sunTint, sun * 0.62f + nightA * 0.05f);
                        break;
                    case Kind.Ground: // the painted floor lines up with the real floor: never scaled
                        PlaceTiled(r, l, c, halfW, halfH, viewLeft, sy);
                        break;
                    default:
                        PlaceTiled(r, l, c, vHalfW, vHalfH, viewLeft, sy);
                        break;
                }
                bool scaled = k != 1f && l.kind != Kind.Ground;
                if (scaled) ScaleAbout(r.transform, c, k);

                switch (l.kind)
                {
                    case Kind.SkyDay:
                        tint = theme < 1 ? Lerp(0xffffff, 0xffa688, theme) : Lerp(0xffa688, 0xffffff, nightA);
                        break;
                    case Kind.SkyNight:
                        tint = new Color(1, 1, 1, nightA);
                        break;
                    case Kind.Far:
                        tint = WithA(th.far, 0.82f);
                        SetTop(r, WithA(Color.Lerp(th.far, Color.white, 0.25f), 0.82f));
                        break;
                    case Kind.Mid:
                        tint = WithA(th.mid, 0.95f);
                        SetTop(r, WithA(Color.Lerp(th.mid, Color.white, 0.12f), 0.95f));
                        break;
                    case Kind.Ground:
                        tint = th.ground;
                        break;
                    case Kind.Near:
                    {
                        float cover = preview ? 0 : Coverage(l, (scaled ? k : 1f) * l.height / Mathf.Max(0.01f, r.sprite.bounds.size.y));
                        float open = light ? 0.2f : 0.95f, hidden = light ? 0.06f : 0.38f;
                        if (preview) nearFade = open;
                        else nearFade += ((cover > 0.4f ? hidden : open) - nearFade) * Mathf.Min(1, dt * 8);
                        tint = WithA(light ? Palette.Hex(0x0d0b08) : th.near, nearFade);
                        break;
                    }
                }
                if (r.color != tint) r.color = tint;
            }
        }

        // a horizontally tiled picture: whole tiles only, so Unity's tiling lines up with the rectangle's edges
        static void PlaceTiled(SpriteRenderer r, Layer l, Vector2 c, float halfW, float halfH, float viewLeft, float sy)
        {
            var sz = r.sprite.bounds.size;
            float s = l.height / Mathf.Max(0.01f, sz.y), tileW = sz.x * s;
            if (r.drawMode != SpriteDrawMode.Tiled) r.drawMode = SpriteDrawMode.Tiled;
            float left = viewLeft - Mathf.Repeat(viewLeft * l.factor, tileW); // prototype tilePositionX = scrollX * factor
            float needLeft = c.x - halfW;
            if (left > needLeft) left -= Mathf.Ceil((left - needLeft) / tileW) * tileW;
            int n = Mathf.CeilToInt((c.x + halfW - left) / tileW) + 1;
            var size = new Vector2(n * sz.x, sz.y);
            if (r.size != size) r.size = size;
            var scale = new Vector3(s, s, 1);
            if (r.transform.localScale != scale) r.transform.localScale = scale;
            float bottom = c.y - halfH + l.bottom + sy * l.drift;
            // offset by the pivot so the tiled rectangle's bottom-left lands on (left, bottom)
            var min = RectMin(r);
            var pos = new Vector3(left - min.x * s, bottom - min.y * s, r.transform.position.z);
            if (r.transform.position != pos) r.transform.position = pos; // unchanged values keep the edit-mode scene clean
        }

        // stretch a single picture over a rectangle given by its left and top edges
        static void PlaceRect(SpriteRenderer r, float x0, float yTop, float w, float h)
        {
            if (r.drawMode != SpriteDrawMode.Simple) r.drawMode = SpriteDrawMode.Simple;
            var b = r.sprite.bounds;
            var scale = new Vector3(w / b.size.x, h / b.size.y, 1);
            if (r.transform.localScale != scale) r.transform.localScale = scale;
            var pos = new Vector3(x0 - b.min.x * scale.x, yTop - h - b.min.y * scale.y, r.transform.position.z);
            if (r.transform.position != pos) r.transform.position = pos;
        }

        static void ScaleAbout(Transform t, Vector2 c, float k)
        {
            var p = t.position;
            t.position = new Vector3(c.x + (p.x - c.x) * k, c.y + (p.y - c.y) * k, p.z);
            t.localScale = new Vector3(t.localScale.x * k, t.localScale.y * k, 1);
        }

        static void PlaceCentred(SpriteRenderer r, float cx, float cy, float w, float h) => PlaceRect(r, cx - w / 2, cy + h / 2, w, h);

        void SetTop(SpriteRenderer r, Color top)
        {
            mpb ??= new MaterialPropertyBlock();
            r.GetPropertyBlock(mpb);
            mpb.SetColor(TopColorId, top);
            r.SetPropertyBlock(mpb);
        }

        // ambient particles: petals by day, embers at dusk, fireflies at night (screen-fixed, like the prototype)
        void Motes(Camera cam, float dt)
        {
            if (!motesBack || !motesFront || !cam) return;
            if (motes.Count == 0) for (int i = 0; i < 70; i++) motes.Add(NewMote(true));
            motesBack.Clear(); motesFront.Clear();
            Vector2 c = cam.transform.position;
            float viewLeft = c.x - RefHalfW, viewTop = c.y + RefHalfH, sxPx = viewLeft * 100f;
            int kind = theme < 0.7f ? 0 : theme < 1.6f ? 1 : 2; // petal, ember, firefly
            Vector2 W(float px, float py) => new(viewLeft + px / 100f, viewTop - py / 100f);
            for (int i = 0; i < motes.Count; i++)
            {
                var m = motes[i];
                m.ph += dt;
                if (kind == 2) { m.x += Mathf.Sin(m.ph * 0.8f) * 18 * dt - 8 * dt; m.y += Mathf.Cos(m.ph * 0.6f) * 14 * dt; }
                else { m.x += (m.vx + Mathf.Sin(m.ph * 1.7f) * 30) * dt; m.y += m.vy * dt * (kind == 1 ? -0.6f : 1); }
                float par = (sxPx * (0.3f + m.depth)) % 1280f;
                float x = (m.x - par) % 1280f; if (x < 0) x += 1280f;
                if (m.y > 720 + 20) { m = NewMote(); m.y = -10; }
                if (m.y < -30) { m = NewMote(); m.y = 720 + 10; }
                motes[i] = m;
                var target = m.depth > 0.75f ? motesFront : motesBack;
                float sz = m.size * (0.6f + m.depth);
                if (kind == 0)
                {
                    float cs = Mathf.Cos(m.ph * 3), w = sz * 1.6f, h = sz * 0.8f;
                    target.Ellipse(W(x, m.y), (w * Mathf.Abs(cs) + 1) / 200f, h / 200f, WithA(Palette.Petal, 0.75f));
                }
                else if (kind == 1)
                    target.Circle(W(x, m.y), sz * 0.5f / 100f, Palette.Hex(0xffb070, 0.5f + Mathf.Sin(m.ph * 5) * 0.3f), 10);
                else
                {
                    float a = 0.35f + Mathf.Max(0, Mathf.Sin(m.ph * 2.3f)) * 0.65f;
                    var p = W(x, m.y % 560f + 60);
                    target.Circle(p, sz * 2.4f / 100f, WithA(Palette.Firefly, a * 0.25f), 12);
                    target.Circle(p, sz * 0.7f / 100f, WithA(Palette.Firefly, a), 8);
                }
            }
            motesBack.Flush(); motesFront.Flush();
        }

        static Mote NewMote(bool init = false) => new()
        {
            x = Random.value * 1280, y = init ? Random.value * 720 : -20, vx = -20 - Random.value * 40, vy = 25 + Random.value * 35,
            ph = Random.value * 6, size = 2 + Random.value * 3, depth = Random.value,
        };

        // bottom-left of a tiled renderer's rectangle in its local (unscaled) space
        static Vector2 RectMin(SpriteRenderer r)
        {
            var spr = r.sprite;
            var n = new Vector2(spr.pivot.x / spr.rect.width, spr.pivot.y / spr.rect.height);
            return -Vector2.Scale(n, r.size);
        }

        // how much of the near picture covers the player's body (feet to head, three columns)
        float Coverage(Layer l, float s)
        {
            var p = World.Player;
            var spr = l.renderer.sprite;
            var tex = spr.texture;
            if (!p || !tex || !tex.isReadable) return 0f; // Read/Write is enabled for this texture by Tools/Game/Apply Art Import Settings
            bool alpha = tex.format is not (TextureFormat.RGB24 or TextureFormat.RGB565 or TextureFormat.DXT1 or TextureFormat.DXT1Crunched or TextureFormat.ETC_RGB4 or TextureFormat.ETC2_RGB or TextureFormat.R8);
            var origin = (Vector2)l.renderer.transform.position + RectMin(l.renderer) * s;
            var rect = spr.textureRect;
            float ppu = spr.pixelsPerUnit, tileW = rect.width / ppu;
            float best = 0;
            var f = p.Feet;
            foreach (float off in new[] { -0.14f, 0f, 0.14f })
                foreach (float up in new[] { 0.1f, 0.6f, 1.1f })
                {
                    var lp = (new Vector2(f.x + off, f.y + up) - origin) / s;
                    float lx = Mathf.Repeat(lp.x, tileW), ly = Mathf.Clamp(lp.y, 0, rect.height / ppu - 0.001f);
                    var px = tex.GetPixel(Mathf.FloorToInt(rect.x + lx * ppu), Mathf.FloorToInt(rect.y + ly * ppu));
                    // alpha masks use alpha; plain black-on-white pictures use darkness
                    float a = alpha ? px.a : 1f - px.grayscale;
                    best = Mathf.Max(best, a);
                }
            return best;
        }
    }
}
