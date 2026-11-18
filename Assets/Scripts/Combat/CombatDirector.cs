using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using Game.Core;
using Game.Enemies;
using Game.Player;

namespace Game.Combat
{
    /// <summary>
    /// Combat resolution (prototype game.ts resolve / enemyHitsPlayer / cleanup): the player's
    /// blade against enemies (sealed hits, plunge, monk shield, enemy block, clean hits), enemy
    /// blades against the player (parry, guard, dodge, hurt), the execution cinematic, kills with
    /// the split silhouette, the execute prompt and the hitbox debug view. Also steps both
    /// <see cref="FxSystem"/> layers and owns <see cref="World.WorldUi"/>: cleared at real-tick
    /// order 790, enemies add their gauges at 800, flushed at 850.
    /// </summary>
    public partial class CombatDirector : MonoBehaviour, IGameTick, IRealTick
    {
        /// <summary>Stage hook (prototype ctl.onBlade): every frame the player's blade is active, with its box and hit set.</summary>
        public static System.Action<Box, HashSet<object>> OnBlade;
        /// <summary>Stage hook (prototype ctl.onProj): a player projectile in flight. Return true to consume it.</summary>
        public static System.Func<Proj, bool> OnProj;
        /// <summary>Stage hook (prototype ctl.onKill): an enemy was killed (split, dies one second later).</summary>
        public static System.Action<Enemy> OnKill;
        /// <summary>Stage hook (prototype ctl.onKnot): a boss knot was cut and the boss stands up again.</summary>
        public static System.Action<Enemy> OnKnot;

        /// <summary>F1: draw hurt boxes and attack boxes into World.WorldUi.</summary>
        public static bool ShowHitboxes;

        [Tooltip("Screen overlay for the execution cinematic (ShapeBatch with followCamera). Created if empty.")]
        public ShapeBatch overlay;

        /// <summary>1 right after the player is hurt, fading out (HUD vignette).</summary>
        public float HurtPulse { get; private set; }

        int IGameTick.TickOrder => TickOrder.Resolve;
        int IRealTick.TickOrder => 700; // before actor draws (800): runs the cinematic, steps fx

        Cleanup cleanup;
        RealStep uiBegin, uiEnd, late;

        static CombatTuning T => CombatTuning.I;

        void Awake()
        {
            World.Combat = this;
            EnsureSceneSystems();
        }

        void OnEnable()
        {
            cleanup ??= new Cleanup(this);
            uiBegin ??= new RealStep(this, 790, d => d.BeginWorldUi());
            uiEnd ??= new RealStep(this, 850, d => d.EndWorldUi());
            late ??= new RealStep(this, TickOrder.Camera + 50, d => d.DrawOverlay()); // after the camera moved and shook
            GameLoop.Register((IGameTick)this); GameLoop.Register((IRealTick)this);
            GameLoop.Register(cleanup); GameLoop.Register(uiBegin); GameLoop.Register(uiEnd); GameLoop.Register(late);
        }

        void OnDisable()
        {
            GameLoop.Unregister((IGameTick)this); GameLoop.Unregister((IRealTick)this);
            GameLoop.Unregister(cleanup); GameLoop.Unregister(uiBegin); GameLoop.Unregister(uiEnd); GameLoop.Unregister(late);
        }

        void OnDestroy()
        {
            if (exec != null) EndCinematicState();
            foreach (var s in splits) s.Dispose();
            splits.Clear();
            if (World.Combat == this) World.Combat = null;
        }

