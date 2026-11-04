using UnityEngine;
using Ofuda.Enemies;

namespace Ofuda.Stages
{
    /// <summary>
    /// An enemy placed in the level outside any arena (prototype foes). Spawned standing at this
    /// spot at scene start, not engaged: it wakes when the player comes near and keeps to the level
    /// bounds. It is not respawned after death.
    /// </summary>
    public class PlacedEnemy : MonoBehaviour
    {
        public EnemyKind kind = EnemyKind.Swordsman;
        [Tooltip("Initial facing: 1 right, -1 left.")]
        public int facing = -1;

        [System.NonSerialized] public Enemy spawned;

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.4f, 0.4f, 0.9f);
            Gizmos.DrawWireCube(transform.position + new Vector3(0, 0.7f), new Vector3(0.5f, 1.4f));
            Gizmos.DrawLine(transform.position + new Vector3(0, 1.2f), transform.position + new Vector3(facing * 0.45f, 1.2f));
            StageGizmos.Label(transform.position + new Vector3(-0.3f, 1.7f), kind.ToString());
        }
    }
}
