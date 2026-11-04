using System.Collections.Generic;
using UnityEngine;
using Ofuda.Core;
using Ofuda.Enemies;

namespace Ofuda.Combat
{
    /// <summary>
    /// Every projectile in flight (prototype updateProjs / projectileHits / drawProj): thrown
    /// talismans with their elements, shuriken and kunai (parried ones fly back as the player's),
    /// the boss's ground waves and rising spikes, and the wind-cut passive. Moves them on game
    /// time, resolves hits against the player (through <see cref="CombatDirector.EnemyHitsPlayer"/>)
    /// and enemies, and draws them into its own <see cref="ShapeBatch"/> each frame.
    /// </summary>
    [RequireComponent(typeof(ShapeBatch))]
    public class ProjectileSystem : MonoBehaviour, IGameTick, IRealTick
    {
        public string sortingLayer = "FX";
        [Tooltip("Between World.Fx (-10) and World.FxTop (10), as in the prototype.")]
        public int sortingOrder = 0;

        readonly List<Proj> projs = new();
        ShapeBatch g;
        static readonly List<Vector2> pts = new();

        public IReadOnlyList<Proj> All => projs;

        int IGameTick.TickOrder => TickOrder.Projectiles;
        int IRealTick.TickOrder => TickOrder.Camera - 90; // with the actor draws, after the fx step

        void Awake()
        {
            World.Projectiles = this;
            g = GetComponent<ShapeBatch>();
            g.SetSorting(sortingLayer, sortingOrder);
        }

        void OnEnable() { GameLoop.Register((IGameTick)this); GameLoop.Register((IRealTick)this); }
        void OnDisable() { GameLoop.Unregister((IGameTick)this); GameLoop.Unregister((IRealTick)this); }
        void OnDestroy() { if (World.Projectiles == this) World.Projectiles = null; }

        public void Spawn(Proj p)
        {
            if (p == null) return;
            projs.Add(p);
            // stage mode: O alternates fire and bind once both are unlocked
            var pl = World.Player;
            if (pl && p.owner == Proj.Owner.Player && p.kind == Proj.Kind.Talisman && RunState.Specials.Count > 1 && (p.el == Element.Fire || p.el == Element.Bind))
                pl.Slot2 = p.el == Element.Fire ? Element.Bind : Element.Fire;
        }

        /// <summary>Remove every projectile (arena reset, respawn).</summary>
        public void Clear() => projs.Clear();

        static int Sgn(float v) => v > 0 ? 1 : v < 0 ? -1 : 0;

        // ---------------------------------------------------------------- update
        public void GameTick(float dt)
        {
            var p = World.Player;
            var combat = World.Combat;
            var fx = World.Fx;
            // index loop: hits can spawn projectiles (wind cut) that are visited this frame too
            for (int i = 0; i < projs.Count; i++)
            {
                var pr = projs[i];
                pr.life -= dt; pr.spin += dt * 20;
                if (pr.kind == Proj.Kind.Spike)
                {
                    float gy = pr.gy;
                    pr.warn -= dt;
                    if (pr.warn <= 0 && !pr.hit.Contains("fx"))
                    {
                        pr.hit.Add("fx");
                        if (fx) fx.Burst(new Vector2(pr.pos.x, gy), 8, Palette.RedDark, 3f, PartKind.Ink, new PartOpts(size: 0.05f, grav: -9f));
                        World.Shake(0.03f, 0.06f);
                    }
                    if (p && combat && pr.warn <= 0 && !pr.hit.Contains(p) && Mathf.Abs(p.Feet.x - pr.pos.x) < 0.3f && p.Feet.y < gy + 1.5f && p.Feet.y > gy - 0.3f)
                    {
                        pr.hit.Add(p);
                        combat.EnemyHitsPlayer(pr.from, true, pr.dmg, pr.pos.x, null);
                    }
                    continue;
                }
                pr.pos += pr.vel * dt;
                if (pr.kind == Proj.Kind.Talisman) pr.vel.y -= 1.2f * dt; // thrown slips arc down
                if (pr.kind == Proj.Kind.Wave)
                {
                    float gy = pr.gy;
                    if (p && combat && !pr.hit.Contains(p) && Mathf.Abs(p.Feet.x - pr.pos.x) < 0.36f && p.Feet.y < gy + 0.5f && p.Feet.y > gy - 0.3f)
                    {
                        pr.hit.Add(p);
                        combat.EnemyHitsPlayer(pr.from, true, pr.dmg, pr.pos.x - pr.vel.x, null);
                    }
                    if (fx && Random.value < 0.6f) fx.Burst(new Vector2(pr.pos.x, gy + 0.04f), 1, Palette.Hex(0x1a1210), 1.2f, PartKind.Ink, new PartOpts(size: 0.06f, grav: 0.6f, max: 0.4f));
                    continue;
                }
                if (pr.owner == Proj.Owner.Enemy)
                {
                    if (p && combat && !pr.hit.Contains(p) && Mathf.Abs(p.Feet.x - pr.pos.x) < 0.24f && pr.pos.y < p.Feet.y + 1.5f && pr.pos.y > p.Feet.y)
                    {
                        pr.hit.Add(p);
                        var r = combat.EnemyHitsPlayer(pr.from, pr.red, pr.dmg, pr.pos.x - pr.vel.x * 0.05f, pr);
                        if (r == "dodge") pr.hit.Add(p);
                    }
                }
                else
                {
                    if (CombatDirector.OnProj != null && CombatDirector.OnProj(pr)) { pr.life = 0; continue; }
                    var es = World.Enemies;
                    for (int j = 0; j < es.Count; j++)
                    {
                        var e = es[j];
                        if (!e || !e.Alive() || pr.hit.Contains(e) || e.State == "enter") continue;
                        var box = new Box(pr.pos.x - pr.w / 2, pr.pos.y - pr.h / 2, pr.w, pr.h);
                        if (!box.Overlaps(e.HurtBox())) continue;
                        pr.hit.Add(e);
                        Hits(pr, e);
                        if (pr.kind != Proj.Kind.Windcut && pr.el != Element.Wind) { pr.life = 0; break; }
                    }
                }
                if (LevelQuery.PointSolid(pr.pos) || pr.pos.y < World.LevelBottom - 0.4f)
                {
                    if (pr.life > 0 && fx) fx.Burst(pr.pos, 5, pr.owner == Proj.Owner.Player ? Palette.Talisman : Color.white, 1.2f, PartKind.Paper, new PartOpts(size: 0.025f, grav: -3f, max: 0.4f));
                    pr.life = 0;
                }
            }
            var b = World.Bounds;
            for (int i = projs.Count - 1; i >= 0; i--)
            {
                var pr = projs[i];
                if (pr.life > 0 && pr.pos.x > b.min - 6f && pr.pos.x < b.max + 6f) continue;
                projs.RemoveAt(i);
            }
        }

