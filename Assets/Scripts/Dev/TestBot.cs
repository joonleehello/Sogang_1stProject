using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using Game.Core;
using Game.Enemies;

namespace Game.Dev
{
    /// <summary>
    /// Test bot (port of the prototype's bot.ts). Plays by reading telegraphs the way a skilled
    /// player would, by holding actions through <see cref="GameInput.Injected"/>. Used to check
    /// that the Unity port behaves like the prototype: start it from code or the Unity MCP with
    /// <see cref="StartDuel"/> or <see cref="StartRoute"/>, then read <see cref="Result"/>.
    /// Runs before the game loop each frame so its inputs are seen the same frame.
    /// </summary>
    [DefaultExecutionOrder(-1100)]
    public class TestBot : MonoBehaviour
    {
        public enum Mode { Off, Duel, Route }

        public static TestBot Instance { get; private set; }
        /// <summary>Summary of the last finished run (JSON-ish text), or null while running.</summary>
        public static string Result;

        Mode mode;
        float skill = 1, endAt;
        int tick, wp, stuck, since;
        float lastX, best = 1e9f;
        List<Vector3> pts; // x, y, action (1 = press F there)
        readonly List<string> trace = new();

        static TestBot Ensure()
        {
            if (Instance) return Instance;
            var go = new GameObject("[TestBot]");
            return Instance = go.AddComponent<TestBot>();
        }

        /// <summary>Spawn one enemy of <paramref name="kind"/> in front of the player and fight it for <paramref name="seconds"/>.</summary>
        public static void StartDuel(EnemyKind? kind, float seconds, float skill = 1)
        {
            var b = Ensure();
            var p = World.Player;
            World.Log.Clear();
            if (kind.HasValue && p)
            {
                p.Hp = p.MaxHp; p.Ammo = p.MaxAmmo;
                foreach (var e in World.Enemies.ToList()) { if (e) Destroy(e.gameObject); }
                World.Enemies.Clear();
                var en = EnemyFactory.Spawn(kind.Value, Mathf.Min(World.Bounds.max - 1.5f, p.Feet.x + 4.5f));
                if (kind == EnemyKind.Boss) en.Set("idle");
            }
            b.Begin(Mode.Duel, seconds, skill, null);
        }

        /// <summary>Walk, jump and drop through waypoints (x, y, action 1 = press F); fights whatever engages on the way.</summary>
        public static void StartRoute(List<Vector3> waypoints, float seconds, float skill = 1) => Ensure().Begin(Mode.Route, seconds, skill, waypoints);

        public static void Stop() { if (Instance) Instance.Finish(); }

        void Begin(Mode m, float seconds, float s, List<Vector3> route)
        {
            mode = m; skill = s; endAt = Time.unscaledTime + seconds; tick = 0; wp = 0; stuck = 0; since = 0; best = 1e9f;
            pts = route; trace.Clear(); Result = null;
        }

        static void Inj(Act a, bool v) => GameInput.Injected[(int)a] = v;
        static void ClearInj() { for (int i = 0; i < GameInput.Injected.Length; i++) GameInput.Injected[i] = false; }

        void Update()
        {
            if (mode == Mode.Off) return;
            if (Time.unscaledTime > endAt || (mode == Mode.Route && pts != null && wp >= pts.Count)) { Finish(); return; }
            tick++;
            if (mode == Mode.Duel) CombatStep();
            else RouteStep();
        }

        void Finish()
        {
            ClearInj();
            var p = World.Player;
            var ev = new SortedDictionary<string, int>();
            foreach (var l in World.Log) ev[l.ev] = ev.TryGetValue(l.ev, out var n) ? n + 1 : 1;
            var sb = new StringBuilder();
            sb.Append("{\"mode\":\"").Append(mode).Append("\"");
            if (p) sb.Append($",\"hp\":{p.Hp},\"dead\":{(p.Dead ? "true" : "false")},\"x\":{p.Feet.x:0.00},\"y\":{p.Feet.y:0.00}");
            if (mode == Mode.Route && pts != null) sb.Append($",\"reached\":{wp},\"of\":{pts.Count},\"trace\":\"{string.Join(" ", trace)}\"");
            sb.Append(",\"ev\":{").Append(string.Join(",", ev.Select(kv => $"\"{kv.Key}\":{kv.Value}"))).Append("}");
            sb.Append(",\"left\":[").Append(string.Join(",", World.Enemies.Where(e => e).Select(e => $"\"{e.Kind}:{e.State}:{e.Seals.Count}:{e.Knots}\""))).Append("]}");
            Result = sb.ToString();
            mode = Mode.Off;
        }

