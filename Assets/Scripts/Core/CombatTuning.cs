using UnityEngine;

namespace Game.Core
{
    /// <summary>
    /// Shared combat rules used by both the player and enemies (Resources/CombatTuning).
    /// Seal rules are spec 4-2, hitstop values spec 3-9. Edit in the Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Combat Tuning")]
    public class CombatTuning : ScriptableObject
    {
        [Header("Talismans and sealing (spec 4-2)")]
        [Tooltip("Blade hits that make one whole talisman.")]
        public int hitsPerSeal = 3;
        [Tooltip("Seconds without a new talisman before the oldest one starts to burn.")]
        public float decayDelay = 2.6f;
        public float burnInterval = 0.7f;
        [Tooltip("Seconds an enemy stays kneeling once sealed.")]
        public float sealedTime = 2.2f;
        [Tooltip("How close (units) the player must be to execute.")]
        public float executeRange = 1.9f;
        public int executeHeal = 8;

        [Header("Hitstop seconds (spec 3-9)")]
        public float hitstopHit = 0.045f;
        public float hitstopParry = 0.09f;
        public float hitstopHurt = 0.08f;
        public float hitstopBlock = 0.04f;

        [Header("Look")]
        [Tooltip("Playback speed of every looping animation (idle, run) for the player and enemies. Looks only: attack, dodge and hurt frames follow their own timings, so balance does not change.")]
        public float animSpeed = 1.15f;

        static CombatTuning instance;
        /// <summary>The asset in Resources, or defaults if it has not been created yet.</summary>
        public static CombatTuning I
        {
            get
            {
                if (instance) return instance;
                instance = Resources.Load<CombatTuning>("CombatTuning");
                if (!instance) instance = CreateInstance<CombatTuning>();
                return instance;
            }
        }
    }
}
