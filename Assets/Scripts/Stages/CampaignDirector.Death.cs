using Game.Combat;
using Game.Core;
using Game.Player;
using Game.UI;
using UnityEngine;

namespace Game.Stages
{
    // Death and the way back. The fall plays in slow motion while the world drains to grey ink and the
    // cinema bars close in; then the soul (a pale light trailing ink and sparks) leaves the body and
    // flies in an arc to the last shrine, the camera following it; at the shrine it bursts and the
    // hero stands again, and the colour comes back. Replaces the old instant respawn after 1.6 s.
    public partial class CampaignDirector
    {
        [Header("Death")]
        [Tooltip("Seconds of the fall (slow motion, the world greying) before the soul leaves.")]
        public float deathFall = 1.25f;
        [Tooltip("Soul speed in world units a second; the flight is clamped to the range below.")]
        public float soulSpeed = 15f;
        public float soulMinTime = 1.1f, soulMaxTime = 3.2f;
        [Tooltip("Seconds the colour takes to come back after the hero stands.")]
        public float deathRecover = 0.7f;
        public Color soulColor = new(0.86f, 0.95f, 1f, 1f);

        enum DeathPhase { None, Fall, Fly, Recover }
        DeathPhase deathPhase;
        float deathPhaseT, soulTime;
        Vector2 soulFrom, soulTo, soulMid;
        SpriteRenderer soul, soulCore;
        Renderer[] hiddenParts;

        static Sprite glowSprite;

        // called from Step every game tick while the player is dead (and once more to recover)
        void TickDeath()
        {
            var p = World.Player;
            float dt = GameClock.RealDt;
            deathPhaseT += dt;
            switch (deathPhase)
            {
                case DeathPhase.None:
                    deathPhase = DeathPhase.Fall; deathPhaseT = 0;
                    // a moment of slow motion as the blow lands; the fall itself plays at its own pace
                    GameClock.Slow(0.2f, 0.35f);
                    Letterbox.Hold("death", true);
                    if (World.Camera) World.Camera.Shake(0.08f, 0.3f);
                    if (World.Fx)
                    {
                        var at = p.Feet + new Vector2(0, 0.8f);
                        World.Fx.Burst(at, 26, Color.black, 2.6f, PartKind.Ink, new PartOpts(size: 0.09f, grav: 0.4f, max: 1f));
                        World.Fx.Burst(at, 14, new Color(0.7f, 0.08f, 0.1f), 2.2f, PartKind.Ink, new PartOpts(size: 0.05f, grav: 1.2f, max: 0.8f));
                    }
                    Sfx.Death();
                    break;
                case DeathPhase.Fall:
                {
                    // the soul leaves only once the fall has played out and the body has lain still a moment
                    float animEnd = (PlayerTuning.I ? PlayerTuning.I.deathTime : 1f) + 0.25f;
                    // the colour drains while the body falls, on real time
                    float k = Mathf.Clamp01(deathPhaseT / 1.1f);
                    Game.Rendering.PauseGrey.Progress = Mathf.SmoothStep(0, 1f, k); // all the way: the grey front reaches the middle
                    if (World.Camera) World.Camera.Zoom = Mathf.Lerp(1f, 1.08f, Mathf.SmoothStep(0, 1, k));
                    if (deathPhaseT >= 0.9f && (p.St >= animEnd || deathPhaseT >= 2.2f)) BeginSoul(p);
                    break;
                }
                case DeathPhase.Fly:
                {
                    float k = Mathf.Clamp01(deathPhaseT / soulTime);
                    float e = k * k * (3 - 2 * k);
                    // quadratic arc: up out of the body, over, and down onto the shrine
                    Vector2 a = Vector2.Lerp(soulFrom, soulMid, e), b = Vector2.Lerp(soulMid, soulTo, e);
                    Vector2 pos = Vector2.Lerp(a, b, e);
                    // the (hidden) body rides with the soul so the camera follows it
                    p.Motor.Teleport(pos - new Vector2(0, 0.8f), true);
                    if (soul)
                    {
                        soul.transform.position = pos;
                        float pulse = 1f + 0.12f * Mathf.Sin(deathPhaseT * 14f);
                        soul.transform.localScale = Vector3.one * 1.5f * pulse;
                        soulCore.transform.localScale = Vector3.one * 0.38f * pulse;
                    }
                    if (World.Fx && Random.value < dt * 50f)
                        World.Fx.Burst(pos, 2, soulColor, 0.6f, PartKind.Spark, new PartOpts(size: 0.035f, grav: -0.3f, max: 0.7f));
                    if (World.Fx && Random.value < dt * 40f)
                        World.Fx.Burst(pos, 1, new Color(0.08f, 0.1f, 0.16f, 0.8f), 0.5f, PartKind.Ink, new PartOpts(size: 0.07f, grav: 0.3f, max: 0.7f));
                    if (k >= 1) Arrive(p);
                    break;
                }
                case DeathPhase.Recover:
                    Game.Rendering.PauseGrey.Progress = Mathf.Lerp(1f, 0f, Mathf.SmoothStep(0, 1, deathPhaseT / deathRecover));
                    if (deathPhaseT >= deathRecover) { Game.Rendering.PauseGrey.Progress = 0; deathPhase = DeathPhase.None; }
                    break;
            }
        }

