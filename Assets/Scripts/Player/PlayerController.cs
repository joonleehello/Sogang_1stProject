using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.Combat;

namespace Game.Player
{
    /// <summary>Counters for the result screen and telemetry.</summary>
    [System.Serializable]
    public class PlayerStats
    {
        public int parries, executions, hitsTaken, perfect;
    }

    /// <summary>
    /// The player (spec chapter 3, prototype actors.ts Player). <see cref="GameTick"/> runs the state
    /// machine and sets the motor's velocity and gravity; physics moves the body afterwards.
    /// <see cref="RealTick"/> picks nothing but draws: silhouette, headband and guard ring.
    /// Combat code reads and writes the public fields below (parry state, hp, iframes).
    /// States: idle, free, attack, parry, guard, dodge, throw, heal, ultimate, hurt, execute, dead.
    /// </summary>
    [RequireComponent(typeof(CharacterMotor2D))]
    public partial class PlayerController : MonoBehaviour, IGameTick, IRealTick
    {
        [SerializeField] PlayerTuning tuning;
        /// <summary>The tuning on this component, else Resources/PlayerTuning.</summary>
        public PlayerTuning Tuning { get => tuning ? tuning : PlayerTuning.I; set => tuning = value; }

        public CharacterMotor2D Motor { get; private set; }
        public SilhouetteSprite Sprite { get; private set; }

        // ---- actor
        [System.NonSerialized] public int Facing = 1;
        public string State { get; private set; } = "idle";
        [System.NonSerialized] public float St;
        /// <summary>1 = full white, fades through pink back to black.</summary>
        [System.NonSerialized] public float Flash;
        public Vector2 Feet => Motor && Motor.Body ? Motor.Position : (Vector2)transform.position;
        public float H => Sprite ? Sprite.Height : Tuning.height;

        // ---- resources
        [System.NonSerialized] public int Hp, MaxHp, Potions, MaxPotions, Ammo, MaxAmmo, HealBonus;
        [System.NonSerialized] public int Combo;
        /// <summary>Special talisman on the second throw button (null = none).</summary>
        [System.NonSerialized] public Element? Slot2;
        [System.NonSerialized] public Element ThrowEl = Element.Basic;

        // ---- attack
        [System.NonSerialized] public PlayerAttack Atk;
        public readonly HashSet<object> AtkHit = new();
        [System.NonSerialized] public bool AtkAir;
        /// <summary>The step-in assist fired for the current swing (its lunge is skipped).</summary>
        [System.NonSerialized] public bool Assisted;

        // ---- defence
        [System.NonSerialized] public float ParryAt = -9, ParryWin, LastParryFail = -9, IframesUntil, DodgeCdUntil, BarrierReadyAt;
        /// <summary>Dash charges left; one refills every dashRecharge seconds (spec 3-2).</summary>
        [System.NonSerialized] public int DashCharges;
        /// <summary>Once a swing comes out, parry stays locked until its recovery ends, so attacking has a cost (spec 3-3).</summary>
        [System.NonSerialized] public float ParryLockUntil = -9;
        [System.NonSerialized] public bool ParrySucceeded, Dead;

        public PlayerStats Stats = new();
        /// <summary>Last spot with floor under both feet; the stage returns here after a pit.</summary>
        [System.NonSerialized] public Vector2 SafePos;

        // ---- private state
        bool swung, thrown, jumpHeld, airDash, onGround, jumped;
        float coyote, runT, landT, landPoseT, airT, fallT, jumpY, holdT, dashRefillT;
        int holdDir;
        const float RunFps = 14f; // run frames per second at full speed (10 frames = two steps)
        PlayerRibbon ribbon;
        ShapeBatch ribbonBatch;

        int IGameTick.TickOrder => Core.TickOrder.Player;
        int IRealTick.TickOrder => 800;