        bool Ok() => Random.value < skill;

        /// <summary>One frame of the duel bot (prototype __botStep).</summary>
        void CombatStep()
        {
            var p = World.Player;
            ClearInj();
            if (!p) return;
            if ((World.Combat && World.Combat.Exec) || GameClock.Paused) { if (GameClock.Paused && tick % 20 == 0) Inj(Act.Confirm, true); return; }
            var feet = p.Feet;
            var projs = World.Projectiles ? World.Projectiles.All : null;
            if (projs != null)
            {
                var near = projs.FirstOrDefault(pr => pr.owner == Proj.Owner.Enemy && (pr.kind == Proj.Kind.Shuriken || pr.kind == Proj.Kind.Kunai) && Mathf.Abs(pr.pos.x - feet.x) < 1.1f && Mathf.Sign(feet.x - pr.pos.x) == Mathf.Sign(pr.vel.x));
                if (near != null) { Inj(Act.Parry, tick % 3 == 0); Inj(near.vel.x > 0 ? Act.Left : Act.Right, true); return; }
                var wave = projs.FirstOrDefault(pr => pr.kind == Proj.Kind.Wave && Mathf.Abs(pr.pos.x - feet.x) < 1.7f && Mathf.Sign(feet.x - pr.pos.x) == Mathf.Sign(pr.vel.x));
                if (wave != null) { Inj(Act.Dodge, true); Inj(wave.vel.x > 0 ? Act.Right : Act.Left, true); return; }
                var spike = projs.FirstOrDefault(pr => pr.kind == Proj.Kind.Spike && Mathf.Abs(pr.pos.x - feet.x) < 0.6f && pr.warn < 0.25f && pr.warn > 0);
                if (spike != null) { Inj(Act.Dodge, true); Inj(feet.x < (World.Bounds.min + World.Bounds.max) / 2 ? Act.Right : Act.Left, true); return; }
            }
            var alive = World.Enemies.Where(e => e && e.Alive() && e.State != "enter" && Mathf.Abs(e.Feet.y - feet.y) < 1.5f).OrderBy(e => Mathf.Abs(e.Feet.x - feet.x)).ToList();
            var en = alive.FirstOrDefault();
            if (!en) { if (mode == Mode.Route) Inj(Act.Right, true); return; }
            var sealedE = alive.FirstOrDefault(o => o.State == "sealed");
            if (sealedE) { float sdx = sealedE.Feet.x - feet.x; if (Mathf.Abs(sdx) > 1.5f) Inj(sdx > 0 ? Act.Right : Act.Left, true); else if (tick % 4 < 2) Inj(Act.Execute, true); return; }
            var threat = alive.FirstOrDefault(o => (o.State == "wind" || o.State == "act") && o.Atk != null && Mathf.Abs(o.Feet.x - feet.x) < 4.2f);
            if (threat)
            {
                var a = threat.Atk; float tdx = threat.Feet.x - feet.x;
                float left = a.wind / threat.SpeedMul() - threat.St;
                if (a.leap && threat.State == "act")
                {
                    float vy = threat.Motor.Vy;
                    if (!a.red && vy < 0 && Mathf.Abs(tdx) < 1.7f) { Inj(Act.Parry, tick % 3 == 0 && Ok()); Inj(tdx > 0 ? Act.Right : Act.Left, true); }
                    else if (a.red && vy < 0 && Mathf.Abs(tdx) < 2.2f) { Inj(Act.Dodge, true); Inj(tdx > 0 ? Act.Left : Act.Right, true); }
                    return;
                }
                if (threat.State == "wind" && a.proj == EnemyProj.None && !a.leap)
                {
                    if (!a.red && left < 0.09f && left > 0 && Ok()) { Inj(Act.Parry, true); Inj(tdx > 0 ? Act.Right : Act.Left, true); return; }
                    if (a.red && left < 0.15f && Ok()) { Inj(Act.Dodge, true); Inj(tdx > 0 ? Act.Left : Act.Right, true); return; }
                }
                return;
            }
            float dx = en.Feet.x - feet.x, d = Mathf.Abs(dx);
            if (d > (en.IsBoss ? 2.1f : 1.4f)) { Inj(dx > 0 ? Act.Right : Act.Left, true); return; }
            if (en.State == "parried" && tick % 6 < 3) Inj(Act.Attack, true);
            if (en.Kind == EnemyKind.Monk && en.ShieldUp && p.Slot2 == Element.Fire && tick % 30 == 0) Inj(Act.Throw2, true);
            if (p.Hp < 45 && p.Potions > 0 && tick % 50 == 0) Inj(Act.Heal, true);
        }

