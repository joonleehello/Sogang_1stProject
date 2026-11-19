using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Core;

namespace Game.Enemies
{
    /// <summary>
    /// One enemy (prototype Enemy, spec chapter 4). The state machine runs in <see cref="GameTick"/>
    /// (Enemy.AI.cs) and sets the motor velocity; the hit, seal and poise rules are in Enemy.Combat.cs;
    /// drawing and the head gauge are in Enemy.Draw.cs. States use the prototype's names:
    /// enter, idle, move, wind, act, rec, parried, flinch, bound, block, sealed, knot, dying, dead.
    /// Built at runtime by <see cref="EnemyFactory"/>, or placed in a scene with a <see cref="Def"/> set.
    /// </summary>
    [RequireComponent(typeof(CharacterMotor2D))]
    public partial class Enemy : MonoBehaviour, IGameTick, IRealTick
    {
        public EnemyKind Kind;
        public EnemyDefinition Def;

        [Header("Parts (filled at runtime when empty)")]
        public CharacterMotor2D Motor;
        public SilhouetteSprite Sprite;
        [Tooltip("Shield, knots, cords and talismans drawn just above the body.")]
        public ShapeBatch Deco;
        /// <summary>Painted decorations over the body: the talismans stuck on it, the boss's knots (effect atlas).</summary>
        [System.NonSerialized] public SpriteBatch DecoSprites;

        // ---- actor state (same members as the player)
        [System.NonSerialized] public int Facing = 1;
        [System.NonSerialized] public string State = "idle";
        [System.NonSerialized] public float St;
        /// <summary>1 = full white, fades through pink back to black.</summary>
        [System.NonSerialized] public float Flash;

        // ---- talismans and health
        [System.NonSerialized] public List<Element> Seals = new();
        [System.NonSerialized] public int Partial;
        [System.NonSerialized] public int Hp = 1, MaxHp = 1;
        [System.NonSerialized] public float SealedUntil, BoundUntil;
        /// <summary>Knockback speed (u/s) riding on top of the AI's own velocity; decays e^-11dt.</summary>
        [System.NonSerialized] public float KbV;

        // ---- boss and flags
        [System.NonSerialized] public int Phase, Knots = 1;
        [System.NonSerialized] public bool ShieldUp, Removed, Elite;
        /// <summary>Talismans stop one short of sealing (tutorial partner before its seal step).</summary>
        [System.NonSerialized] public bool HoldSeal;
        /// <summary>Fighting the player. Arena spawns start engaged; level enemies wake when the player comes near.</summary>
        [System.NonSerialized] public bool Engaged = true;
        [System.NonSerialized] public bool Dormant;
        /// <summary>Arena spawn: never loses interest.</summary>
        [System.NonSerialized] public bool Pinned;
        /// <summary>Holds an attack token (World sets it).</summary>
        [System.NonSerialized] public bool hasToken;

        // ---- current attack
        [System.NonSerialized] public EnemyAttack Atk;
        [System.NonSerialized] public bool AtkHitDone;
        /// <summary>Seconds until the next attack may be picked.</summary>
        [System.NonSerialized] public float Cd = 1;

        // ---- private AI state
        float lastSealAt, nextBurnAt, runT, turnT, react = 0.2f, want, wantUntil, evadeReadyAt, holdUntil;
        /// <summary>When the oldest talisman burns next (0 = not burning). Read by the boss bar.</summary>
        public float NextBurnAt => nextBurnAt;
        float lastHitAt = -9, blockUntil;
        int hitsInRow;
        bool glinted, inited;
        // the AI's own horizontal velocity (prototype vx); the motor gets vx + knockback
        float vx;
        bool onGround;
        float appliedKb;
        bool frozen; float frozenVy;
        AfterPhysics after;

        public float H => Def ? Def.height : 1.4f;
        public Vector2 Feet => Motor && Motor.Body ? Motor.Position : (Vector2)transform.position;
        /// <summary>AI horizontal velocity (u/s) without knockback.</summary>
        public float Vx { get => vx; set => vx = value; }
        /// <summary>Talismans needed to seal now.</summary>
        public int Req => Def.req[Mathf.Min(Phase, Def.req.Count - 1)] + (Elite ? 1 : 0);
        public bool IsBoss => Kind == EnemyKind.Boss;
        public string KindId => Kind.ToString().ToLowerInvariant();

        int IGameTick.TickOrder => Game.Core.TickOrder.Enemies;
        int IRealTick.TickOrder => 800;

        // ---------------------------------------------------------------- setup
        void Awake()
        {
            if (!Motor) Motor = GetComponent<CharacterMotor2D>();
            after = new AfterPhysics(this);
        }

