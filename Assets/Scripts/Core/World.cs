using System.Collections.Generic;
using UnityEngine;
using Game.Combat;
using Game.Enemies;
using Game.Player;

namespace Game.Core
{
    public enum Element { Basic, Fire, Bind, Wind, Shadow }

    /// <summary>A projectile in flight (spec 2-4). Units are world units and u/s, +y up.</summary>
    public class Proj
    {
        public enum Kind { Talisman, Shuriken, Kunai, Wave, Spike, Windcut }
        public enum Owner { Player, Enemy }
        public Vector2 pos, vel;
        public float life = 1f;
        public Owner owner = Owner.Enemy;
        public Kind kind = Kind.Shuriken;
        public Element el = Element.Basic;
        public int dmg;
        public bool red;
        public Enemy from;
        public readonly HashSet<object> hit = new();
        public float spin;
        /// <summary>Spike warning time before it rises (seconds).</summary>
        public float warn;
        public float w = 0.22f, h = 0.22f;
        /// <summary>Ground line (world y, units) that waves run along and spikes rise from (prototype gy).</summary>
        public float gy;
    }

    /// <summary>Inclusive horizontal range in world units.</summary>
    [System.Serializable]
    public struct Range1
    {
        public float min, max;
        public Range1(float min, float max) { this.min = min; this.max = max; }
        public bool Contains(float x) => x >= min && x <= max;
        public Vector2 AsVector => new(min, max);
    }

    /// <summary>
    /// The services every combat system shares (spec 2-4), in one place. Scene systems
    /// register themselves on Awake. Player, enemies and combat code talk to each other
    /// through here, the way the prototype's World object worked.
    /// </summary>
    public static class World
    {
        public static PlayerController Player;
        public static readonly List<Enemy> Enemies = new();
        /// <summary>World-space effects behind actors (sparks, ink) and in front (stars, rings).</summary>
        public static FxSystem Fx, FxTop;
        public static ProjectileSystem Projectiles;
        public static CombatDirector Combat;
        public static CameraRig Camera;
        /// <summary>World-space meters drawn each frame (enemy talisman gauges, execute prompt).</summary>
        public static ShapeBatch WorldUi;

        /// <summary>Current horizontal play bounds (a locked arena, otherwise the level).</summary>
        public static Range1 Bounds = new(-1000, 1000);
        /// <summary>Whole level horizontal bounds.</summary>
        public static Range1 LevelBounds = new(-1000, 1000);
        /// <summary>Bottom of the level; falling below it is a pit.</summary>
        public static float LevelBottom = -50f;

        /// <summary>Rim-light colour of the current theme (time of day).</summary>
        public static Color Rim = new(1f, 0.82f, 0.48f);

        /// <summary>Equipped seal ids (passives), e.g. "perfectTwo".</summary>
        public static readonly HashSet<string> Passives = new();

        public static float Now => GameClock.Now;
        public static float Real => GameClock.Real;

        public static void HitStop(float seconds) => GameClock.HitStop(seconds);

        /// <summary>Camera shake. <paramref name="amount"/> in units. Larger calls win.</summary>
        public static void Shake(float amount, float seconds) { if (Camera) Camera.Shake(amount, seconds); }

        public static float CamCenterX => Camera ? Camera.transform.position.x : 0f;

        // ---- attack tokens: at most two enemies attack at once; the boss always may
        public static int MaxTokens = 2;
        static readonly HashSet<Enemy> tokens = new();

        public static bool RequestToken(Enemy e)
        {
            if (e.IsBoss) { e.hasToken = true; return true; }
            if (tokens.Count >= MaxTokens) return false;
            tokens.Add(e); e.hasToken = true; return true;
        }

        public static void ReleaseToken(Enemy e) { tokens.Remove(e); e.hasToken = false; }

        public static void SpawnProj(Proj p) { if (Projectiles) Projectiles.Spawn(p); }

        /// <summary>Start an execution on the nearest sealed enemy in range. False if none.</summary>
        public static bool TryExecute() => Combat && Combat.TryExecute();

        /// <summary>Kill an enemy outright, splitting its silhouette along <paramref name="angle"/> (radians).</summary>
        public static void KillEnemy(Enemy e, float angle) { if (Combat) Combat.KillEnemy(e, angle); }

        // ---- telemetry (spec 2-4): a short rolling log used for tuning and by test bots
        public struct LogEntry { public float t; public string ev; public string data; }
        public static readonly List<LogEntry> Log = new();
        public static event System.Action<string, string> OnTelemetry;

        public static void Telemetry(string ev, string data = null)
        {
            Log.Add(new LogEntry { t = GameClock.Now, ev = ev, data = data });
            if (Log.Count > 400) Log.RemoveAt(0);
            OnTelemetry?.Invoke(ev, data);
        }

        /// <summary>Clear per-scene state. Called by the scene's bootstrap before anything spawns.</summary>
        public static void Reset()
        {
            Player = null; Enemies.Clear(); tokens.Clear(); Passives.Clear(); Log.Clear();
            Fx = FxTop = null; Projectiles = null; Combat = null; Camera = null; WorldUi = null;
            Bounds = LevelBounds = new Range1(-1000, 1000);
            LevelBottom = -50f;
            DashLocked = false;
        }

        /// <summary>The player cannot dash yet (GameMap before the giant tree). Off in every other scene.</summary>
        public static bool DashLocked;
    }
}