        /// <summary>One frame of the route runner (prototype __runRoute).</summary>
        void RouteStep()
        {
            var p = World.Player;
            ClearInj();
            if (!p) return;
            if ((World.Combat && World.Combat.Exec) || GameClock.Paused || p.Dead) { if (GameClock.Paused && tick % 20 == 0) Inj(Act.Confirm, true); return; }
            var feet = p.Feet;
            bool foe = World.Enemies.Any(e => e && e.Alive() && e.Engaged && !e.Dormant && e.State != "enter" && Mathf.Abs(e.Feet.x - feet.x) < 6.5f && Mathf.Abs(e.Feet.y - feet.y) < 1.2f);
            var projs = World.Projectiles ? World.Projectiles.All : null;
            var shot = projs?.FirstOrDefault(pr => pr.owner == Proj.Owner.Enemy && Vector2.Distance(pr.pos, feet + new Vector2(0, 0.8f)) < 1.7f);
            if (foe) { CombatStep(); return; }
            // a throw from another tier: deflect it where we stand, then keep climbing
            if (shot != null && p.Motor.OnGround) { if (Mathf.Sign(shot.pos.x - feet.x) != p.Facing) Inj(shot.pos.x > feet.x ? Act.Right : Act.Left, true); Inj(Act.Parry, tick % 3 == 0); return; }
            var t = pts[wp];
            float dx = t.x - feet.x, dy = t.y - feet.y; // +dy = target above (Unity y up)
            if (Mathf.Abs(dx) < 0.3f && Mathf.Abs(dy) < 0.4f && p.Motor.OnGround) { // on the ground: a landing passed mid-jump is not reached (and letting go of jump there cut the jump short)
                if (t.z == 1) Inj(Act.Execute, true); trace.Add($"{wp}@{GameClock.Now:0}"); wp++; stuck = 0; best = 1e9f; since = 0; return; }
            // no progress toward this point for ~4 s: give up on it (knocked off the intended path)
            float dist = Mathf.Sqrt(dx * dx + dy * dy);
            if (dist < best - 0.2f) { best = dist; since = 0; } else if (++since > 240) { trace.Add($"skip{wp}({feet.x:0.0},{feet.y:0.0})"); wp++; best = 1e9f; since = 0; return; }
            // in the air close over the landing: let go instead of steering back and forth (it pulled the body
            // back off the end of a short plank)
            if (Mathf.Abs(dx) > (p.Motor.OnGround || dy > 0.2f ? 0.18f : 0.45f)) Inj(dx > 0 ? Act.Right : Act.Left, true);
            if (dy > 0.3f)
            {
                float dir = Mathf.Sign(dx == 0 ? 1 : dx);
                bool edge = p.Motor.OnGround && !LevelQuery.HasSupport(new Vector2(feet.x + dir * 0.34f, feet.y), false);
                bool jump = p.Motor.OnGround && (Mathf.Abs(dx) < 1.1f || edge);
                if (jump) Inj(Act.Jump, true);
                // stop at the edge instead of walking off it while lining up
                if (p.Motor.OnGround && edge && Mathf.Abs(dx) >= 1.1f && !jump) { Inj(Act.Left, false); Inj(Act.Right, false); }
            }
            if (!p.Motor.OnGround && p.Motor.Vy > 0 && dy > -0.6f) Inj(Act.Jump, true); // keep holding for full height
            if (dy < -0.6f && p.Motor.OnGround && Mathf.Abs(dx) < 0.7f) { Inj(Act.Down, true); if (tick % 3 == 0) Inj(Act.Jump, true); }
            if (Mathf.Abs(feet.x - lastX) < 0.01f && p.Motor.OnGround) stuck++; else stuck = 0;
            lastX = feet.x;
            if (stuck > 90) { trace.Add($"stuck{wp}({feet.x:0.0},{feet.y:0.0})"); stuck = 0; wp++; }
        }
    }
}
