using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using Game.Core;

namespace Game.Stages.Remix.Dev
{
    /// <summary>
    /// Dev-only helper for the stage 2/3 remix checks (driven from the Unity MCP): measures the
    /// player's real jump envelope on flat ground by injecting input, and logs hp loss while the
    /// shared TestBot runs a route. Not placed in any scene; created on demand in play mode.
    /// </summary>
    public class RemixProbe : MonoBehaviour
    {
        public static string Result;
        public static readonly List<string> Hits = new();
        static RemixProbe inst;

        static RemixProbe Ensure()
        {
            if (inst) return inst;
            return inst = new GameObject("[RemixProbe]").AddComponent<RemixProbe>();
        }

        /// <summary>Jump trials from <paramref name="feet"/> (flat ground to the right): walk, sprint, walk+air dash, sprint+air dash.</summary>
        public static void MeasureJumps(Vector2 feet) { Result = null; Ensure().StartCoroutine(inst.Jumps(feet)); }

        /// <summary>Record every hp drop (with position) until <see cref="StopWatch"/>.</summary>
        public static void WatchHp() { Hits.Clear(); Ensure().watching = true; inst.lastHp = World.Player ? World.Player.Hp : 0; }
        public static void StopWatch() { if (inst) inst.watching = false; }

        /// <summary>
        /// Jump checks: each (from x, from y, to x, to y) in tiles (y down). The player is put on
        /// the first footing, jumps with a full press and steers toward the target x (no dash, no
        /// sprint), and the landing height is compared with the target's. Lines read "ok"/"MISS".
        /// </summary>
        public static void JumpChecks(List<Vector4> checks) { Result = null; Ensure().StartCoroutine(inst.Checks(checks)); }

        IEnumerator Checks(List<Vector4> checks)
        {
            var sb = new StringBuilder();
            int ok = 0;
            foreach (var c in checks)
            {
                var p = World.Player;
                Clear();
                p.Motor.Teleport(new Vector2(c.x * StageInfo.Tile, -c.y * StageInfo.Tile), true);
                yield return new WaitForSeconds(0.5f);
                float targetX = c.z * StageInfo.Tile;
                int sgn = c.z > c.x ? 1 : -1;
                int dir = sgn > 0 ? (int)Act.Right : (int)Act.Left;
                GameInput.Injected[dir] = true; GameInput.Injected[(int)Act.Jump] = true;
                bool left = false;
                for (int k = 0; k < 400; k++)
                {
                    yield return null;
                    if (!p.Motor.OnGround) left = true;
                    else if (left) break;
                    GameInput.Injected[dir] = Mathf.Sign(targetX - p.Feet.x) == sgn && Mathf.Abs(targetX - p.Feet.x) > 0.1f;
                    if (left && p.Motor.Vy < 0 && p.Feet.y < -c.w * StageInfo.Tile + 0.5f) GameInput.Injected[(int)Act.Jump] = false;
                }
                // stop on the new footing before reading it
                GameInput.Injected[dir] = false;
                yield return new WaitForSeconds(0.15f);
                Clear();
                float ty = -p.Feet.y / StageInfo.Tile, tx = p.Feet.x / StageInfo.Tile;
                bool good = Mathf.Abs(ty - c.w) < 0.3f;
                if (good) ok++;
                sb.AppendLine($"{(good ? "ok  " : "MISS")} from ({c.x},{c.y}) dir {c.z:+0;-0} -> landed ({tx:0.0},{ty:0.0}) want y {c.w}");
            }
            Result = $"{ok}/{checks.Count} ok\n" + sb;
        }

        bool watching;
        int lastHp;

        void Update()
        {
            if (!watching) return;
            var p = World.Player;
            if (!p) return;
            if (p.Hp < lastHp) Hits.Add($"-{lastHp - p.Hp}@({p.Feet.x:0.0},{p.Feet.y:0.0})t{GameClock.Now:0}");
            lastHp = p.Hp;
        }

        static void Clear() { for (int i = 0; i < GameInput.Injected.Length; i++) GameInput.Injected[i] = false; }

        IEnumerator Jumps(Vector2 feet)
        {
            var sb = new StringBuilder();
            foreach (var (sprint, dash) in new[] { (false, false), (true, false), (false, true), (true, true) })
            {
                var p = World.Player;
                Clear();
                p.Motor.Teleport(feet, true);
                yield return new WaitForSeconds(1.4f); // dash charges refill
                GameInput.Injected[(int)Act.Right] = true;
                yield return new WaitForSeconds(sprint ? 1.4f : 0.25f);
                float x0 = p.Feet.x, y0 = p.Feet.y, top = y0, vx0 = p.Motor.Vx, air = 0;
                GameInput.Injected[(int)Act.Jump] = true;
                bool left = false, dashed = false;
                for (int k = 0; k < 600; k++)
                {
                    yield return null;
                    top = Mathf.Max(top, p.Feet.y);
                    if (!p.Motor.OnGround) { left = true; air += Time.deltaTime; }
                    GameInput.Injected[(int)Act.Dodge] = dash && !dashed && left && p.Motor.Vy < 0.3f;
                    if (GameInput.Injected[(int)Act.Dodge]) dashed = true;
                    if (left && p.Motor.OnGround) break;
                }
                Clear();
                sb.AppendLine($"sprint={sprint} dash={dash} vx0={vx0:0.00} rise={top - y0:0.00}u dx={p.Feet.x - x0:0.00}u air={air:0.00}s");
            }
            // tap jump (released at once) for the minimum hop
            {
                var p = World.Player;
                Clear(); p.Motor.Teleport(feet, true);
                yield return new WaitForSeconds(0.6f);
                float y0 = p.Feet.y, top = y0;
                GameInput.Injected[(int)Act.Jump] = true;
                yield return null; yield return null;
                GameInput.Injected[(int)Act.Jump] = false;
                for (int k = 0; k < 200; k++) { yield return null; top = Mathf.Max(top, p.Feet.y); if (k > 5 && p.Motor.OnGround) break; }
                sb.AppendLine($"tap rise={top - y0:0.00}u");
            }
            Result = sb.ToString();
        }
    }
}
