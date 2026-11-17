using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.Combat;
using Game.Enemies;

namespace Game.Player
{
    // The ultimate (player_ultimate art): the hero draws, raises and plants the sword ("ult" 0-5 on the
    // ronin sheet); an ink portal opens overhead and a giant talisman-wrapped hand slams down and sweeps
    // the floor (UltimateFx). Every ordinary enemy in reach dies at once; a boss takes ultBossDamage of
    // its health bar. Locked until RunState.UnlockUltimate (passive "ultimate"), then usable every
    // ultCooldown seconds. Invulnerable from the press until the player can move again.
    public partial class PlayerController
    {
        /// <summary>World.Now when the ultimate can be used again.</summary>
        [System.NonSerialized] public float UltReadyAt;
        bool ultStruck;
        UltimateFx ultFx;

        public bool UltUnlocked => World.Passives.Contains(RunState.UltimatePassive);
        public float UltCooldownLeft => Mathf.Max(0, UltReadyAt - World.Now);
        public bool UltReady => UltUnlocked && World.Now >= UltReadyAt;

        float UltPlantAt => T.ultRaise;
        float UltHitAt => T.ultRaise + T.ultHitFrame / Mathf.Max(1f, T.ultFxFps);
        float UltFreeAt => T.ultRaise + T.ultFreeFrame / Mathf.Max(1f, T.ultFxFps);

        bool TryUltimate()
        {
            if (!GameInput.Peek(Act.Ultimate, now, 0.12f)) return false;
            GameInput.Take(Act.Ultimate, now, 1);
            if (!UltReady || !onGround)
            {
                // locked or cooling down: a dull spark over the gat, like an empty talisman throw
                FxTop?.Star(Feet + new Vector2(0, H * 1.2f), 0.1f, Palette.Hex(0x777777), 0.2f);
                return false;
            }
            if (ax != 0) Facing = ax;
            Set("ultimate"); Motor.Vx = 0; ultStruck = false; ultFx = null;
            UltReadyAt = now + T.ultCooldown;
            IframesUntil = Mathf.Max(IframesUntil, now + UltFreeAt + 0.05f);
            Sfx.Drum();
            World.Telemetry("ultimate");
            return true;
        }

        void TickUltimate(float dt)
        {
            Motor.Vx *= Mathf.Exp(-dt * 12);
            // 0-2 draw and raise, 3 the sword goes into the ground, 4-5 lean on it while the hand comes
            if (St < UltPlantAt) Sprite.Set("ult", SilhouetteSprite.SpanF(0, 2, St, UltPlantAt));
            else Sprite.Set("ult", Mathf.Min(5, 3 + (St - UltPlantAt) / 0.1f));

            if (St >= UltPlantAt && !ultFx)
            {
                ultFx = UltimateFx.Spawn(Feet + new Vector2(Facing * T.ultFxAhead, 0), Facing, T.ultFxFps, T.ultFxScale);
                World.Shake(0.06f, 0.2f); Sfx.Rumble(0.8f);
                Fx?.Burst(Feet + new Vector2(Facing * 0.25f, 0.05f), 14, Palette.Ink, 2.2f, PartKind.Ink, new PartOpts(size: 0.05f, grav: -6f, max: 0.5f));
            }
            if (!ultStruck && St >= UltHitAt) { ultStruck = true; UltimateStrike(); }
            if (St >= UltFreeAt) Set("free");
        }

        /// <summary>The hand lands: everything in reach (inside the arena walls) dies, a boss takes heavy damage.</summary>
        void UltimateStrike()
        {
            var p = Feet;
            var b = World.Bounds;
            float x0 = Mathf.Max(b.min, p.x - T.ultRange), x1 = Mathf.Min(b.max, p.x + T.ultRange);
            int kills = 0, bosses = 0;
            foreach (var e in new List<Enemy>(World.Enemies))
            {
                if (!e || !e.Alive() || e.Dormant) continue;
                var f = e.Feet;
                if (f.x < x0 || f.x > x1 || Mathf.Abs(f.y - p.y) > T.ultHeight) continue;
                if (e.IsBoss)
                {
                    e.Damage(Mathf.CeilToInt(e.MaxHp * T.ultBossDamage));
                    e.Flash = 1;
                    bosses++;
                }
                else { World.KillEnemy(e, Mathf.PI * 0.5f + (Rng.Value - 0.5f) * 0.6f); kills++; } // cut top to bottom
            }
            World.Shake(0.3f, 0.55f); GameClock.HitStop(0.08f);
            Sfx.Knot(); Sfx.Hit(true);
            Fx?.Burst(p + new Vector2(Facing * (T.ultFxAhead + 0.4f), 0.1f), 40, Palette.Ink, 5f, PartKind.Ink, new PartOpts(size: 0.08f, grav: -7f, max: 0.9f));
            World.Telemetry("ultimateHit", "{\"kills\":" + kills + ",\"bosses\":" + bosses + "}");
        }
    }

    /// <summary>The ultimate's painted effect (Resources/Characters/ultimate_fx, anim "fx"), played once in world space.</summary>
    public class UltimateFx : MonoBehaviour, IGameTick
    {
        static CharacterSheet sheet;
        Sprite[] frames;
        SpriteRenderer r;
        float t, fps;

        public int TickOrder => Core.TickOrder.Player + 1;

        public static UltimateFx Spawn(Vector2 ground, int facing, float fps, float scale = 1f)
        {
            if (!sheet) sheet = Resources.Load<CharacterSheet>("Characters/ultimate_fx");
            var a = sheet ? sheet.Get("fx") : null;
            if (a == null || a.body.Length == 0) { Debug.LogWarning("[Game] Characters/ultimate_fx missing: Tools/Game/Build Ultimate Art"); return null; }
            var go = new GameObject("UltimateFx");
            go.transform.position = ground;
            go.transform.localScale = Vector3.one * scale;
            var fx = go.AddComponent<UltimateFx>();
            fx.frames = a.body; fx.fps = fps;
            fx.r = go.AddComponent<SpriteRenderer>();
            fx.r.sortingLayerName = "FX";
            fx.r.sortingOrder = 0;
            fx.r.flipX = facing < 0; // drawn reaching right
            fx.r.sprite = a.body[0];
            return fx;
        }

        void OnEnable() => GameLoop.Register(this);
        void OnDisable() => GameLoop.Unregister(this);

        public void GameTick(float dt)
        {
            t += dt;
            int i = Mathf.FloorToInt(t * fps);
            if (i >= frames.Length) { Destroy(gameObject); return; }
            r.sprite = frames[i];
        }
    }
}