        // ---------------------------------------------------------------- scene setup
        /// <summary>
        /// Create any missing combat scene systems so a bare test scene works: World.Fx (FX -10),
        /// World.FxTop (FX 10), World.WorldUi (FX 20), the execution overlay, the projectile system
        /// and the director itself. Existing objects are found and reused.
        /// </summary>
        public static void EnsureSceneSystems()
        {
            if (!World.Fx || !World.FxTop)
            {
                foreach (var f in FindObjectsByType<FxSystem>(FindObjectsSortMode.None))
                {
                    if (f.top) { if (!World.FxTop) World.FxTop = f; }
                    else if (!World.Fx) World.Fx = f;
                }
            }
            if (!World.Fx) World.Fx = MakeFx("Fx", false, -10);
            if (!World.FxTop) World.FxTop = MakeFx("FxTop", true, 10);
            if (!World.WorldUi)
            {
                var go = new GameObject("WorldUi");
                var b = go.AddComponent<ShapeBatch>();
                b.SetSorting("FX", 20);
                World.WorldUi = b;
            }
            if (!World.Projectiles) World.Projectiles = FindAnyObjectByType<ProjectileSystem>();
            if (!World.Projectiles) World.Projectiles = new GameObject("Projectiles").AddComponent<ProjectileSystem>();
            if (!World.Combat) World.Combat = FindAnyObjectByType<CombatDirector>();
            if (!World.Combat) World.Combat = new GameObject("CombatDirector").AddComponent<CombatDirector>();
            var d = World.Combat;
            if (!d.overlay)
            {
                foreach (var b in FindObjectsByType<ShapeBatch>(FindObjectsSortMode.None))
                    if (b.followCamera && b != World.WorldUi) { d.overlay = b; break; }
            }
            if (!d.overlay)
            {
                var go = new GameObject("ExecOverlay");
                d.overlay = go.AddComponent<ShapeBatch>();
                d.overlay.followCamera = true;
            }
            // above every world layer; the execution pair and FxTop are lifted above it
            d.overlay.SetSorting(OverlayLayer, OverlayOrder);
        }

        static FxSystem MakeFx(string name, bool top, int order)
        {
            var go = new GameObject(name);
            go.SetActive(false); // set the flag before Awake registers it
            var f = go.AddComponent<FxSystem>();
            f.top = top;
            go.SetActive(true);
            f.Batch.SetSorting("FX", order);
            return f;
        }

        // ---------------------------------------------------------------- helpers
        internal static int Sgn(float v) => v > 0 ? 1 : v < 0 ? -1 : 0;

        internal static string KindName(Enemy e) => e ? e.Kind.ToString().ToLowerInvariant() : "none";

        /// <summary>Tiny JSON object for telemetry: J("kind", "monk", "perfect", true).</summary>
        internal static string J(params object[] kv)
        {
            var sb = new StringBuilder("{");
            for (int i = 0; i + 1 < kv.Length; i += 2)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(kv[i]).Append("\":");
                var v = kv[i + 1];
                switch (v)
                {
                    case null: sb.Append("null"); break;
                    case bool b: sb.Append(b ? "true" : "false"); break;
                    case float f: sb.Append(f.ToString("0.###", CultureInfo.InvariantCulture)); break;
                    case int n: sb.Append(n.ToString(CultureInfo.InvariantCulture)); break;
                    default: sb.Append('"').Append(v).Append('"'); break;
                }
            }
            return sb.Append('}').ToString();
        }

        static int RoundJs(float v) => Mathf.FloorToInt(v + 0.5f);

