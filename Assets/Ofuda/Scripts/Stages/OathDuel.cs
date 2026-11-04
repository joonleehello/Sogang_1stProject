using UnityEngine;
using Ofuda.Enemies;

namespace Ofuda.Stages
{
    public enum OathState { Wait, Fight, Won }

    /// <summary>
    /// Oath duel (spec 4-8): an elite waits dormant at <see cref="foeSpot"/>. Inside the trigger box,
    /// F accepts: the bounds lock to min..max for a one-on-one. Winning drops the reward seal and
    /// gives <see cref="souls"/>. Dying mid-duel puts a fresh elite back.
    /// </summary>
    public class OathDuel : StageBox
    {
        public EnemyKind kind = EnemyKind.Swordsman;
        [Tooltip("Where the elite stands (feet). Defaults to this object.")]
        public Transform foeSpot;
        [Tooltip("Locked bounds, world x.")]
        public float min, max;
        [Tooltip("Seal id dropped on a win.")]
        public string reward = "thirdCut";
        public int souls = 150;
        public string foeName = "붉은 매듭의 검객";

        [System.NonSerialized] public OathState state;
        [System.NonSerialized] public Enemy enemy;

        public Vector2 FoePos => foeSpot ? (Vector2)foeSpot.position : (Vector2)transform.position;

        protected override Color GizmoColor => new(0.85f, 0.14f, 0.23f, 0.8f);

        protected override void OnDrawGizmos()
        {
            base.OnDrawGizmos();
            var c = new Color(0.85f, 0.14f, 0.23f, 0.9f);
            var f = FoePos;
            StageGizmos.Wall(min, f.y, c);
            StageGizmos.Wall(max, f.y, c);
            Gizmos.color = c;
            Gizmos.DrawWireCube(f + new Vector2(0, 0.7f), new Vector2(0.5f, 1.4f));
            StageGizmos.Label(f + new Vector2(-0.3f, 1.7f), "oath " + kind);
        }
    }
}
