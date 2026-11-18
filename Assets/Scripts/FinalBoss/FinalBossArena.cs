using UnityEngine;
using UnityEngine.InputSystem;
using Game.Core;
using Game.Enemies;
using Game.Stages;
using Game.UI;

namespace Game.FinalBoss
{
    /// <summary>
    /// Final boss practice ground (Scenes/FinalBossTraining): a flat floor, the player and the final
    /// boss. Dying revives the player and resets the boss; a killed boss comes back after a pause.
    /// Training keys: 1 Power · 2 Rain · 3 Dive · 4 Vortex (forces the next pattern),
    /// 9 toggles phase 2, R resets the boss, 0 cycles the time of day, F1 shows hit boxes.
    /// </summary>
    public class FinalBossArena : MonoBehaviour, IGameTick, IRealTick
    {
        /// <summary>Music for this scene (Resources/Music).</summary>
        public string MusicTrack = "boss_final";

        public Parallax parallax;
        [Header("Level (world units)")]
        public float minX = 0f;
        public float maxX = 20f;
        public float floorY = -6f;
        public float levelBottom = -7.2f;
        [Header("Spawns")]
        public float playerX = 6f;
        public float bossX = 13f;
        [Tooltip("Time of day: 0 day, 1 dusk, 2 night.")]
        public float theme = 2f;

        FinalBossBrain boss;
        float deathT, respawnT = -1;

        int IGameTick.TickOrder => TickOrder.Stage;
        int IRealTick.TickOrder => 820;

        static readonly (Key key, FinalBossBrain.Pattern p)[] Keys =
        {
            (Key.Digit1, FinalBossBrain.Pattern.Power), (Key.Digit2, FinalBossBrain.Pattern.Rain),
            (Key.Digit3, FinalBossBrain.Pattern.Dive), (Key.Digit4, FinalBossBrain.Pattern.Vortex),
        };

        void Awake() { if (!parallax) parallax = FindAnyObjectByType<Parallax>(); }
        void OnEnable() { GameLoop.Register((IGameTick)this); GameLoop.Register((IRealTick)this); }
        void OnDisable() { GameLoop.Unregister((IGameTick)this); GameLoop.Unregister((IRealTick)this); }

        void Start()
        {
            StageFlow.Claim(null, out _);
            World.LevelBounds = World.Bounds = new Range1(minX, maxX);
            World.LevelBottom = levelBottom;
            if (World.Camera) { World.Camera.levelTop = 0; World.Camera.levelBottom = levelBottom; }
            SetTheme(theme);
            var p = World.Player;
            if (p) { p.Motor.Teleport(new Vector2(playerX, floorY)); p.SafePos = p.Feet; p.Slot2 = Element.Fire; }
            World.Passives.Add(RunState.UltimatePassive); // practice: the ultimate is always on here
            var hud = FindAnyObjectByType<Hud>();
            if (hud && hud.bossBar) hud.bossBar.bossName = FinalBossSpawner.DisplayName;
            SpawnBoss(true);
            if (World.Camera) World.Camera.Snap();
        }

        void SetTheme(float t)
        {
            theme = t;
            World.Rim = Palette.At(theme).rim;
            if (parallax) { parallax.theme = theme; parallax.light = false; parallax.levelTop = 0; }
            Sfx.StartAmbient(theme > 1.5f);
            Music.CaveAmount = 0; Music.ClearEmitters(); Music.Want(MusicTrack);
        }

        void SpawnBoss(bool intro)
        {
            if (boss && boss.E) Destroy(boss.gameObject);
            World.Projectiles?.Clear();
            boss = FinalBossSpawner.Spawn(bossX, floorY, intro);
        }

        public void RealTick(float dtR)
        {
            var p = World.Player;
            if (!p) return;
            if (boss && boss.E && boss.E.Alive())
                foreach (var (key, pt) in Keys)
                    if (GameInput.DebugKeyDown(key)) boss.forceNext = pt;
            if (GameInput.DebugKeyDown(Key.Digit9) && boss && boss.E)
            {
                boss.E.Phase = boss.E.Phase >= 1 ? 0 : 1;
                boss.E.Knots = boss.E.Phase >= 1 ? 1 : FinalBossSpawner.Knots;
            }
            if (GameInput.DebugKeyDown(Key.R)) SpawnBoss(false);
            if (GameInput.DebugKeyDown(Key.Digit0)) SetTheme((Mathf.Round(theme) + 1) % 3);
        }

        public void GameTick(float dt)
        {
            // killed: a new one after a pause
            if (boss == null || !boss || !boss.E || boss.E.State == "dead" || boss.E.Removed)
            {
                if (respawnT < 0) respawnT = 3.5f;
                respawnT -= dt;
                if (respawnT <= 0) { respawnT = -1; SpawnBoss(true); }
            }
            var p = World.Player;
            if (!p || !p.Dead) return;
            deathT += dt;
            if (deathT > 1.6f)
            {
                deathT = 0;
                p.ResetForRespawn(new Vector2(playerX, floorY));
                p.Hp = p.MaxHp; p.Potions = p.MaxPotions; p.Ammo = p.MaxAmmo;
                SpawnBoss(false);
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1, 1, 1, 0.4f);
            Gizmos.DrawLine(new Vector3(minX, floorY), new Vector3(maxX, floorY));
            Gizmos.color = new Color(0.85f, 0.15f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(new Vector3(bossX, floorY + 2.25f), new Vector3(1.8f, 4.5f, 0));
        }
    }
}