        // ---------------------------------------------------------------- resolve (game time)
        public void GameTick(float dt)
        {
            var p = World.Player;
            if (!p) return;
            var es = World.Enemies;
            var fx = World.Fx; var fxTop = World.FxTop;
            // player blade vs enemies
            if (p.AtkActive())
            {
                var box = p.AtkBox();
                OnBlade?.Invoke(box, p.AtkHit);
                var atk = p.Atk;
                for (int i = 0; i < es.Count; i++)
                {
                    var e = es[i];
                    if (!e || !e.Alive() || p.AtkHit.Contains(e) || e.State == "enter") continue;
                    if (!box.Overlaps(e.HurtBox())) continue;
                    p.AtkHit.Add(e);
                    var contact = new Vector2(e.Feet.x - p.Facing * 0.14f, p.Feet.y + 0.9f);
                    if (e.State == "sealed")
                    {
                        e.Flash = 0.8f; Sfx.Hit(true); e.Damage(atk.heavy ? 18 : 10); World.HitStop(T.hitstopHit);
                        continue;
                    }
                    if (atk.plunge)
                    {
                        // a drop from above lands one whole talisman and bounces the player off
                        e.Flash = 1; e.AddSeal(Element.Basic); e.Damage(12); e.Flinch();
                        p.Motor.Vy = 7.6f; p.Set("free");
                        World.HitStop(T.hitstopHit * 1.8f); World.Shake(0.05f, 0.1f); Sfx.Hit();
                        var top = e.Feet + new Vector2(0, e.H * 0.9f);
                        if (fxTop) fxTop.Star(top, 0.4f, Color.white, 0.2f);
                        BloodFx.Flash(top, 0.8f);
                        if (fx) fx.Burst(top, 10, Palette.PlayerFx, 3f, PartKind.Dot, new PartOpts(size: 0.03f, grav: -2f, max: 0.4f));
                        World.Telemetry("plunge", J("kind", KindName(e)));
                        break;
                    }
                    bool frontal = Sgn(p.Feet.x - e.Feet.x) == e.Facing;
                    if (e.Kind == EnemyKind.Monk && e.ShieldUp && frontal && e.State != "parried" && e.State != "bound" && e.State != "flinch")
                    {
                        Sfx.Block(); World.HitStop(T.hitstopBlock); World.Shake(0.02f, 0.06f);
                        if (fx) fx.Directional(contact, 10, Palette.Hex(0xffe3b0), -p.Facing, 1.2f, 5.2f, PartKind.Spark);
                        p.Motor.Vx = -p.Facing * 2.6f;
                        World.Telemetry("shieldBlock");
                        continue;
                    }
                    if (e.TakeHit() == HitResult.Blocked)
                    {
                        Sfx.Block(); World.HitStop(T.hitstopBlock); World.Shake(0.02f, 0.06f);
                        if (fx) fx.Directional(contact, 12, Color.white, -p.Facing, 1.4f, 6f, PartKind.Spark);
                        if (fxTop) fxTop.Star(contact, 0.26f, Color.white, 0.14f);
                        BloodFx.Flash(contact, 0.55f);
                        p.Motor.Vx = -p.Facing * 2.4f; e.Knock(p.Facing, 1.6f);
                        continue;
                    }
                    e.Flash = 1;
                    bool heavy = atk.heavy;
                    e.AddHit(heavy && World.Passives.Contains("thirdCut") ? 3 : 1);
                    e.Damage(heavy ? 14 : 8);
                    if (!e.Alive()) continue;
                    e.Flinch();
                    e.Knock(p.Facing, heavy ? 5.5f : 3.3f);
                    World.HitStop(heavy ? T.hitstopHit * 1.6f : T.hitstopHit); World.Shake(heavy ? 0.04f : 0.02f, 0.08f);
                    Sfx.Hit(heavy);
                    if (fx)
                    {
                        fx.Directional(contact, 8, Color.white, p.Facing, 0.9f, 7f, PartKind.Spark, new PartOpts(size: 0.02f));
                        // the player's own colour on every clean hit, as Nine Sols does with teal
                        fx.Burst(contact, heavy ? 10 : 6, Palette.PlayerFx, heavy ? 3.2f : 2.2f, PartKind.Dot, new PartOpts(size: 0.03f, grav: -1.2f, max: 0.35f));
                        fx.Directional(contact, 6, Palette.RedDark, p.Facing, 0.7f, 3.8f, PartKind.Ink, new PartOpts(size: 0.05f, grav: -9f, max: 0.6f));
                    }
                    // blood thrown along the cut; a flash of light on a heavy blow
                    BloodFx.Spray(contact, new Vector2(p.Facing, 0.25f), heavy ? 1.35f : 0.85f);
                    if (heavy) BloodFx.Flash(contact, 0.7f);
                    World.Telemetry("hit", J("kind", KindName(e)));
                }
            }
            // enemy blades vs player
            for (int i = 0; i < es.Count; i++)
            {
                var e = es[i];
                if (!e || !e.AtkActive()) continue;
                if (!e.CanHit(p.HurtBox())) continue;
                e.AtkHitDone = true;

                EnemyHitsPlayer(e, e.Atk.red, e.Atk.dmg, e.Feet.x, null);
            }
        }

