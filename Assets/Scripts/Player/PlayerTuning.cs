using UnityEngine;

namespace Game.Player
{
    /// <summary>
    /// Every player number (spec chapter 3, prototype PLAYER) in units, u/s and seconds, plus the
    /// attack table. Lives at Resources/PlayerTuning; edit in the Inspector.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Player Tuning")]
    public class PlayerTuning : ScriptableObject
    {
        [Header("Body (spec 3-1)")]
        public int maxHp = 100;
        [Tooltip("Sprite height in units.")]
        public float height = 1.32f;
        [Tooltip("Hurt box width as a fraction of the height (0.3 -> 0.40u, the drawn torso and arms). Height is 95%.")]
        public float hurtWidth = 0.3f;

        [Header("Run")]
        public float runSpeed = 3.4f;
        public float accelGround = 42f;
        public float accelAir = 26f;
        [Tooltip("Holding one direction on the ground this long (seconds) starts the sprint.")]
        public float sprintDelay = 0.5f;
        [Tooltip("Sprint speed (u/s). Run speed climbs to it at sprintAccel.")]
        public float sprintSpeed = 5f;
        [Tooltip("Acceleration from run speed up to sprint speed (u/s per second).")]
        public float sprintAccel = 9f;
        [Tooltip("Below this |vx| the idle animation plays instead of run.")]
        public float runAnimMin = 0.4f;
        [Tooltip("Air attack keeps this share of run control.")]
        public float airAttackControl = 0.6f;
        [Tooltip("Move speed share while guarding.")]
        public float guardMove = 0.25f;

        [Header("Jump")]
        public float jumpVel = 9.6f;
        [Tooltip("Vertical speed multiplier when jump is released while rising.")]
        public float jumpCut = 0.45f;
        public float coyote = 0.1f;
        public float jumpBuffer = 0.12f;
        [Tooltip("Down + jump: seconds the one-way platforms are ignored.")]
        public float dropTime = 0.28f;
        [Tooltip("Down + jump: downward speed (u/s).")]
        public float dropSpeed = 0.6f;

        [Header("Apex hang and fall")]
        [Tooltip("Gravity multiplier near the apex while jump is held.")]
        public float apexGravity = 0.55f;
        [Tooltip("Apex hang applies while |vy| is below this (u/s).")]
        public float apexSpeed = 1.7f;
        [Tooltip("Gravity multiplier while falling.")]
        public float fallGravity = 1.12f;
        [Tooltip("Landing faster than this (u/s) is a hard landing.")]
        public float hardLanding = 12.5f;
        [Tooltip("Seconds the takeoff frame (jump 0) shows.")]
        public float jumpLeadTime = 0.08f;
        [Tooltip("Rising faster than this (u/s) shows jump 1 (legs hang); slower shows jump 2 (knee up), held through the apex and descent.")]
        public float jumpRiseSpeed = 4f;

        [Tooltip("The legs reach down (jump 3) when the floor is this many seconds of fall away.")]
        public float landReachTime = 0.1f;
        [Tooltip("Seconds of the impact crouch (jump 4) after a jump touches down.")]
        public float landCrouchTime = 0.07f;
        [Tooltip("Seconds of standing up (jump 5) after the crouch, before idle (running cuts the landing short).")]
        public float landRiseTime = 0.07f;
        [Tooltip("A jump switches to the fall loop once the feet sink this far (units) below where the jump started.")]
        public float fallBelowJump = 0.5f;
        [Tooltip("Fall loop frames per second (times CombatTuning.animSpeed).")]
        public float fallFps = 10f;

