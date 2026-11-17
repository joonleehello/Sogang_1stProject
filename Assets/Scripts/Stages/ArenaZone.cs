using System.Collections.Generic;
using UnityEngine;
using Game.Enemies;

namespace Game.Stages
{
    /// <summary>One wave: the kinds spawned together.</summary>
    [System.Serializable]
    public class Wave
    {
        public List<EnemyKind> kinds = new();
    }

    /// <summary>
    /// Locked combat zone (spec 4-8, prototype Arena). Touching the trigger box locks the play
    /// bounds to min..max, spawns the waves one after the other on the floor height, and unlocks
    /// when every spawned enemy is gone. A boss arena spawns the boss instead of waves.
    /// </summary>
    public class ArenaZone : StageBox
    {
        public string id = "A";
        [Tooltip("Locked bounds, world x.")]
        public float min, max;
        [Tooltip("Floor height enemies spawn on, world y.")]
        public float floor;
        public List<Wave> waves = new();
        [Tooltip("Spawns the boss (안개 장수 오보로) instead of waves; killing it ends the run.")]
        public bool boss;
        [Tooltip("Boss arena only: killing the boss ends the run (the final boss). Off for a mid boss: the arena then finishes like any other.")]
        public bool endsRun = true;
        [Tooltip("Finishing this arena opens the stage's exit gate.")]
        public bool opensGate;
        [Tooltip("Blocks switched on once the arena is cleared (the platforms that appear after the mid boss).")]
        public List<SwitchBlock> switchOnDone = new();
        [Tooltip("Blocks switched off when the arena is cleared (a wall that opens).")]
        public List<SwitchBlock> switchOffDone = new();
        [Tooltip("Boss arena: spawn the final boss 묵령 (FinalBossSpawner) instead of the old boss.")]
        public bool finalBoss;
        [Tooltip("Mid boss (a boss arena that does not end the run): knots to cut, i.e. executions to beat it.")]
        public int midBossKnots = 2;
        [Tooltip("Hidden pickups that appear once the arena is cleared.")]
        public List<Pickup> revealOnDone = new();

        [System.NonSerialized] public bool done;

        protected override Color GizmoColor => new(1f, 0.6f, 0.1f, 0.8f);

        protected override void OnDrawGizmos()
        {
            base.OnDrawGizmos();
            var c = new Color(0.85f, 0.14f, 0.23f, 0.9f);
            StageGizmos.Wall(min, floor, c);
            StageGizmos.Wall(max, floor, c);
            Gizmos.color = new Color(c.r, c.g, c.b, 0.35f);
            Gizmos.DrawLine(new Vector3(min, floor), new Vector3(max, floor));
        }
    }
}
