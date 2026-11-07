using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// One player swing (spec 3-3, prototype PATK/PAIR/PLUNGE). Times are seconds, the reach box
    /// is in units for a character facing right, measured from the feet (+y up).
    /// Frame ranges are sprite frame indices for windup, active and recovery.
    /// </summary>
    [System.Serializable]
    public class PlayerAttack
    {
        [Tooltip("Label for the Inspector and telemetry.")]
        public string name;
        [Tooltip("Sprite animation (atk1 / atk2 / atk3).")]
        public string anim = "atk1";
        public float wind, act, rec;
        [Tooltip("Seconds after the active window ends before jump / next swing / throw may cancel.")]
        public float cancel;
        [Tooltip("Hit box from the feet, facing right: x0, x1 (forward), y0, y1 (up).")]
        public Vector4 reach;
        [Tooltip("Forward slide given once at the swing (u/s). Skipped when the step-in assist fired.")]
        public float lunge;
        public bool heavy, plunge;
        [Tooltip("Sprite frames: windup, active, recovery (from, to).")]
        public Vector2Int wf, af, rf;

        public PlayerAttack() { }

        public PlayerAttack(string name, string anim, float wind, float act, float rec, float cancel, Vector4 reach, float lunge,
            Vector2Int wf, Vector2Int af, Vector2Int rf, bool heavy = false, bool plunge = false)
        {
            this.name = name; this.anim = anim; this.wind = wind; this.act = act; this.rec = rec; this.cancel = cancel;
            this.reach = reach; this.lunge = lunge; this.wf = wf; this.af = af; this.rf = rf; this.heavy = heavy; this.plunge = plunge;
        }
    }
}