        [Header("Dodge (spec 3-2)")]
        public float dodgeSpeed = 13f;
        public float dodgeTime = 0.2f;
        public float dodgeIframes = 0.26f;
        [Tooltip("Shortest gap between two dashes (seconds).")]
        public float dodgeCooldown = 0.42f;
        [Tooltip("Dash charges when full. A dash spends one.")]
        public int dashCharges = 2;
        [Tooltip("Seconds to refill one dash charge (one at a time).")]
        public float dashRecharge = 1.2f;
        [Tooltip("Cooldown and recharge multiplier with the 'swift' seal.")]
        public float swiftCooldown = 0.6f;
        [Tooltip("Horizontal speed kept when the dodge ends.")]
        public float dodgeExitKeep = 0.35f;

        [Header("Parry and guard (spec 3-4)")]
        public float parryWindow = 0.15f;
        [Tooltip("Pressing again this soon after a failed parry halves the window.")]
        public float parrySpamWindow = 0.3f;
        [Tooltip("Parry pose length on a miss; then free, or guard if held.")]
        public float parryMissTime = 0.24f;
        [Tooltip("Follow-up window after a successful parry.")]
        public float parryFollowTime = 0.26f;
        [Tooltip("Window multiplier with 'wideParryLowHp' below the hp fraction.")]
        public float wideParryMul = 1.5f;
        public float wideParryHpFrac = 0.4f;
        [Tooltip("Share of damage taken through a guard (Combat reads this).")]
        public float guardChip = 0.2f;

        [Header("Hurt (spec 3-5)")]
        public float hurtIframes = 0.7f;
        public float hurtStun = 0.32f;
        [Tooltip("Knockback away from the attacker (u/s).")]
        public float hurtKnockback = 3.8f;
        [Tooltip("Upward pop when hit (u/s).")]
        public float hurtPop = 2.6f;
        [Tooltip("The 18-frame death (the body crumbles to ink) plays over this; the stage respawns at 1.6 s.")]
        public float deathTime = 1.2f;

        [Header("Heal (spec 3-8)")]
        public int potions = 2;
        public int healAmount = 35;
        public float healTime = 0.75f;

        [Header("Throw (spec 3-6)")]
        public int ammo = 3;
        public float throwSpeed = 9.2f;
        public float throwSpeedWind = 10.5f;
        public float throwLift = 0.4f;
        public float throwLife = 0.9f;
        [Tooltip("Spawn this far in front of the chest.")]
        public float throwOffset = 0.3f;
        public float throwRelease = 0.08f;
        public float throwCancel = 0.22f;
        public float throwTime = 0.3f;

        [Header("Attack (spec 3-3)")]
        public float attackBuffer = 0.16f;
        public PlayerAttack light1 = new("light1", "atk1", 0.07f, 0.08f, 0.22f, 0.06f, new Vector4(-0.08f, 1.58f, 0.14f, 2.47f), 1.7f,
            new Vector2Int(0, 3), new Vector2Int(4, 4), new Vector2Int(5, 5));
        public PlayerAttack light2 = new("light2", "atk2", 0.07f, 0.08f, 0.22f, 0.06f, new Vector4(-0.08f, 1.64f, 0.14f, 1.58f), 1.7f,
            new Vector2Int(0, 1), new Vector2Int(2, 2), new Vector2Int(3, 3));
        public PlayerAttack heavy = new("heavy", "atk3", 0.15f, 0.1f, 0.34f, 0.15f, new Vector4(-0.19f, 1.92f, 0.14f, 1.3f), 3.2f,
            new Vector2Int(0, 2), new Vector2Int(3, 3), new Vector2Int(4, 4), heavy: true);
        public PlayerAttack air = new("air", "atk2", 0.05f, 0.1f, 0.16f, 0.08f, new Vector4(-0.41f, 1.64f, -0.21f, 1.58f), 0f,
            new Vector2Int(1, 1), new Vector2Int(2, 2), new Vector2Int(3, 3));
        [Tooltip("Down + attack in the air: act is the longest the dive may last.")]
        public PlayerAttack plunge = new("plunge", "atk2", 0.07f, 1.2f, 0.1f, 0.1f, new Vector4(-0.48f, 0.48f, -0.34f, 0.7f), 0f,
            new Vector2Int(1, 1), new Vector2Int(2, 2), new Vector2Int(3, 3), plunge: true);