        /// <summary>
        /// An enemy blade or projectile reaches the player (shared by both). Returns
        /// "parry", "block", "dodge" or "hit". A parried projectile flies back as the player's.
        /// </summary>
        public string EnemyHitsPlayer(Enemy e, bool red, int dmg, float fromX, Proj proj)
        {
            var p = World.Player;
            if (!p || p.Dead) return "dodge";
            float now = World.Now;
            if (now < p.IframesUntil) { if (p.State == "dodge") World.Telemetry("dodged", J("red", red)); return "dodge"; }
            var fx = World.Fx; var fxTop = World.FxTop;
            int f = p.Facing;
            bool facing = Sgn(fromX - p.Feet.x) == f || Mathf.Abs(fromX - p.Feet.x) < 0.2f;
            if (!red && facing && p.ParryActive(now))
            {
                p.ParrySucceeded = true; p.Stats.parries++;
                float lead = now - p.ParryAt;
                bool perfect = lead <= p.ParryWin * 0.5f;
                if (perfect) p.Stats.perfect++;
                if (perfect && World.Passives.Contains("parryHeal")) p.Hp = Mathf.Min(p.MaxHp, p.Hp + 3);
                var c = p.Feet + new Vector2(f * 0.34f, 1f);
                if (fxTop) { fxTop.Star(c, 0.7f, Color.white, 0.26f); fxTop.Ring(c, 0.1f, 0.7f, Color.white, 0.25f, 0.05f); }
                BloodFx.Flash(c, 1.2f, new Color(1f, 0.93f, 0.75f, 1f));
                if (fx) fx.Directional(c, 16, Color.white, -f, 2.2f, 9f, PartKind.Spark, new PartOpts(size: 0.025f));
                Sfx.Parry(perfect); World.HitStop(T.hitstopParry); World.Shake(perfect ? 0.07f : 0.05f, 0.1f);
                // a perfect parry briefly slows the world so the counter window reads
                if (perfect)
                {
                    GameClock.Slow(T.hitstopParry + 0.22f);
                    if (fxTop) fxTop.Ring(c, 0.2f, 1.5f, Palette.Hex(0xfff2c0), 0.35f, 0.03f, 0.45f);
                }
                p.Motor.Vx = -f * 1.2f;
                if (proj != null)
                {
                    proj.owner = Proj.Owner.Player;
                    proj.vel = new Vector2(-proj.vel.x * 1.15f, -proj.vel.y * 0.5f + 0.6f);
                    proj.hit.Clear(); proj.life = 1.5f;
                }
                else if (e)
                {
                    e.Flash = 1;
                    e.Parried();
                    e.AddSeal(Element.Basic, perfect && World.Passives.Contains("perfectTwo") ? 2 : 1);
                    if (perfect && World.Passives.Contains("windCut"))
                        World.SpawnProj(new Proj
                        {
                            pos = p.Feet + new Vector2(f * 0.4f, 0.9f), vel = new Vector2(f * 11f, 0),
                            owner = Proj.Owner.Player, kind = Proj.Kind.Windcut, el = Element.Wind, life = 0.5f, w = 0.3f, h = 0.7f,
                        });
                }
                World.Telemetry("parry", J("lead", lead, "perfect", perfect, "proj", proj != null));
                return "parry";
            }
            bool guard = p.State == "guard";
            bool barrier = red && guard && World.Passives.Contains("barrier") && now >= p.BarrierReadyAt;
            if ((!red || barrier) && guard && facing)
            {
                if (barrier) p.BarrierReadyAt = now + 6;
                if (!Game.Dev.DevMode.Invincible) p.Hp -= RoundJs(dmg * PlayerTuning.I.guardChip);
                p.Motor.Vx = -f * 2.8f;
                Sfx.Block(); World.HitStop(T.hitstopBlock); World.Shake(0.03f, 0.08f);
                if (fx) fx.Directional(p.Feet + new Vector2(f * 0.3f, 1f), 10, Palette.Hex(0xffe9c0), -f, 1.2f, 6f, PartKind.Spark);
                if (p.Hp <= 0) p.Hurt(0, fromX);
                if (proj != null) proj.life = 0;
                World.Telemetry("block", J("red", red));
                return "block";
            }
            p.Hurt(dmg, fromX);
            HurtPulse = 1;
            if (proj != null) proj.life = 0;
            World.Telemetry("hurt", J("red", red, "dmg", dmg,
                "by", e ? KindName(e) : proj != null ? proj.kind.ToString().ToLowerInvariant() : null,
                "atk", e && e.Atk != null ? e.Atk.id : null,
                "est", e ? (object)e.St : null,
                "ps", p.State, "sinceParry", now - p.ParryAt,
                "dist", e ? (object)Mathf.Abs(e.Feet.x - p.Feet.x) : null));
            return "hit";
        }

        // ---------------------------------------------------------------- real-time frame
        public void RealTick(float dtR)
        {
            if (exec != null && !GameClock.Paused) UpdateExec(dtR);
            // effects run on game time, or on real time while the cinematic stops the game
            float fdt = GameClock.Dt > 0 ? GameClock.Dt : exec != null ? dtR : 0f;
            if (World.Fx) World.Fx.Step(fdt);
            if (World.FxTop) World.FxTop.Step(fdt);
            UpdateSplits(dtR);
            if (GameInput.DebugKeyDown(UnityEngine.InputSystem.Key.F1)) ShowHitboxes = !ShowHitboxes;
            HurtPulse = Mathf.Max(0, HurtPulse - dtR * 1.6f);
        }

        /// <summary>Order 790: clear World.WorldUi and add the execute prompt and debug boxes.</summary>
        void BeginWorldUi()
        {
            var u = World.WorldUi;
            if (!u) return;
            u.Clear();
            DrawExecutePrompt(u);
            if (ShowHitboxes) DrawDebug(u);
        }