        /// <summary>A player-owned projectile reaches an enemy (prototype projectileHits).</summary>
        void Hits(Proj pr, Enemy e)
        {
            var p = World.Player;
            var fx = World.Fx;
            string kind = CombatDirector.KindName(e);
            if (pr.kind == Proj.Kind.Shuriken || pr.kind == Proj.Kind.Kunai)
            {
                // a parried throw flies back and counts as a whole talisman
                e.Flash = 1; e.AddSeal(Element.Basic); e.Damage(6); if (!e.IsBoss && e.Alive()) e.Parried(); Sfx.Hit();
                if (fx) fx.Directional(pr.pos, 8, Color.white, Sgn(pr.vel.x), 1f, 5f, PartKind.Spark);
                World.Telemetry("reflectHit", CombatDirector.J("kind", kind));
                return;
            }
            if (pr.kind == Proj.Kind.Windcut) { e.Flash = 1; e.AddSeal(Element.Wind); e.Damage(5); Sfx.Hit(); return; }
            bool frontal = p && Sgn(p.Feet.x - e.Feet.x) == e.Facing;
            if (e.Kind == EnemyKind.Monk && e.ShieldUp && frontal && pr.el != Element.Fire && e.State != "parried")
            {
                Sfx.Block();
                if (fx) fx.Burst(pr.pos, 8, Palette.Talisman, 1.6f, PartKind.Paper, new PartOpts(size: 0.03f));
                World.Telemetry("shieldBlock", CombatDirector.J("proj", true));
                return;
            }
            e.Flash = 1;
            var el = pr.el;
            var feet = e.Feet;
            if (el == Element.Fire)
            {
                if (e.Kind == EnemyKind.Monk && e.ShieldUp)
                {
                    e.ShieldUp = false;
                    if (fx) fx.Burst(feet + new Vector2(e.Facing * 0.3f, 0.9f), 24, Palette.Hex(0xff6a1a), 3.2f, PartKind.Dot, new PartOpts(size: 0.04f, grav: 2f, max: 0.8f));
                    World.Telemetry("shieldBurnt");
                }
                if (fx) fx.Burst(feet + new Vector2(0, 0.9f), 14, Palette.Hex(0xff6a1a), 2.2f, PartKind.Dot, new PartOpts(size: 0.03f, grav: 2.6f, max: 0.7f));
            }
            if (el == Element.Bind && e.State != "sealed")
            {
                e.BoundUntil = World.Now + (e.IsBoss ? 0.6f : 1.3f);
                if (e.hasToken) World.ReleaseToken(e);
                e.Atk = null; e.Set("bound");
                if (World.FxTop) World.FxTop.Ring(feet + new Vector2(0, e.H * 0.55f), 0.2f, 0.7f, Palette.Hex(0xb02090), 0.4f, 0.05f);
            }
            if (el == Element.Shadow && p)
            {
                int side = Sgn(e.Feet.x - p.Feet.x); if (side == 0) side = 1;
                if (fx) fx.Burst(p.Feet + new Vector2(0, 0.7f), 14, Color.black, 2f, PartKind.Ink, new PartOpts(size: 0.06f, grav: 0f, max: 0.5f));
                p.Motor.Teleport(new Vector2(e.Feet.x + side * 0.7f, p.Feet.y), false);
                p.Facing = -side; p.IframesUntil = World.Now + 0.3f;
                if (fx) fx.Burst(p.Feet + new Vector2(0, 0.7f), 14, Color.black, 2f, PartKind.Ink, new PartOpts(size: 0.06f, grav: 0f, max: 0.5f));
            }
            e.AddSeal(el);
            e.Damage(el == Element.Fire ? 8 : 4);
            if (el != Element.Bind && e.Alive()) e.Flinch();
            World.Telemetry("talismanHit", CombatDirector.J("kind", kind, "el", el.ToString().ToLowerInvariant()));
        }

