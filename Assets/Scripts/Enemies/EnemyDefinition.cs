using System.Collections.Generic;
using UnityEngine;
using Game.Core;

namespace Game.Enemies
{
    /// <summary>
    /// One enemy type (prototype KINDS entry, spec 4-6) in units. Lives at Resources/Enemies/&lt;Kind&gt;;
    /// Tools/Game/Build Enemy Definitions writes the prototype numbers (<see cref="EnemyTable"/>).
    /// Edit in the Inspector; new attacks are new rows in <see cref="attacks"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Enemy Definition")]
    public class EnemyDefinition : ScriptableObject
    {
        public EnemyKind kind;

        [Header("Look")]
        public CharacterSheet sheet;
        [Tooltip("Sheet name under Characters/ (ninja, assassin, knight, brute).")]
        public string sheetName;
        [Tooltip("In-game height in units. Body box is 30% × 80% of it, hurt box 40% × 95%.")]
        public float height = 1.4f;
        public int idleFps = 7;
        [Tooltip("Animation and last frame of the kneel while sealed.")]
        public string kneelAnim = "death";
        public int kneelFrame = 2;

        [Header("Body")]
        public int hp = 90;
        [Tooltip("Run speed (u/s).")]
        public float speed = 1.7f;
        [Tooltip("Talismans needed to seal, per boss phase (last entry repeats). Elite +1.")]
        public List<int> req = new() { 3 };
        [Tooltip("Preferred distance to the player (units).")]
        public float pref = 1.2f;
        [Tooltip("Seconds between attacks: random in [x, y].")]
        public Vector2 cooldown = new(0.5f, 1.3f);
        public float parriedTime = 0.55f;
        [Tooltip("Multiplies every push the enemy takes.")]
        public float knockResist = 1f;
        [Tooltip("Frontal shield that turns blades and talismans (fire burns it).")]
        public bool shield;
        [Tooltip("Never flinches except when parried (boss).")]
        public bool armorAll;
        [Tooltip("Souls given on death (elites give none).")]
        public int souls = 30;

        [Header("AI")]
        [Tooltip("Wake-up distance to the player (units, vertical gap × 1.4).")]
        public float engageRange = 6.2f;
        [Tooltip("Back away when the player is closer than this (0 = never).")]
        public float retreatRange;
        [Tooltip("Sometimes steps out of the player's windup.")]
        public bool evades = true;
        [Min(0)] public float reactionDelay = 0.1f;
        [Min(0)] public float eliteReactionDelay = 0.07f;
        [Range(0, 1)] public float repeatWeight = 0.35f;
        [Min(0)] public float attackSpacing = 0.18f;

        public List<EnemyAttack> attacks = new();

        public EnemyAttack Find(string id)
        {
            foreach (var a in attacks) if (a.id == id) return a;
            return null;
        }
    }
}
