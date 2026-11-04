using System.Collections.Generic;
using UnityEngine;
using Ofuda.Enemies;

namespace Ofuda.Stages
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
        [Tooltip("Finishing this arena opens the stage's exit gate.")]
        public bool opensGate;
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