        static int Sgn(float v) => v > 0 ? 1 : v < 0 ? -1 : 0;
        static FxSystem Fx => World.Fx ? World.Fx : null;
        static FxSystem FxTop => World.FxTop ? World.FxTop : null;

        void Awake()
        {
            Motor = GetComponent<CharacterMotor2D>();
            Motor.stepUp = 0.42f; // one tile: walking out of a pool or over a rough floor needs no jump
            var t = Tuning;
            Sprite = GetComponentInChildren<SilhouetteSprite>();
            if (!Sprite)
            {
                var go = new GameObject("Sprite");
                go.transform.SetParent(transform, false);
                Sprite = go.AddComponent<SilhouetteSprite>();
            }
            if (!Sprite.sheet) Sprite.Init(Resources.Load<CharacterSheet>("Characters/ronin"), t.height);

            var rg = new GameObject("Ribbon");
            rg.transform.SetParent(transform, false);
            ribbonBatch = rg.AddComponent<ShapeBatch>();
            // just behind the body, rim, glow and after-images (prototype depth 51.5 vs body 52)
            ribbonBatch.SetSorting(Sprite.sortingLayer, Sprite.sortingOrder * 10 - 4);
            ribbon = new PlayerRibbon(t.ribbonPoints, t.ribbonSegment, t.ribbonWidth);

            Hp = MaxHp = t.maxHp; Potions = MaxPotions = t.potions; Ammo = MaxAmmo = t.ammo; DashCharges = t.dashCharges;
            Atk = t.light1; ParryWin = t.parryWindow;
            World.Player = this;
        }

        void Start() => SafePos = Feet;

        void OnEnable()
        {
            GameLoop.Register((IGameTick)this);
            GameLoop.Register((IRealTick)this);
            if (Motor) Motor.Landed += OnLand;
        }

        void OnDisable()
        {
            GameLoop.Unregister((IGameTick)this);
            GameLoop.Unregister((IRealTick)this);
            if (Motor) Motor.Landed -= OnLand;
        }

        void OnDestroy() { if (World.Player == this) World.Player = null; }

        public void Set(string state)
        {
            State = state; St = 0;
            // anything but moving (and the dash, which keeps the run going) stops the sprint
            if (state != "free" && state != "idle" && state != "dodge") holdT = 0;
        }

        // ---- body points (prototype head/chest/hip/tip, +y up)
        public Vector2 Head() { var f = Feet; return new Vector2(f.x - Facing * H * 0.02f, f.y + H * 0.9f); }
        public Vector2 Chest() { var f = Feet; return new Vector2(f.x, f.y + H * 0.62f); }
        public Vector2 Hip() { var f = Feet; return new Vector2(f.x, f.y + H * 0.4f); }
        /// <summary>Blade tip in the guard pose (crouched draw, atk3 2): low and forward.</summary>
        public Vector2 Tip() { var f = Feet; return new Vector2(f.x + Facing * H * 0.37f, f.y + H * 0.3f); }

        public Box HurtBox()
        {
            float h = H * 0.95f, w = H * Tuning.hurtWidth; var f = Feet;
            return new Box(f.x - w / 2, f.y, w, h);
        }

        public Color BodyColor()
        {
            if (Flash <= 0) return Palette.Silhouette;
            if (Flash > 0.55f) return Color.white;
            // fade through pink back to black, as Nine Sols does
            float t = Flash / 0.55f;
            float r = Mathf.Round(0x0a + (0xff - 0x0a) * t), g = Mathf.Round(0x0a + (0xb8 - 0x0a) * t * t), b = Mathf.Round(0x0d + (0xc4 - 0x0d) * t * t);
            return new Color(r / 255f, g / 255f, b / 255f);
        }

        // ---- combat queries
        public bool AtkActive() => State == "attack" && St >= Atk.wind && St < Atk.wind + Atk.act;

        public Box AtkBox() => Box.FromFeet(Feet, Facing, Atk.reach);

        public bool ParryActive(float now) => State == "parry" && !ParrySucceeded && now - ParryAt <= ParryWin;

