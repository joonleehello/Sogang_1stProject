using UnityEngine;
using Game.Core;

namespace Game.Stages
{
    /// <summary>
    /// A pool drawn by Game/WaterBody. Watches the player and enemies: wading sends ripples along the
    /// surface (fed to the shader as up to four ripple sources), and dropping in throws a splash.
    /// </summary>
    public class WaterZone : MonoBehaviour
    {
        [Tooltip("World x range and surface height. Edit, then press Rebake on the level's MapLook.")]
        public float top, x0, x1;
        [Tooltip("World y of the pool bed.")] public float bottom;
        [Tooltip("Height of the receding surface band above the waterline.")] public float band = 0.2f;
        [Tooltip("Opacity of deep water: low keeps a shallow stream's bed visible.")] public float deepA = 0.93f;
        public Renderer body;
        public ParticleSystem splash, rings;

        static readonly int[] RippleIds = { Shader.PropertyToID("_Ripple0"), Shader.PropertyToID("_Ripple1"), Shader.PropertyToID("_Ripple2"), Shader.PropertyToID("_Ripple3") };
        readonly Vector4[] ripples = new Vector4[4];
        int next;
        MaterialPropertyBlock mpb;
        Vector2 lastPlayer; float lastRipple; bool hadPlayer;

        Vector4 reg;
        void OnEnable() { reg = new Vector4(x0, x1, bottom, top); LevelQuery.Water.Add(reg); }
        void OnDisable() => LevelQuery.Water.Remove(reg);

        void Update()
        {
            var p = World.Player;
            if (p)
            {
                var f = p.Feet;
                bool inside = f.x > x0 && f.x < x1 && f.y < top + 0.06f && f.y > top - 3f;
                if (inside)
                {
                    bool entered = hadPlayer && lastPlayer.y >= top + 0.06f;
                    float speed = Mathf.Abs(f.x - lastPlayer.x) / Mathf.Max(Time.deltaTime, 1e-4f);
                    if (entered) { Ripple(f.x, true); Splash(f.x, 16); Sfx.Splash(); }
                    else if (speed > 0.8f && Time.time - lastRipple > 0.32f) Ripple(f.x, false);
                }
                lastPlayer = f; hadPlayer = true;
            }
            foreach (var e in World.Enemies)
            {
                if (!e) continue;
                var ep = (Vector2)e.transform.position;
                if (ep.x > x0 && ep.x < x1 && ep.y < top + 0.06f && ep.y > top - 3f && Random.value < Time.deltaTime * 1.2f) Ripple(ep.x, false);
            }
            if (!body) return;
            mpb ??= new MaterialPropertyBlock();
            body.GetPropertyBlock(mpb);
            for (int i = 0; i < 4; i++) mpb.SetVector(RippleIds[i], ripples[i]);
            body.SetPropertyBlock(mpb);
        }

        /// <summary>A ripple from outside (a waterfall landing in the pool).</summary>
        public void Disturb(float x, bool big) => Ripple(x, big);

        void Ripple(float x, bool big)
        {
            ripples[next] = new Vector4(x, Time.time, big ? 1 : 0, 0);
            next = (next + 1) % 4;
            lastRipple = Time.time;
            if (rings)
            {
                // a ring lies flat on the surface just under the bright waterline: its far edge touches the line
                // at full size (it grows 3.2x over its life), so no part of it floats in the air above the water
                float full = Mathf.Max(0.06f, band), h = full / 3.2f;
                var ep = new ParticleSystem.EmitParams
                {
                    position = new Vector3(x, top - full * 0.5f, 0), applyShapeToPosition = false,
                    startSize3D = new Vector3(big ? 0.6f : 0.5f, h, 1f),
                };
                rings.Emit(ep, 1);
            }
        }

        void Splash(float x, int n)
        {
            if (!splash) return;
            var ep = new ParticleSystem.EmitParams { position = new Vector3(x, top + 0.02f, 0), applyShapeToPosition = true };
            splash.Emit(ep, n);
        }
    }
}