        // ---------------------------------------------------------------- draw
        public void RealTick(float realDt)
        {
            if (!g) return;
            g.Clear();
            foreach (var pr in projs) Draw(pr);
            g.Flush();
        }

        static Color A(Color c, float a) => new(c.r, c.g, c.b, Mathf.Clamp01(a));

        void Draw(Proj pr)
        {
            var x = pr.pos;
            switch (pr.kind)
            {
                case Proj.Kind.Talisman:
                {
                    // spin negated so the slip turns the same way on screen as the prototype
                    float c = Mathf.Cos(-pr.spin * 0.4f), s = Mathf.Sin(-pr.spin * 0.4f);
                    var col = pr.el switch
                    {
                        Element.Fire => Palette.Hex(0xff5a1f),
                        Element.Bind => Palette.Hex(0xb02090),
                        Element.Wind => Palette.Hex(0xe8eeff),
                        Element.Shadow => Palette.Hex(0x2a1238),
                        _ => Palette.Talisman,
                    };
                    g.Circle(x, 0.14f, A(col, 0.35f), 16);
                    Vector2 R(float px, float py) => x + new Vector2(px * c - py * s, px * s + py * c);
                    g.Quad(R(-0.06f, -0.11f), R(0.06f, -0.11f), R(0.06f, 0.11f), R(-0.06f, 0.11f), col);
                    g.Line(x, x - pr.vel * 0.04f, 0.02f, A(col, 0.5f));
                    break;
                }
                case Proj.Kind.Shuriken:
                case Proj.Kind.Kunai:
                {
                    var col = pr.owner == Proj.Owner.Player ? Color.white : Palette.Hex(0x0a0a0d);
                    if (pr.kind == Proj.Kind.Shuriken)
                    {
                        pts.Clear();
                        for (int i = 0; i < 8; i++)
                        {
                            float a = -pr.spin + i * Mathf.PI / 4, r = i % 2 == 1 ? 0.04f : 0.12f;
                            pts.Add(x + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                        }
                        g.Poly(pts, col);
                    }
                    else
                    {
                        var d = pr.vel.sqrMagnitude > 1e-8f ? pr.vel.normalized : Vector2.right;
                        g.Line(x, x - d * 0.26f, 0.04f, col);
                    }
                    g.Circle(x, 0.1f, A(Color.white, 0.25f), 12);
                    break;
                }
                case Proj.Kind.Wave:
                {
                    float gy = pr.gy; int sd = Sgn(pr.vel.x);
                    g.Tri(new(x.x - 0.3f, gy), new(x.x + 0.3f, gy), new(x.x + sd * 0.1f, gy + 0.46f), A(Palette.RedDark, 0.9f));
                    g.Tri(new(x.x - 0.14f, gy), new(x.x + 0.14f, gy), new(x.x + sd * 0.06f, gy + 0.3f), A(Palette.Red, 0.8f));
                    break;
                }
                case Proj.Kind.Spike:
                {
                    float gy = pr.gy;
                    if (pr.warn > 0)
                    {
                        // pulsing red ellipse where the spike will rise
                        pts.Clear();
                        for (int i = 0; i < 16; i++) { float a = i * Mathf.PI * 2 / 16; pts.Add(new Vector2(x.x + Mathf.Cos(a) * 0.35f, gy + Mathf.Sin(a) * 0.08f)); }
                        g.Poly(pts, A(Palette.Red, 0.25f + Mathf.Sin(GameClock.Real * 30) * 0.15f));
                    }
                    else
                    {
                        float t = Mathf.Min(1, -pr.warn / 0.06f);
                        g.Tri(new(x.x - 0.22f, gy), new(x.x + 0.22f, gy), new(x.x, gy + 1.5f * t), Palette.Hex(0x12060a));
                        g.Tri(new(x.x - 0.08f, gy), new(x.x + 0.08f, gy), new(x.x, gy + 1.2f * t), A(Palette.Red, 0.9f));
                    }
                    break;
                }
                case Proj.Kind.Windcut:
                {
                    // the prototype's arcs open towards +x whatever the flight direction; kept as is
                    g.Arc(x, 0.36f, -1.2f, 1.2f, 0.05f, A(Color.white, 0.8f));
                    g.Arc(x - new Vector2(0.06f * Sgn(pr.vel.x), 0), 0.3f, -1.1f, 1.1f, 0.02f, A(Palette.PlayerFx, 0.8f));
                    break;
                }
            }
        }
    }
}