        void BeginSoul(PlayerController p)
        {
            deathPhase = DeathPhase.Fly; deathPhaseT = 0;
            if (World.Camera) World.Camera.Zoom = 1f;
            ResetStageForRespawn();
            soulFrom = p.Feet + new Vector2(0, 0.8f);
            soulTo = respawn + new Vector2(0, 0.8f);
            float dist = Vector2.Distance(soulFrom, soulTo);
            soulTime = Mathf.Clamp(dist / soulSpeed, soulMinTime, soulMaxTime);
            soulMid = (soulFrom + soulTo) * 0.5f + new Vector2(0, Mathf.Max(1.6f, dist * 0.18f));
            soulMid.y = Mathf.Max(soulMid.y, Mathf.Max(soulFrom.y, soulTo.y) + 1.2f);
            // the body fades into the soul
            p.Hidden = true;
            p.Motor.Body.simulated = false;
            if (!soul) MakeSoul();
            soul.gameObject.SetActive(true);
            soul.transform.position = soulFrom;
            if (World.Fx) World.Fx.Burst(soulFrom, 30, soulColor, 2.4f, PartKind.Spark, new PartOpts(size: 0.05f, grav: -0.5f, max: 0.9f));
            Sfx.SoulRise();
        }

        void Arrive(PlayerController p)
        {
            deathPhase = DeathPhase.Recover; deathPhaseT = 0;
            Letterbox.Hold("death", false);
            if (soul) soul.gameObject.SetActive(false);
            p.Motor.Body.simulated = true;
            p.Hidden = false;
            p.ResetForRespawn(respawn);
            Refill();
            if (World.Camera) { World.Camera.Shake(0.05f, 0.2f); }
            if (World.Fx)
            {
                var at = respawn + new Vector2(0, 0.8f);
                World.Fx.Burst(at, 40, soulColor, 3f, PartKind.Spark, new PartOpts(size: 0.06f, grav: -0.2f, max: 1f));
                if (World.FxTop) World.FxTop.Ring(at, 0.1f, 1.4f, soulColor, 0.5f, 0.05f);
            }
            Sfx.Revive();
        }

        void MakeSoul()
        {
            if (!glowSprite)
            {
                // a soft round light, made once (no picture asset needed for a pure gradient)
                const int S = 64;
                var tex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float r = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                        float a = Mathf.Pow(Mathf.Clamp01(1 - r), 2.2f);
                        tex.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                tex.Apply();
                glowSprite = Sprite.Create(tex, new Rect(0, 0, S, S), new Vector2(0.5f, 0.5f), S);
            }
            var go = new GameObject("Soul");
            soul = go.AddComponent<SpriteRenderer>();
            // the outer light is blended normally (an additive glow vanishes on the bright bamboo fog), the core adds
            soul.sprite = glowSprite; soul.color = new Color(0.62f, 0.8f, 1f, 0.8f);
            soul.sortingLayerName = "FX"; soul.sortingOrder = 40;
            var mat = Resources.Load<Material>("SpriteAdditive");
            var core = new GameObject("Core");
            core.transform.SetParent(go.transform, false);
            soulCore = core.AddComponent<SpriteRenderer>();
            soulCore.sprite = glowSprite; soulCore.color = Color.white;
            soulCore.sortingLayerName = "FX"; soulCore.sortingOrder = 41;
            if (mat) soulCore.sharedMaterial = mat;
        }
    }
}
