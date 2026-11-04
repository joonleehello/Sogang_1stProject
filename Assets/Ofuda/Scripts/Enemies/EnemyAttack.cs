using UnityEngine;

namespace Ofuda.Enemies
{
    /// <summary>Projectile an attack fires (prototype EAtk.proj).</summary>
    public enum EnemyProj { None, Shuriken, Kunai3, Wave, Spikes }

    /// <summary>
    /// One enemy attack (prototype EAtk, spec 4-1), in units. Times are seconds at phase 0;
    /// the boss divides wind and rec by its speed multiplier. Frame ranges are inclusive.
    /// </summary>
    [System.Serializable]
    public class EnemyAttack
    {
        public string id;
        [Tooltip("Unparryable red attack.")]
        public bool red;
        public float wind, act, rec;
        [Tooltip("Hit box facing right, from the feet: x0, x1, y0, y1 (units, +y up).")]
        public Vector4 reach;
        public int dmg;
        [Tooltip("Forward slide given once when the blade comes out (u/s). Also stretches the box by lunge × 0.08.")]
        public float lunge;
        public string anim = "atk1";
        [Tooltip("Frames for windup, active and recovery.")]
        public Vector2Int wf, af, rf;
        [Tooltip("Distance range (units) in which the attack can be picked. Thrown: straight-line distance.")]
        public Vector2 range;
        [Tooltip("Pick weight. 0 = only reached through a chain.")]
        public float weight = 1;
        [Tooltip("Lowest boss phase (0-based) that uses it.")]
        public int minPhase;
        [Tooltip("Attack id that may follow, and its chance (+0.2 per boss phase).")]
        public string chain;
        public float chainP;
        public EnemyProj proj;
        [Tooltip("Jump at the player; active from just before the apex until landing.")]
        public bool leap;
        [Tooltip("Hide the white slash layer (throws).")]
        public bool noFx;

        /// <summary>Shuriken and kunai: aimed across floors, no blade box.</summary>
        public bool Thrown => proj == EnemyProj.Shuriken || proj == EnemyProj.Kunai3;

        public EnemyAttack Clone() => (EnemyAttack)MemberwiseClone();
    }
}
