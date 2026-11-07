using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Stages.Remix
{
    /// <summary>
    /// G3 (stage 2/3 only): mood that follows the camera across the stage. Keyframes on world x
    /// move the time of day of the shared <see cref="Parallax"/> (so petals turn to embers and
    /// fireflies, and the palette slides inside Stage 1's day/dusk/night themes) and scale the
    /// brightness of its sun, light shafts, fog and near bamboo, the camera bloom, and the stage's
    /// own accent pictures (the blood moon). It also places the extra <see cref="CameraLayer"/>s.
    /// Runs after the parallax each frame, so it only adjusts what the parallax just laid out.
    /// </summary>
    [ExecuteAlways]
    public class RemixMood : MonoBehaviour, IRealTick
    {
        [System.Serializable]
        public class Key
        {
            public float x;
            [Range(0, 2)] public float theme = 1f;
            public float sun = 1f, shafts = 1f, fog = 1f, near = 1f, bloom = 1f;
            [Range(0, 1)] public float accent;
        }

        public Parallax parallax;
        [Tooltip("Keyframes sorted by x (world units).")]
        public List<Key> keys = new();
        [Tooltip("Pictures faded in by the accent value (alpha = their colour's alpha x accent).")]
        public List<SpriteRenderer> accents = new();
        [Tooltip("Rim light colour mixed in by the accent value.")]
        public Color accentRim = new(0.85f, 0.14f, 0.23f);
        public List<CameraLayer> layers = new();
        [Tooltip("Seconds to settle on a new keyframe value (play mode).")]
        public float settle = 0.8f;

        [SerializeField, HideInInspector] List<float> accentBase = new();
        Key cur;
        float bloomBase = -1f;

        public int TickOrder => Core.TickOrder.Camera + 10; // after the parallax (Camera + 5)

        void OnEnable() { if (Application.isPlaying) GameLoop.Register(this); }
        void OnDisable() { if (Application.isPlaying) GameLoop.Unregister(this); }

        void LateUpdate() { if (!Application.isPlaying) Apply(Camera.main, 0f); }

        public void RealTick(float dtR)
        {
            var cam = World.Camera ? World.Camera.GetComponent<Camera>() : Camera.main;
            Apply(cam, dtR);
        }

        /// <summary>Remember the accents' full alpha (builder).</summary>
        public void CaptureAccents()
        {
            accentBase.Clear();
            foreach (var a in accents) accentBase.Add(a ? a.color.a : 1f);
        }

        public Key Eval(float x)
        {
            var r = new Key();
            if (keys.Count == 0) return r;
            if (x <= keys[0].x) return Copy(keys[0]);
            for (int i = 1; i < keys.Count; i++)
            {
                if (x > keys[i].x) continue;
                var a = keys[i - 1]; var b = keys[i];
                float k = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(a.x, b.x, x));
                return new Key
                {
                    x = x, theme = Mathf.Lerp(a.theme, b.theme, k), sun = Mathf.Lerp(a.sun, b.sun, k), shafts = Mathf.Lerp(a.shafts, b.shafts, k),
                    fog = Mathf.Lerp(a.fog, b.fog, k), near = Mathf.Lerp(a.near, b.near, k), bloom = Mathf.Lerp(a.bloom, b.bloom, k), accent = Mathf.Lerp(a.accent, b.accent, k),
                };
            }
            return Copy(keys[keys.Count - 1]);
        }

        static Key Copy(Key k) => new() { x = k.x, theme = k.theme, sun = k.sun, shafts = k.shafts, fog = k.fog, near = k.near, bloom = k.bloom, accent = k.accent };

        public void Apply(Camera cam, float dt)
        {
            if (!cam) return;
            var target = Eval(cam.transform.position.x);
            if (cur == null || dt <= 0f) cur = target;
            else
            {
                float k = Mathf.Min(1f, dt / Mathf.Max(0.01f, settle));
                cur.theme = Mathf.Lerp(cur.theme, target.theme, k); cur.sun = Mathf.Lerp(cur.sun, target.sun, k);
                cur.shafts = Mathf.Lerp(cur.shafts, target.shafts, k); cur.fog = Mathf.Lerp(cur.fog, target.fog, k);
                cur.near = Mathf.Lerp(cur.near, target.near, k); cur.bloom = Mathf.Lerp(cur.bloom, target.bloom, k);
                cur.accent = Mathf.Lerp(cur.accent, target.accent, k);
            }

            var th = Palette.At(cur.theme);
            if (parallax)
            {
                parallax.theme = cur.theme;
                foreach (var l in parallax.layers)
                {
                    var r = l.renderer;
                    if (!r) continue;
                    float m = l.kind switch
                    {
                        Parallax.Kind.Shafts => cur.shafts,
                        Parallax.Kind.SunFar or Parallax.Kind.SunMid => cur.sun,
                        Parallax.Kind.FogFar or Parallax.Kind.FogMid => cur.fog,
                        Parallax.Kind.Near => cur.near,
                        _ => 1f,
                    };
                    if (Mathf.Approximately(m, 1f)) continue;
                    var c = r.color; c.a = Mathf.Clamp01(c.a * m);
                    r.color = c;
                }
            }
            if (Application.isPlaying) World.Rim = Color.Lerp(th.rim, accentRim, cur.accent * 0.6f);

            var bloom = cam.GetComponent<Game.Rendering.PhaserBloom>();
            if (bloom)
            {
                if (bloomBase < 0) bloomBase = bloom.strength;
                if (Application.isPlaying) bloom.strength = bloomBase * cur.bloom;
            }

            for (int i = 0; i < accents.Count; i++)
            {
                var a = accents[i];
                if (!a) continue;
                float full = i < accentBase.Count ? accentBase[i] : 1f;
                var c = a.color; c.a = full * cur.accent;
                if (a.color != c) a.color = c;
                bool on = c.a > 0.004f;
                if (a.enabled != on) a.enabled = on;
            }

            foreach (var l in layers) if (l) l.Place(cam, th);
        }
    }
}
