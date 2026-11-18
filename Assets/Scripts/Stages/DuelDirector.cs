using UnityEngine;
using UnityEngine.InputSystem;
using Game.Core;
using Game.Combat;
using Game.Enemies;

namespace Game.Stages
{
    /// <summary>
    /// Duel practice (prototype DuelCtl): a flat floor, one swordsman to start, number keys 1-5
    /// spawn swordsman / thrower / leaper / monk / boss ahead of the player, 6 cycles the O talisman,
    /// 0 cycles the time of day, Esc returns to the title. Dying revives at the start after 1.6 s.
    /// </summary>
    public class DuelDirector : MonoBehaviour, IGameTick, IRealTick
    {
        /// <summary>Music for this scene (Resources/Music).</summary>
        public string MusicTrack = "boss_mid";

        public static DuelDirector Instance { get; private set; }

        public Parallax parallax;
        [Header("Level (world units)")]
        public float minX = 0f;
        public float maxX = 20f;
        [Tooltip("Floor height (prototype GROUND_Y 600 px).")]
        public float floorY = -6f;
        public float levelBottom = -7.2f;
        [Header("Spawns")]
        public float playerX = 7f;
        public float firstFoeX = 11.5f;
        [Tooltip("Number-key spawns appear this far ahead of the player, at most at spawnMaxX.")]
        public float spawnAhead = 4.2f;
        public float spawnMaxX = 18.5f;

        public string Label => GameText.Get("mode.duel", "결투 연습");
        public Enemy BossForBar => boss && boss.Alive() ? boss : null;
        public string BossName => BossForBar ? GameText.Get("boss.name", "안개 검객 무영") : "";
        public float Theme => theme;

        Enemy boss;
        float theme, deathT;

        int IGameTick.TickOrder => TickOrder.Stage;
        int IRealTick.TickOrder => 820;

        static readonly (Key key, EnemyKind kind)[] SpawnKeys =
        {
            (Key.Digit1, EnemyKind.Swordsman), (Key.Digit2, EnemyKind.Thrower), (Key.Digit3, EnemyKind.Leaper),
            (Key.Digit4, EnemyKind.Monk), (Key.Digit5, EnemyKind.Boss),
        };
        static readonly Element[] Talismans = { Element.Fire, Element.Bind, Element.Wind, Element.Shadow };

        void Awake()
        {
            Instance = this;
            if (!parallax) parallax = FindAnyObjectByType<Parallax>();
        }

        void OnEnable() { GameLoop.Register((IGameTick)this); GameLoop.Register((IRealTick)this); }
        void OnDisable() { GameLoop.Unregister((IGameTick)this); GameLoop.Unregister((IRealTick)this); }
        void OnDestroy() { if (Instance == this) Instance = null; }

        void Start()
        {
            StageFlow.Claim(null, out _);
            World.LevelBounds = World.Bounds = new Range1(minX, maxX);
            World.LevelBottom = levelBottom;
            if (World.Camera) { World.Camera.levelTop = 0; World.Camera.levelBottom = levelBottom; }
            SetTheme(0);
            var p = World.Player;
            if (p) { p.Motor.Teleport(new Vector2(playerX, floorY)); p.SafePos = p.Feet; p.Slot2 = Element.Fire; }
            World.Passives.Add(RunState.UltimatePassive); // practice: the ultimate is always on here
            EnemyFactory.Spawn(EnemyKind.Swordsman, firstFoeX);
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

        public (string a, string b) SlotNames()
        {
            var p = World.Player;
            return (Seals.ElementName(Element.Basic), p && p.Slot2.HasValue ? Seals.ElementName(p.Slot2.Value) : null);
        }

        // keys work at any time, as the prototype's keyboard handlers did
        public void RealTick(float dtR)
        {
            var p = World.Player;
            foreach (var (key, kind) in SpawnKeys)
            {
                if (!GameInput.DebugKeyDown(key) || !p) continue;
                var e = EnemyFactory.Spawn(kind, Mathf.Min(spawnMaxX, p.Feet.x + spawnAhead));
                if (kind == EnemyKind.Boss) { boss = e; e.Set("idle"); }
            }
            if (GameInput.DebugKeyDown(Key.Digit0)) SetTheme((Mathf.Round(theme) + 1) % 3);
            if (GameInput.DebugKeyDown(Key.Digit6) && p)
            {
                int i = System.Array.IndexOf(Talismans, p.Slot2 ?? Element.Fire);
                p.Slot2 = Talismans[(i + 1) % Talismans.Length];
            }
            // Esc opens the pause menu (Hud), which has the way back to the title
        }

        public void GameTick(float dt)
        {
            if (boss && boss.State == "dead") boss = null;
            var p = World.Player;
            if (!p || !p.Dead) return;
            deathT += dt;
            if (deathT > 1.6f) { deathT = 0; Revive(playerX); }
        }

        void Revive(float x)
        {
            var p = World.Player;
            p.ResetForRespawn(new Vector2(x, floorY));
            p.Hp = p.MaxHp; p.Potions = p.MaxPotions; p.Ammo = p.MaxAmmo;
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(1, 1, 1, 0.4f);
            Gizmos.DrawLine(new Vector3(minX, floorY), new Vector3(maxX, floorY));
            Gizmos.DrawLine(new Vector3(minX, floorY), new Vector3(minX, floorY + 4));
            Gizmos.DrawLine(new Vector3(maxX, floorY), new Vector3(maxX, floorY + 4));
        }
    }
}
