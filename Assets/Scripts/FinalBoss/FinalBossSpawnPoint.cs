using UnityEngine;
using Game.Core;

namespace Game.FinalBoss
{
    /// <summary>
    /// Drop-in for a stage: put this on an empty GameObject where the boss should stand. It spawns the
    /// final boss when the player comes within <see cref="triggerDistance"/> (or at once when 0), can
    /// lock the camera/arena bounds to [arenaMin, arenaMax] for the fight, and releases them when
    /// the boss dies. Does not need any change to the stage director.
    /// </summary>
    public class FinalBossSpawnPoint : MonoBehaviour, IGameTick
    {
        [Tooltip("Spawn when the player is this close (units). 0 = at scene start.")]
        public float triggerDistance = 7f;
        [Tooltip("Lock World.Bounds to this range during the fight (both 0 = no lock).")]
        public float arenaMin, arenaMax;
        public bool intro = true;
        [Tooltip("Name on the boss bar while this boss is up.")]
        public string displayName = FinalBossSpawner.DisplayName;

        public FinalBossBrain Boss { get; private set; }
        public System.Action OnDefeated;

        bool spawned, done;
        Range1 savedBounds;

        int IGameTick.TickOrder => TickOrder.Stage + 1;
        void OnEnable() => GameLoop.Register(this);
        void OnDisable() => GameLoop.Unregister(this);

        public void GameTick(float dt)
        {
            if (done) return;
            var p = World.Player;
            if (!spawned)
            {
                if (!p || (triggerDistance > 0 && Mathf.Abs(p.Feet.x - transform.position.x) > triggerDistance)) return;
                spawned = true;
                if (arenaMax > arenaMin) { savedBounds = World.Bounds; World.Bounds = new Range1(arenaMin, arenaMax); }
                var hud = FindAnyObjectByType<Game.UI.Hud>();
                if (hud && hud.bossBar) hud.bossBar.bossName = displayName;
                Boss = FinalBossSpawner.Spawn(transform.position.x, transform.position.y, intro);
                return;
            }
            if (!Boss || !Boss.E || Boss.E.State == "dead" || Boss.E.Removed)
            {
                done = true;
                if (arenaMax > arenaMin) World.Bounds = savedBounds;
                OnDefeated?.Invoke();
            }
        }

        void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.85f, 0.15f, 0.2f, 0.8f);
            Gizmos.DrawWireCube(transform.position + new Vector3(0, 2.25f), new Vector3(1.8f, 4.5f, 0));
            if (arenaMax > arenaMin)
            {
                Gizmos.color = new Color(1, 0.4f, 0.4f, 0.5f);
                Gizmos.DrawLine(new Vector3(arenaMin, transform.position.y), new Vector3(arenaMin, transform.position.y + 4));
                Gizmos.DrawLine(new Vector3(arenaMax, transform.position.y), new Vector3(arenaMax, transform.position.y + 4));
            }
        }
    }
}