        [Tooltip("Plunge dive speed (u/s, downward).")]
        public float plungeSpeed = 13.5f;
        [Tooltip("Plunge windup holds at least this upward speed (u/s).")]
        public float plungeHold = 0.6f;

        [Header("Lunge stop (no assist)")]
        [Tooltip("The lunge stops this many heights short of the nearest enemy ahead.")]
        public float lungeStopHeights = 0.75f;
        [Tooltip("Lunge speed is capped at room * this (1/s).")]
        public float lungeRoomGain = 7f;

        [Header("Step-in assist (spec 3-3)")]
        [Tooltip("Search distance for a target ahead (units).")]
        public float assistSearch = 2.8f;
        [Tooltip("Same floor: vertical difference below this (units).")]
        public float assistSameFloor = 0.9f;
        [Tooltip("Close to this centre-to-centre gap (units).")]
        public float assistGap = 1.05f;
        public float assistMaxStep = 0.95f;
        public float assistMaxStepHeavy = 1.4f;
        [Tooltip("Initial speed = step * this (1/s); it decays by e^(-10 dt).")]
        public float assistGain = 12.8f;

        [Header("Safe position")]
        [Tooltip("Both probes (centre ± this) must stand on floor to save the spot.")]
        public float safeProbe = 0.16f;

        [Header("Ultimate (unlocked by RunState.UnlockUltimate)")]
        [Tooltip("Seconds between uses (counted from the press).")]
        public float ultCooldown = 15f;
        [Tooltip("Boss: damage as a share of its health bar (one knot). 0.5 = half a bar.")]
        [Range(0, 1)] public float ultBossDamage = 0.5f;
        [Tooltip("Reach each side of the player (units); an arena's walls (World.Bounds) also limit it.")]
        public float ultRange = 12f;
        [Tooltip("Height difference from the player's feet still caught (units).")]
        public float ultHeight = 6f;
        [Tooltip("Draw and raise the sword (ult frames 0-3) before it is planted and the hand comes down.")]
        public float ultRaise = 0.45f;
        [Tooltip("Frame rate of the effect (25 frames: the portal opens, the hand slams on frame 8, sweeps, withdraws).")]
        public float ultFxFps = 18f;
        [Tooltip("Effect frame on which everything in reach is struck.")]
        public int ultHitFrame = 8;
        [Tooltip("Effect frame on which the player can move again (invulnerable until then).")]
        public int ultFreeFrame = 14;
        [Tooltip("Where the hand lands, ahead of the player (units).")]
        public float ultFxAhead = 0.6f;
        [Tooltip("Size of the effect. 1 = the art's own scale next to the hero (the portal ~9 u up, above the view); 0.7 keeps it on screen.")]
        public float ultFxScale = 0.7f;

        [Header("Look")]
        [Tooltip("Tint of the white slash layer on the player's frames.")]
        public Color slashLayerTint = new(1f, 0xe6 / 255f, 0xee / 255f);
        [Tooltip("Draw the old procedural red headband. Off: the drawn character wears a gat with red beads instead.")]
        public bool headRibbon = false;
        public int ribbonPoints = 9;
        public float ribbonSegment = 0.08f;
        public float ribbonWidth = 0.045f;

        /// <summary>The ground combo in order (prototype PATK).</summary>
        public PlayerAttack Combo(int i) => i == 0 ? light1 : i == 1 ? light2 : heavy;

        static PlayerTuning instance;
        /// <summary>The asset in Resources, or defaults if it has not been created yet.</summary>
        public static PlayerTuning I
        {
            get
            {
                if (instance) return instance;
                instance = Resources.Load<PlayerTuning>("PlayerTuning");
                if (!instance) instance = CreateInstance<PlayerTuning>();
                return instance;
            }
        }
    }
}
