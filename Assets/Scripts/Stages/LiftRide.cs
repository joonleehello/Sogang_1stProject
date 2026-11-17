using UnityEngine;
using Game.Core;

namespace Game.Stages
{
    /// <summary>
    /// The bamboo lift down the shaft. Stand still on its plank for a moment and it rides to the other
    /// end: a jolt and dust as it starts, a slow eased descent on its ropes with the camera pulling
    /// back a little and loose earth trickling down, a thud and dust at the bottom. The rider is carried
    /// with the plank (the motor has no moving-platform support, so the feet are placed on it each frame).
    /// </summary>
    public class LiftRide : MonoBehaviour
    {
        public OneWayPlatform plank;
        [Tooltip("World y of the plank's walking surface at the top and at the bottom.")]
        public float topY, bottomY;
        public float seconds = 11.5f;
        [Tooltip("Camera zoom at the middle of the ride (below 1 pulls back).")] public float zoomOut = 1f;
        [Tooltip("How far (u) the camera looks ahead in the direction of travel at full speed.")] public float lead = 2.2f;
        [Tooltip("Rope anchors on the crossbeam (world x), and its y.")]
        public float ropeX0, ropeX1, beamY;
        public LineRenderer ropeA, ropeB;
        public Transform counterweight;
        public ParticleSystem dust, debris;
        [Tooltip("Seconds the rider stands still before the lift moves.")]
        public float wait = 0.7f;

        float still, t; bool atTop = true, riding, armed = true; float from, to;

        void Start() { Place(topY); }

        [Tooltip("Colour the lift's bamboo, ropes and weight are multiplied by underground.")]
        public Color caveTint = new(0.42f, 0.6f, 0.68f, 1f);
        SpriteRenderer[] tintSprites; Color[] tintBase; Color ropeBaseA, ropeBaseB; float lastLight = -1;

        void Tint()
        {
            float k = ZoneBackdrop.CaveLight;
            if (Mathf.Abs(k - lastLight) < 0.004f) return;
            lastLight = k;
            if (tintSprites == null)
            {
                var list = new System.Collections.Generic.List<SpriteRenderer>();
                if (plank) list.AddRange(plank.GetComponentsInChildren<SpriteRenderer>(true));
                if (counterweight) list.AddRange(counterweight.GetComponentsInChildren<SpriteRenderer>(true));
                tintSprites = list.ToArray();
                tintBase = new Color[tintSprites.Length];
                for (int i = 0; i < tintSprites.Length; i++) tintBase[i] = tintSprites[i].color;
                if (ropeA) ropeBaseA = ropeA.startColor;
                if (ropeB) ropeBaseB = ropeB.startColor;
            }
            var m = Color.Lerp(Color.white, caveTint, k);
            for (int i = 0; i < tintSprites.Length; i++) if (tintSprites[i]) tintSprites[i].color = tintBase[i] * m;
            if (ropeA) { ropeA.startColor = ropeA.endColor = ropeBaseA * m; }
            if (ropeB) { ropeB.startColor = ropeB.endColor = ropeBaseB * m; }
        }

        void Update()
        {
            Tint();
            var p = World.Player;
            if (!p || !plank) return;
            if (!riding)
            {
                var f = p.Feet;
                float y = atTop ? topY : bottomY;
                bool on = p.Motor.OnGround && Mathf.Abs(f.y - y) < 0.12f && Mathf.Abs(f.x - plank.transform.position.x) < plank.width * 0.5f - 0.1f;
                bool calm = Mathf.Abs(p.Motor.Vx) < 0.2f;
                if (!on) armed = true;            // after a ride the rider must step off before it moves again
                still = on && calm && armed ? still + Time.deltaTime : 0;
                if (still > wait) Begin();
                return;
            }
            t += Time.deltaTime / seconds;
            float k = Mathf.Clamp01(t);
            // ease in and out, with a small bounce of the ropes at the start
            float e = k * k * (3 - 2 * k);
            float y2 = Mathf.Lerp(from, to, e) + Mathf.Sin(k * Mathf.PI * 6) * 0.02f * (1 - k);
            Place(y2);
            p.Motor.Teleport(new Vector2(Mathf.Clamp(p.Feet.x, plank.transform.position.x - plank.width * 0.4f, plank.transform.position.x + plank.width * 0.4f), y2 + 0.01f), true);
            if (World.Camera)
            {
                World.Camera.Zoom = Mathf.Lerp(1f, zoomOut, Mathf.Sin(k * Mathf.PI));
                // look where the ride is going: ahead at speed, back to normal as it slows into the stop
                float speed01 = 6f * k * (1 - k) / 1.5f; // smoothstep's derivative, 1 at the middle
                World.Camera.LookY = (to < from ? -lead : lead * 0.6f) * Mathf.Clamp01(speed01 * 1.3f);
            }
            if (debris && Random.value < Time.deltaTime * 14) debris.Emit(1);
            if (k >= 1) End();
        }

        void Begin()
        {
            riding = true; t = 0; still = 0;
            from = atTop ? topY : bottomY; to = atTop ? bottomY : topY;
            if (World.Camera) World.Camera.Shake(0.06f, 0.25f);
            Sfx.Timber();
            if (dust) { dust.transform.position = new Vector3(plank.transform.position.x, from, 0); dust.Emit(18); }
        }

        void End()
        {
            riding = false; atTop = !atTop; armed = false;
            if (World.Camera) { World.Camera.Zoom = 1f; World.Camera.LookY = 0; World.Camera.Shake(0.09f, 0.22f); }
            Sfx.Land(true); Sfx.Drum();
            if (dust) { dust.transform.position = new Vector3(plank.transform.position.x, to, 0); dust.Emit(26); }
        }

        void Place(float y)
        {
            var pt = plank.transform.position;
            plank.transform.position = new Vector3(pt.x, y, pt.z);
            if (ropeA) { ropeA.SetPosition(0, new Vector3(ropeX0, beamY, 0)); ropeA.SetPosition(1, new Vector3(ropeX0, y + 0.02f, 0)); }
            if (ropeB) { ropeB.SetPosition(0, new Vector3(ropeX1, beamY, 0)); ropeB.SetPosition(1, new Vector3(ropeX1, y + 0.02f, 0)); }
            // the counterweight rises as the plank goes down
            if (counterweight)
            {
                var c = counterweight.position;
                float k = Mathf.InverseLerp(topY, bottomY, y);
                counterweight.position = new Vector3(c.x, Mathf.Lerp(beamY - 2.4f, beamY - 0.5f, k), c.z);
            }
        }
    }
}
