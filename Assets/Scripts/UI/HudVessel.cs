using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// The healing gourd at the top left of the HUD (Hollow Knight's soul vessel spot). One gourd for all
    /// the potions: the liquid stands at potions / max, so with two sips each drink takes half, with three
    /// a third. The liquid (shader Game/UILiquid on <see cref="liquid"/>) always moves a little, sways when
    /// the player starts or stops running, sloshes hard on a drink or a refill and eases to its new level.
    /// <see cref="Hud"/> calls <see cref="Tick"/> every frame on real time.
    /// </summary>
    public class HudVessel : MonoBehaviour
    {
        [Tooltip("Image with the gourd's inside mask and a Game/UILiquid material (instanced at runtime).")]
        public Image liquid;
        [Tooltip("The painted gourd: brush outline and red cord, over the liquid.")]
        public Image outline;
        [Tooltip("Soft ink wash behind the gourd so it reads on bright backgrounds and dark caves alike.")]
        public Image blot;
        [Tooltip("Warm glow that flares on a refill.")]
        public Image flare;
        [Tooltip("What scales on a drink (the gourd and its liquid).")]
        public RectTransform body;

        [Header("Motion")]
        [Tooltip("Seconds the level takes to settle on a new value.")]
        public float levelTime = 0.45f;
        public float sloshSpring = 55f, sloshDamping = 3.2f;
        [Tooltip("Slosh kicked by one drink or refill.")]
        public float sloshKick = 5.5f;
        [Tooltip("Slosh from the player's change of running speed, per u/s.")]
        public float runSway = 0.35f;
        [Range(0, 0.05f)] public float idleWave = 0.007f;

        Material mat;
        float level = -1, levelVel, slosh, sloshVel, lastVx, punch, flareA, time;
        int lastPotions = -1, lastMax = -1, side = 1;

        static readonly int LevelId = Shader.PropertyToID("_Level"), SloshId = Shader.PropertyToID("_Slosh"),
            SegId = Shader.PropertyToID("_Segments"), TimeId = Shader.PropertyToID("_Time2"), WaveId = Shader.PropertyToID("_Wave");

        void Awake()
        {
            if (liquid && liquid.material && !mat)
            {
                mat = new Material(liquid.material) { name = liquid.material.name + " (HUD)" };
                liquid.material = mat;
            }
        }

        /// <param name="playerVx">The player's horizontal speed: speeding up or stopping sways the liquid.</param>
        public void Tick(int potions, int maxPotions, float playerVx, float dt)
        {
            if (!mat) Awake();
            time += dt;
            int max = Mathf.Max(1, maxPotions);
            float target = Mathf.Clamp01((float)potions / max);
            if (level < 0) { level = target; lastPotions = potions; lastMax = maxPotions; }

            if (lastPotions >= 0 && (potions != lastPotions || maxPotions != lastMax))
            {
                bool drank = potions < lastPotions;
                side = -side;
                sloshVel += sloshKick * side * (drank ? 1f : 0.8f);
                if (drank) punch = 1f; else flareA = 1f;
                lastPotions = potions; lastMax = maxPotions;
            }

            level = Mathf.SmoothDamp(level, target, ref levelVel, levelTime, Mathf.Infinity, dt);
            // running: the liquid lags behind the gourd, so speeding up tips it back and stopping tips it forward
            float accel = dt > 0 ? (playerVx - lastVx) / dt : 0;
            lastVx = playerVx;
            sloshVel += -Mathf.Clamp(accel, -60, 60) * runSway * dt;
            sloshVel += (-sloshSpring * slosh - sloshDamping * sloshVel) * dt;
            slosh = Mathf.Clamp(slosh + sloshVel * dt, -1, 1);

            if (mat)
            {
                mat.SetFloat(LevelId, level);
                mat.SetFloat(SloshId, slosh);
                mat.SetFloat(SegId, max);
                mat.SetFloat(TimeId, time);
                mat.SetFloat(WaveId, idleWave * (1 + Mathf.Abs(slosh) * 0.6f));
            }

            punch = Mathf.MoveTowards(punch, 0, dt * 3.5f);
            if (body)
            {
                // a quick squeeze on the drink that springs back
                float s = 1f - 0.07f * Mathf.Sin(punch * Mathf.PI) * punch;
                body.localScale = new Vector3(1f + (1 - s) * 0.4f, s, 1);
            }
            flareA = Mathf.MoveTowards(flareA, 0, dt * 1.4f);
            if (flare)
            {
                var c = flare.color; c.a = flareA * 0.7f; flare.color = c;
                flare.enabled = flareA > 0.01f;
                flare.rectTransform.localScale = Vector3.one * (0.8f + (1 - flareA) * 0.6f);
            }
        }
    }
}