        /// <summary>Order 850: enemies have added their gauges; build the mesh.</summary>
        void EndWorldUi() { if (World.WorldUi) World.WorldUi.Flush(); }

        void DrawExecutePrompt(ShapeBatch u)
        {
            var p = World.Player;
            if (!p || exec != null) return;
            Enemy ex = null;
            foreach (var e in World.Enemies)
                if (e && e.State == "sealed" && Mathf.Abs(e.Feet.x - p.Feet.x) < T.executeRange + 0.6f) { ex = e; break; }
            if (!ex) return;
            var hc = ex.Head();
            float y = hc.y + 0.78f + Mathf.Sin(GameClock.Real * 8) * 0.03f;
            RoundRect(u, hc.x - 0.15f, y - 0.15f, 0.3f, 0.3f, 0.05f, new Color(0, 0, 0, 0.6f), null, 0);
            RoundRect(u, hc.x - 0.15f, y - 0.15f, 0.3f, 0.3f, 0.05f, null, Color.white, 0.02f);
        }

        static readonly List<Vector2> rr = new();

        /// <summary>Filled and/or stroked rounded rectangle (x, y = bottom-left).</summary>
        static void RoundRect(ShapeBatch g, float x, float y, float w, float h, float r, Color? fill, Color? stroke, float width)
        {
            rr.Clear();
            void Corner(float cx, float cy, float a0)
            {
                for (int i = 0; i <= 4; i++) { float a = a0 + i * Mathf.PI / 8; rr.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r)); }
            }
            Corner(x + w - r, y + r, -Mathf.PI / 2);
            Corner(x + w - r, y + h - r, 0);
            Corner(x + r, y + h - r, Mathf.PI / 2);
            Corner(x + r, y + r, Mathf.PI);
            if (fill.HasValue) g.Poly(rr, fill.Value);
            if (stroke.HasValue) { rr.Add(rr[0]); g.Polyline(rr, width, stroke.Value); }
        }

        static void StrokeBox(ShapeBatch g, Box b, float w, Color c)
        {
            g.Line(new(b.xMin, b.yMin), new(b.xMax, b.yMin), w, c);
            g.Line(new(b.xMax, b.yMin), new(b.xMax, b.yMax), w, c);
            g.Line(new(b.xMax, b.yMax), new(b.xMin, b.yMax), w, c);
            g.Line(new(b.xMin, b.yMax), new(b.xMin, b.yMin), w, c);
        }

        void DrawDebug(ShapeBatch u)
        {
            var p = World.Player;
            if (!p) return;
            var green = Palette.Hex(0x00ff88);
            StrokeBox(u, p.HurtBox(), 0.01f, green);
            if (p.AtkActive()) StrokeBox(u, p.AtkBox(), 0.02f, Palette.Hex(0xffff00));
            foreach (var e in World.Enemies)
            {
                if (!e) continue;
                StrokeBox(u, e.HurtBox(), 0.01f, green);
                if (e.Atk != null && (e.State == "act" || e.State == "wind"))
                    StrokeBox(u, e.AtkBox(), e.State == "act" ? 0.03f : 0.01f, e.Atk.red ? Color.red : Color.white);
            }
        }

        // ---------------------------------------------------------------- cleanup (game time)
        void CleanupTick()
        {
            var es = World.Enemies;
            for (int i = es.Count - 1; i >= 0; i--)
            {
                var e = es[i];
                if (!e) { es.RemoveAt(i); continue; }
                if (!e.Removed) continue;
                if (e.hasToken) World.ReleaseToken(e);
                es.RemoveAt(i);
                Destroy(e.gameObject);
            }
        }

        class Cleanup : IGameTick
        {
            readonly CombatDirector d;
            public Cleanup(CombatDirector d) { this.d = d; }
            public int TickOrder => Core.TickOrder.Cleanup;
            public void GameTick(float dt) { if (d) d.CleanupTick(); }
        }

        /// <summary>An extra real-time step of the director at its own order.</summary>
        class RealStep : IRealTick
        {
            readonly CombatDirector d; readonly int order; readonly System.Action<CombatDirector> run;
            public RealStep(CombatDirector d, int order, System.Action<CombatDirector> run) { this.d = d; this.order = order; this.run = run; }
            public int TickOrder => order;
            public void RealTick(float dtR) { if (d) run(d); }
        }
    }
}