        /// <summary>Take a hit from something at <paramref name="fromX"/>. Combat has already ruled out parry, guard and iframes.</summary>
        public void Hurt(int dmg, float fromX)
        {
            if (Dead) return;
            var t = Tuning; float now = World.Now;
            if (!Game.Dev.DevMode.Invincible) Hp -= dmg;
            Stats.hitsTaken++;
            Flash = 0.5f; IframesUntil = now + t.hurtIframes;
            var p = Feet;
            int s = Sgn(fromX - p.x); Facing = s != 0 ? s : Facing;
            Motor.Velocity = new Vector2(-Facing * t.hurtKnockback, t.hurtPop); // leaves the ground (vy > 0)
            World.HitStop(CombatTuning.I.hitstopHurt); World.Shake(0.09f, 0.22f); Sfx.Hurt();
            Fx?.Directional(p + new Vector2(0, 0.8f), 14, Palette.Red, -Facing, 1.2f, 6f, PartKind.Spark, new PartOpts(size: 0.03f));
            Fx?.Burst(p + new Vector2(0, 0.8f), 10, Palette.RedDark, 2.6f, PartKind.Ink, new PartOpts(size: 0.05f, max: 0.6f));
            BloodFx.Spray(p + new Vector2(0, 0.85f), new Vector2(-Facing, 0.35f), 0.8f, BloodFx.BloodDark);
            if (Hp <= 0) { Hp = 0; Dead = true; Set("dead"); } else Set("hurt");
        }

        /// <summary>Motor landed with this downward speed (already above 2 u/s).</summary>
        void OnLand(float speed)
        {
            bool hard = speed > Tuning.hardLanding;
            landT = hard ? 0.14f : 0.08f; Sfx.Land(hard);
            if (jumped) landPoseT = Tuning.landCrouchTime + Tuning.landRiseTime; // a jump ends on jump 4 then 5
            Fx?.Burst(Feet + new Vector2(0, 0.02f), hard ? 10 : 5, Palette.Hex(0x2a241a), hard ? 2f : 1.2f, PartKind.Ash,
                new PartOpts(size: hard ? 0.05f : 0.035f, grav: 0.6f, max: 0.5f, drag: 5f));
            if (hard) World.Shake(0.02f, 0.06f);
        }

        /// <summary>
        /// Clear state for a respawn at <paramref name="feet"/>: alive, free, 1 s of iframes (as the prototype),
        /// no velocity. Refilling hp, potions and ammo from RunState is the stage's job.
        /// </summary>
        public void ResetForRespawn(Vector2 feet)
        {
            Dead = false; Set("free"); MoveScale = 1f; Hidden = false;
            Motor.Teleport(feet, true);
            Motor.gravityMultiplier = 1f;
            IframesUntil = World.Now + 1f; DashCharges = Tuning.dashCharges; dashRefillT = 0; ParryLockUntil = -9; holdT = 0;
            Flash = 0; ParrySucceeded = false; AtkHit.Clear(); Assisted = false; AtkAir = false;
            jumpHeld = false; airDash = false; jumped = false; airT = 0; fallT = 0; landPoseT = 0; coyote = 0; swung = false; thrown = false;
            onGround = true;
            ribbon?.Reset();
        }

        void LateUpdate()
        {
            // the ribbon mesh is built in world space, so its object must sit at the origin
            if (ribbonBatch) PinBatch();
        }

        void PinBatch()
        {
            var tr = ribbonBatch.transform;
            tr.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var ps = transform.lossyScale;
            tr.localScale = new Vector3(ps.x != 0 ? 1f / ps.x : 1f, ps.y != 0 ? 1f / ps.y : 1f, 1f);
        }

        void OnDrawGizmosSelected()
        {
            if (!Application.isPlaying) return;
            HurtBox().DrawGizmo(Color.green);
            if (AtkActive()) AtkBox().DrawGizmo(Color.red);
        }
    }
}
