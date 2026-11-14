using UnityEngine;
using Game.Core;
using Game.Enemies;

namespace Game.FinalBoss
{
    /// <summary>
    /// Puts the final boss (묵령) into any scene that already has the usual combat systems
    /// (GameLoop, CombatDirector, Player). The body is an ordinary <see cref="Enemy"/> of kind Boss
    /// built from Resources/FinalBoss/FinalBoss (so sealing, knots, execution, the boss bar and the
    /// poise counter all work as for the old boss); <see cref="FinalBossBrain"/> adds its own patterns.
    ///
    /// Stage use: call <c>FinalBossSpawner.Spawn(x, floorY)</c> from a stage script (an arena trigger,
    /// a cutscene end), or drop a <see cref="FinalBossSpawnPoint"/> in the scene.
    /// </summary>
    public static class FinalBossSpawner
    {
        public const string DefinitionPath = "FinalBoss/FinalBoss";
        public const string DisplayName = "먹그림자 묵령";
        /// <summary>Knots to cut (executions). The old boss has 3; two keep the fight around a minute.</summary>
        public const int Knots = 2;
        /// <summary>Camera view scale while the boss stands (1 = normal view; 1.225 shows 22.5% more each way).</summary>
        public const float CameraView = 1.1f;

        public static EnemyDefinition Definition()
        {
            var d = Resources.Load<EnemyDefinition>(DefinitionPath);
            if (!d) Debug.LogError($"Resources/{DefinitionPath} not found: run Tools/Game/Final Boss/Build Assets.");
            return d;
        }

        /// <summary>
        /// Spawn at <paramref name="x"/>. <paramref name="floorY"/> = feet height (default: the floor below,
        /// searched from the player's height). <paramref name="intro"/> plays the rising-from-ink entrance.
        /// </summary>
        public static FinalBossBrain Spawn(float x, float? floorY = null, bool intro = true)
        {
            var def = Definition();
            if (!def) return null;
            var pl = World.Player;
            float py = pl ? pl.Feet.y : 0f;
            float y = floorY ?? LevelQuery.FloorBelow(new Vector2(x, py + 2f)) ?? py;
            var e = EnemyFactory.Build(def, new Vector2(x, y));
            e.name = "FinalBoss";
            e.Knots = Knots;
            e.Pinned = true;
            e.Facing = pl && pl.Feet.x > x ? 1 : -1;
            e.Set("idle");
            var brain = e.gameObject.AddComponent<FinalBossBrain>();
            brain.Begin(intro);
            return brain;
        }
    }
}