        void Start()
        {
            // placed in a scene by hand: set up from the Inspector's definition
            if (!inited) Init(Def ? Def : EnemyFactory.Definition(Kind), transform.position);
        }

        void OnEnable()
        {
            GameLoop.Register((IGameTick)this);
            GameLoop.Register((IRealTick)this);
            if (after != null) GameLoop.Register(after);
        }

        void OnDisable()
        {
            GameLoop.Unregister((IGameTick)this);
            GameLoop.Unregister((IRealTick)this);
            if (after != null) GameLoop.Unregister(after);
        }

        void OnDestroy()
        {
            if (hasToken) World.ReleaseToken(this);
            World.Enemies.Remove(this);
        }

        /// <summary>Apply a definition and stand at <paramref name="feet"/> (prototype constructor). Adds to World.Enemies.</summary>
        public void Init(EnemyDefinition def, Vector2 feet)
        {
            inited = true;
            Def = def; Kind = def.kind;
            if (!Motor) Motor = GetComponent<CharacterMotor2D>();
            Hp = MaxHp = def.hp;
            Knots = IsBoss ? 3 : 1;
            ShieldUp = def.shield;
            Cd = 0.6f + Rng.Value * 0.6f;
            Motor.width = H * 0.3f; Motor.height = H * 0.8f; Motor.ApplySize();
            Motor.edgeStop = true; Motor.useGravity = true; Motor.gravityMultiplier = 1f;
            // actors pass through each other, as in the prototype
            int actors = LayerMask.GetMask("Player", "Enemy");
            if (actors != 0 && Motor.Collider) Motor.Collider.excludeLayers |= actors;
            EnsureVisuals();
            Motor.Teleport(feet);
            if (!World.Enemies.Contains(this)) World.Enemies.Add(this);
        }

        void EnsureVisuals()
        {
            if (!Sprite) Sprite = GetComponentInChildren<SilhouetteSprite>(true);
            if (!Sprite)
            {
                var sgo = new GameObject("Sprite");
                sgo.SetActive(false); // so Awake builds the renderers with our sorting order
                sgo.transform.SetParent(transform, false);
                Sprite = sgo.AddComponent<SilhouetteSprite>();
                Sprite.sortingOrder = IsBoss ? 8 : 9; // prototype depth: boss 49, others 50, player 52
                Sprite.sheet = Def.sheet; Sprite.height = H;
                sgo.SetActive(true);
            }
            else Sprite.Init(Def.sheet ? Def.sheet : Sprite.sheet, H);

            if (!Deco)
            {
                var dgo = new GameObject("Deco");
                dgo.transform.SetParent(transform, false);
                Deco = dgo.AddComponent<ShapeBatch>();
            }
            Deco.SetSorting(Sprite.sortingLayer, Sprite.sortingOrder * 10 + 5);
            if (!DecoSprites)
            {
                var sgo = new GameObject("Deco Sprites", typeof(MeshFilter), typeof(MeshRenderer));
                sgo.transform.SetParent(transform, false);
                sgo.SetActive(false);
                DecoSprites = sgo.AddComponent<SpriteBatch>();
                sgo.SetActive(true);
            }
            DecoSprites.SetSorting(Sprite.sortingLayer, Sprite.sortingOrder * 10 + 6);
        }

        /// <summary>Raise this enemy's sprite and decorations together (execution cinematic). 0 resets.</summary>
        public void SetSortingBoost(int boost)
        {
            if (Sprite) Sprite.SetSortingBoost(boost);
            if (Deco && Sprite) Deco.SetSorting(Sprite.sortingLayer, (Sprite.sortingOrder + boost) * 10 + 5);
            if (DecoSprites && Sprite) DecoSprites.SetSorting(Sprite.sortingLayer, (Sprite.sortingOrder + boost) * 10 + 6);
        }

        // ---------------------------------------------------------------- actor helpers
        public void Set(string state)
        {
            // Interruptions (including recovery -> flinch/block) must never strand a token.
            if (hasToken && state != "wind" && state != "act" && state != "rec") World.ReleaseToken(this);
            State = state; St = 0;
        }

        public Vector2 Head() { var p = Feet; return new Vector2(p.x - Facing * H * 0.02f, p.y + H * 0.9f); }
        public Vector2 Chest() { var p = Feet; return new Vector2(p.x, p.y + H * 0.62f); }
        public Vector2 Hip() { var p = Feet; return new Vector2(p.x, p.y + H * 0.4f); }
        public Vector2 Tip() { var p = Feet; return new Vector2(p.x + Facing * H * 0.42f, p.y + H * 0.66f); }

        /// <summary>40% of the height wide, 95% tall, standing on the feet.</summary>
        public Box HurtBox()
        {
            var p = Feet; float h = H * 0.95f, w = H * 0.4f;
            return new Box(p.x - w / 2, p.y, w, h);
        }

