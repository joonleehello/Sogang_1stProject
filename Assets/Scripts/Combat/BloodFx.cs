using Game.Core;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Blood and light made with Unity particle systems on the painted effect atlas (Resources/FxAtlas):
    /// <see cref="Spray"/> throws dark red ink-blood out along the blow, the drops falling and stopping on
    /// the ground, with a short-lived haze; <see cref="Flash"/> is a burst of light (a bloom, a long
    /// horizontal lens streak and a twinkle) for parries, heavy hits and executions. One instance is made
    /// on first use and lives for the scene.
    /// </summary>
    public class BloodFx : MonoBehaviour
    {
        static BloodFx inst;
        ParticleSystem[] drops, haze;
        ParticleSystem bloom, streak, twinkle;

        public static Color BloodDark = new(0.32f, 0.02f, 0.04f, 1f), BloodBright = new(0.62f, 0.05f, 0.07f, 1f);

        static BloodFx I
        {
            get
            {
                if (inst) return inst;
                var go = new GameObject("Blood Fx");
                inst = go.AddComponent<BloodFx>();
                inst.Build();
                return inst;
            }
        }

        void OnDestroy() { if (inst == this) inst = null; }

        /// <summary>Execution cinematic: draw above its black overlay (on) or back with the world's effects (off).</summary>
        public static void Lift(bool on)
        {
            if (!inst && !on) return;
            int i = 0;
            foreach (var r in I.GetComponentsInChildren<ParticleSystemRenderer>())
            {
                r.sortingLayerName = on ? "Foreground" : "FX";
                r.sortingOrder = (on ? 32100 : 39) + i++;
            }
        }

        /// <summary>Blood thrown from <paramref name="at"/> along <paramref name="dir"/> (it fans out ~70 degrees); power 1 = a normal cut.</summary>
        public static void Spray(Vector2 at, Vector2 dir, float power = 1f, Color? color = null)
        {
            var b = I;
            if (dir.sqrMagnitude < 1e-4f) dir = Vector2.up;
            dir.Normalize();
            var c = color ?? BloodBright;
            int n = Mathf.RoundToInt(14 * power);
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Atan2(dir.y, dir.x) + Random.Range(-0.62f, 0.62f) + 0.25f; // a little upward
                float sp = Random.Range(3.5f, 9.5f) * Mathf.Lerp(0.8f, 1.2f, power - 1);
                var ep = new ParticleSystem.EmitParams
                {
                    position = at + Random.insideUnitCircle * 0.06f,
                    velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp,
                    startSize = Random.Range(0.035f, 0.11f) * Mathf.Sqrt(power),
                    startLifetime = Random.Range(0.45f, 0.95f),
                    startColor = Color.Lerp(c, BloodDark, Random.value * 0.6f),
                    rotation = Random.Range(0f, 360f),
                };
                b.drops[Random.Range(0, b.drops.Length)].Emit(ep, 1);
            }
            // a few heavy drops straight down and a haze where the blow landed
            for (int i = 0; i < Mathf.RoundToInt(4 * power); i++)
                b.drops[Random.Range(0, b.drops.Length)].Emit(new ParticleSystem.EmitParams
                {
                    position = at, velocity = new Vector2(dir.x * Random.Range(0.5f, 2f), Random.Range(-0.5f, 1.5f)),
                    startSize = Random.Range(0.06f, 0.12f), startLifetime = Random.Range(0.6f, 1f), startColor = BloodDark, rotation = Random.Range(0f, 360f),
                }, 1);
            for (int i = 0; i < Mathf.RoundToInt(2 * power); i++)
                b.haze[Random.Range(0, b.haze.Length)].Emit(new ParticleSystem.EmitParams
                {
                    position = at + dir * Random.Range(0.1f, 0.4f), velocity = dir * Random.Range(0.4f, 1.2f),
                    startSize = Random.Range(0.5f, 0.9f) * power, startLifetime = Random.Range(0.35f, 0.6f),
                    startColor = new Color(c.r, c.g, c.b, 0.45f), rotation = Random.Range(0f, 360f),
                }, 1);
        }

        /// <summary>A burst of light: bloom, a horizontal lens streak and a twinkle. <paramref name="size"/> 1 = a parry spark.</summary>
        public static void Flash(Vector2 at, float size = 1f, Color? color = null)
        {
            var b = I;
            var c = color ?? new Color(1f, 0.95f, 0.85f, 1f);
            b.bloom.Emit(new ParticleSystem.EmitParams { position = at, startSize = 1.6f * size, startLifetime = 0.22f, startColor = new Color(c.r, c.g, c.b, 0.85f) }, 1);
            b.streak.Emit(new ParticleSystem.EmitParams { position = at, startSize3D = new Vector3(4.2f * size, 0.38f * size, 1), startLifetime = 0.18f, startColor = c }, 1);
            b.twinkle.Emit(new ParticleSystem.EmitParams { position = at, startSize = 1.1f * size, startLifetime = 0.2f, startColor = c, rotation = Random.Range(0f, 45f) }, 1);
        }

        void Build()
        {
            var alpha = Resources.Load<Material>("FxAtlas");
            var add = Resources.Load<Material>("FxAtlasAdd");
            // one system per painted drop shape, so every drop keeps its own picture
            var dropCells = new[] { 0, 2, 3 }; // round blots only: tailed drips read as joined blobs
            drops = new ParticleSystem[dropCells.Length];
            for (int k = 0; k < dropCells.Length; k++)
            {
                var d = drops[k] = Make("Drops " + k, alpha, dropCells[k], 40);
                var m = d.main; m.gravityModifier = 2.2f;
                var col = d.collision;
                col.enabled = true; col.type = ParticleSystemCollisionType.World; col.mode = ParticleSystemCollisionMode.Collision2D;
                col.collidesWith = LayerMask.GetMask("Ground", "OneWay"); col.dampen = 1f; col.bounce = 0f; col.lifetimeLoss = 1f; col.radiusScale = 0.3f; // gone the moment it lands
                var drag = d.limitVelocityOverLifetime; drag.enabled = true; drag.drag = 1.2f; drag.multiplyDragByParticleSize = false;
                var sol = d.sizeOverLifetime; sol.enabled = true; sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.7f), new Keyframe(0.2f, 1f), new Keyframe(1, 0.85f)));
                Fade(d, 0.75f);
                // stretched along the flight: a drop of liquid, not a sticker
                var dr = d.GetComponent<ParticleSystemRenderer>();
                dr.renderMode = ParticleSystemRenderMode.Stretch; dr.velocityScale = 0.035f; dr.lengthScale = 1.1f;
            }
            var hazeCells = new[] { 4, 6 };
            haze = new ParticleSystem[hazeCells.Length];
            for (int k = 0; k < hazeCells.Length; k++)
            {
                var h = haze[k] = Make("Haze " + k, alpha, hazeCells[k], 39);
                var hs = h.sizeOverLifetime; hs.enabled = true; hs.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(1, 1.8f)));
                Fade(h, 0f);
            }

            bloom = Make("Bloom", add, SpriteBatch.Glow, 60);
            var bs = bloom.sizeOverLifetime; bs.enabled = true; bs.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.6f), new Keyframe(0.15f, 1f), new Keyframe(1, 0.2f)));
            Fade(bloom, 0f);
            streak = Make("Streak", add, SpriteBatch.Streak, 61);
            var sm = streak.main; sm.startSize3D = true;
            var ss = streak.sizeOverLifetime; ss.enabled = true; ss.separateAxes = true;
            ss.x = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.4f), new Keyframe(0.2f, 1f), new Keyframe(1, 1.3f)));
            ss.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1f), new Keyframe(1, 0.1f)));
            ss.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0, 1, 1));
            Fade(streak, 0f);
            twinkle = Make("Twinkle", add, SpriteBatch.Twinkle, 62);
            var ts = twinkle.sizeOverLifetime; ts.enabled = true; ts.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0.3f), new Keyframe(0.25f, 1.1f), new Keyframe(1, 0f)));
        }

        static Sprite CellSprite(Texture2D tex, int cell)
        {
            int cw = tex.width / SpriteBatch.Cols, ch = tex.height / SpriteBatch.Rows;
            int cx = cell % SpriteBatch.Cols, cy = cell / SpriteBatch.Cols;
            // atlas rows run from the top; texture rects from the bottom
            return Sprite.Create(tex, new Rect(cx * cw, tex.height - (cy + 1) * ch, cw, ch), new Vector2(0.5f, 0.5f), cw);
        }

        ParticleSystem Make(string name, Material mat, int cell, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true; // kept running: Emit is the only source
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400; main.startSpeed = 0; main.startLifetime = 1; main.duration = 1;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            // a single atlas cell as a sprite: the particle shows exactly that picture
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true; tsa.mode = ParticleSystemAnimationMode.Sprites;
            tsa.AddSprite(CellSprite((Texture2D)mat.mainTexture, cell));
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingLayerName = "FX"; r.sortingOrder = order;
            ps.Play();
            return ps;
        }

        static void Fade(ParticleSystem ps, float holdUntil)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(1, Mathf.Clamp01(holdUntil)), new GradientAlphaKey(0, 1) });
            col.color = g;
        }
    }
}
