using System.Collections.Generic;
using UnityEngine;

namespace Ofuda.Core
{
    /// <summary>Something the game loop steps with game time, in a fixed order (spec 2-1).</summary>
    public interface IGameTick
    {
        int TickOrder { get; }
        void GameTick(float dt);
    }

    /// <summary>Something that runs every frame on real time, even in hitstop, pause and cinematics.</summary>
    public interface IRealTick
    {
        int TickOrder { get; }
        void RealTick(float realDt);
    }

    /// <summary>Order values used by <see cref="IGameTick"/>. Physics is stepped at <see cref="Physics"/>.</summary>
    public static class TickOrder
    {
        public const int Stage = 50;        // arenas, waves, pickups (reads last frame's state)
        public const int Player = 100;      // player state machine sets its velocity
        public const int Enemies = 200;     // enemy AI sets velocities
        public const int Physics = 250;     // Physics2D.Simulate (done by the loop itself)
        public const int Motors = 260;      // ground checks and landing after the step
        public const int Projectiles = 300;
        public const int Resolve = 400;     // blades against hurt boxes
        public const int Cleanup = 500;
        public const int Draw = 800;        // real-time ticks: actors set sprite frames
        public const int Camera = 900;      // real-time ticks: camera, HUD
    }

    /// <summary>
    /// One per scene. Advances <see cref="GameClock"/>, reads input, calls every registered tick
    /// in order and steps 2D physics with game time (Physics2D.simulationMode is Script), so
    /// hitstop and slow motion stop or slow physics too.
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class GameLoop : MonoBehaviour
    {
        public static GameLoop Instance { get; private set; }

        [Tooltip("Largest physics step in seconds. One step per frame matches the prototype's integration (velocity, then position); frames longer than this are split.")]
        public float maxPhysicsStep = 1f / 30f;

        static readonly List<IGameTick> ticks = new();
        static readonly List<IRealTick> realTicks = new();
        static bool dirty;

        public static void Register(IGameTick t) { if (!ticks.Contains(t)) { ticks.Add(t); dirty = true; } }
        public static void Unregister(IGameTick t) { ticks.Remove(t); }
        public static void Register(IRealTick t) { if (!realTicks.Contains(t)) { realTicks.Add(t); dirty = true; } }
        public static void Unregister(IRealTick t) { realTicks.Remove(t); }

        void Awake()
        {
            Instance = this;
            // runs before every other Awake (execution order -1000), so systems register into a clean World
            World.Reset();
            GameClock.Reset();
            GameInput.ClearPresses();
            Physics2D.simulationMode = SimulationMode2D.Script;
        }

        void Start() => RebuildTerrainColliders();

        /// <summary>
        /// With Physics2D.simulationMode = Script, Unity skips the step that turns painted tiles into
        /// collider shapes, so do it here. Call again after painting or erasing tiles at runtime.
        /// </summary>
        public static void RebuildTerrainColliders()
        {
            // toggling forces a full rebuild of the tile shapes; only then can the composite merge them
            foreach (var tc in FindObjectsByType<UnityEngine.Tilemaps.TilemapCollider2D>(FindObjectsSortMode.None)) { tc.enabled = false; tc.enabled = true; tc.ProcessTilemapChanges(); }
            foreach (var cc in FindObjectsByType<CompositeCollider2D>(FindObjectsSortMode.None)) cc.GenerateGeometry();
            Physics2D.SyncTransforms();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            if (dirty)
            {
                ticks.Sort((a, b) => a.TickOrder.CompareTo(b.TickOrder));
                realTicks.Sort((a, b) => a.TickOrder.CompareTo(b.TickOrder));
                dirty = false;
            }
            // Time.captureDeltaTime > 0 (recording, frame-stepped tests) fixes every frame to that length
            GameClock.Advance(Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime);
            GameInput.Update(GameClock.Now);
            float dt = GameClock.Dt;
            if (dt > 0f)
            {
                bool stepped = false;
                // copy: ticks may spawn or destroy things that register or unregister
                var list = ListPool.Get(ticks);
                foreach (var t in list)
                {
                    if (!stepped && t.TickOrder >= TickOrder.Physics) { StepPhysics(dt); stepped = true; }
                    if (t is Object o && !o) continue;
                    t.GameTick(dt);
                }
                if (!stepped) StepPhysics(dt);
                ListPool.Release(list);
            }
            var rl = new List<IRealTick>(realTicks);
            foreach (var t in rl) { if (t is Object o && !o) continue; t.RealTick(GameClock.RealDt); }
        }

        void StepPhysics(float dt)
        {
            int n = Mathf.Max(1, Mathf.CeilToInt(dt / maxPhysicsStep));
            float s = dt / n;
            for (int i = 0; i < n; i++) Physics2D.Simulate(s);
        }

        static class ListPool
        {
            static readonly Stack<List<IGameTick>> pool = new();
            public static List<IGameTick> Get(List<IGameTick> src) { var l = pool.Count > 0 ? pool.Pop() : new List<IGameTick>(); l.Clear(); l.AddRange(src); return l; }
            public static void Release(List<IGameTick> l) { l.Clear(); pool.Push(l); }
        }
    }
}