        public Color BodyColor()
        {
            if (Flash <= 0) return Palette.Silhouette;
            if (Flash > 0.55f) return Color.white;
            // fade through pink back to black, as Nine Sols does
            float t = Flash / 0.55f;
            int r = Round(0x0a + (0xff - 0x0a) * t), g = Round(0x0a + (0xb8 - 0x0a) * t * t), b = Round(0x0d + (0xc4 - 0x0d) * t * t);
            return new Color(r / 255f, g / 255f, b / 255f);
        }

        public bool Alive() => State != "dying" && State != "dead";
        public bool Vulnerable() => Alive() && State != "sealed" && State != "knot" && State != "enter";
        public float SpeedMul() => IsBoss ? 1 + Phase * 0.12f : 1f;

        // ---------------------------------------------------------------- tick
        public void GameTick(float dt)
        {
            if (!inited || !Def) return;
            if (Removed)
            {
                if (Motor && Motor.Body && Motor.Body.simulated) { Motor.Velocity = Vector2.zero; Motor.Body.simulated = false; }
                return;
            }
            onGround = Motor.OnGround;
            Think(dt);

            if (State == "bound" || State == "dying")
            {
                // the prototype skips physics here: the body hangs where it is
                if (!frozen) { frozen = true; frozenVy = Motor.Vy; }
                Motor.useGravity = false; Motor.Velocity = Vector2.zero; appliedKb = 0;
            }
            else
            {
                if (frozen) { frozen = false; Motor.useGravity = true; Motor.Vy = frozenVy; }
                // only enemies inside a locked arena are held by its edges
                var feet = Feet;
                bool inArena = feet.x >= World.Bounds.min - 0.6f && feet.x <= World.Bounds.max + 0.6f;
                var wb = inArena ? World.Bounds : World.LevelBounds;
                Motor.XBounds = State == "enter" ? new Vector2(wb.min - 4f, wb.max + 4f) : new Vector2(wb.min + 0.3f, wb.max - 0.3f);
                // a parried enemy can be knocked off a ledge; otherwise enemies keep to their floor
                Motor.edgeStop = !(State == "parried" || State == "enter" || (State == "act" && Atk != null && Atk.leap) || !onGround);
                Motor.gravityMultiplier = 1f;
                // knockback rides on top of whatever the AI wants (read back after physics)
                appliedKb = KbV;
                Motor.Vx = vx + appliedKb;
            }
            Flash = Mathf.Max(0, Flash - dt * 7);
        }

        /// <summary>After the physics step: take the knockback back out, stop it at walls and ledges, let it decay.</summary>
        void PostPhysics(float dt)
        {
            if (!inited || Removed || frozen || !Motor) return;
            float v = Motor.Vx;
            if (appliedKb != 0)
            {
                if (Mathf.Abs(v) < 1e-4f) { KbV = 0; v = 0; } else v -= appliedKb;
                KbV *= Mathf.Exp(-dt * 11);
                if (Mathf.Abs(KbV) < 0.08f) KbV = 0;
            }
            vx = v;
            appliedKb = 0;
        }

        sealed class AfterPhysics : IGameTick
        {
            readonly Enemy e;
            public AfterPhysics(Enemy e) { this.e = e; }
            public int TickOrder => Game.Core.TickOrder.Motors + 5;
            public void GameTick(float dt) { if (e) e.PostPhysics(dt); }
        }

        // ---------------------------------------------------------------- small helpers
        static int Round(float v) => Mathf.FloorToInt(v + 0.5f); // JS Math.round
        /// <summary>JS Math.sign: 0 for 0.</summary>
        static int Sgn(float v) => v > 0 ? 1 : v < 0 ? -1 : 0;
        /// <summary>Math.sign(v) || fallback.</summary>
        static int SgnOr(float v, int fallback) => v > 0 ? 1 : v < 0 ? -1 : fallback;

        static FxSystem FxBack => World.Fx ? World.Fx : null;
        static FxSystem FxFront => World.FxTop ? World.FxTop : null;

        /// <summary>Sprite frame; falls back to idle when the sheet has no such animation yet.</summary>
        void Anim(string anim, float frame)
        {
            if (!Sprite) return;
            if (Sprite.sheet && Sprite.sheet.Get(anim) == null) anim = "idle";
            Sprite.Set(anim, frame);
        }

        int Frames(string anim) => Sprite ? Sprite.Frames(anim) : 1;
        float Rate(string anim) => Sprite && Sprite.sheet ? Sprite.sheet.Rate(anim) : 1f;

        void Tel(string ev, string extra = null) =>
            World.Telemetry(ev, extra == null ? $"{{\"kind\":\"{KindId}\"}}" : $"{{\"kind\":\"{KindId}\",{extra}}}");
    }
}
