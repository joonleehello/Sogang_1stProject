using System.Text;
using UnityEngine;
using Game.Core;
using Game.Combat;
using Game.Enemies;

namespace Game.Stages
{
    // Arenas, waves, the boss arena and the oath duel.
    public partial class CampaignDirector
    {
        void UpdateArenas()
        {
            if (!fighting)
            {
                foreach (var a in arenas)
                    if (!a.done && InBox(a.WorldBox)) { Begin(a); break; }
                return;
            }
            var ar = cur;
            HoldOnArenaFloor(ar);
            if (ar.boss)
            {
                if (!bossSpawned || !Gone(boss)) return;
                if (ar.endsRun) { if (Over == null) Ending(); return; }
                // a mid boss: the arena finishes like any other and the boss bar goes away
                boss = null; bossSpawned = false;
                FinishArena(ar);
                return;
            }
            foreach (var e in arenaFoes) if (!Gone(e)) return;
            arenaFoes.Clear();
            waveIdx++;
            if (waveIdx < ar.waves.Count) { SpawnWave(ar); return; }
            FinishArena(ar);
        }

        /// <summary>
        /// The floor of a locked arena holds its foes. Every arena floor is flat and nothing inside its walls is
        /// lower (some, like Arena M's left end, are one-way planks the player climbs up through from below), so
        /// a foe whose feet end up under it (slipped through a seam or a plank, knocked down) is put back on top
        /// instead of falling out of the level and leaving the arena unwinnable. Only enemies: the player still
        /// comes up through the planks from below.
        /// </summary>
        void HoldOnArenaFloor(ArenaZone ar)
        {
            void Hold(Enemy e)
            {
                if (!e || e.Removed || !e.Motor || !e.Motor.Body || !e.Motor.Body.simulated) return;
                var f = e.Feet;
                if (f.y >= ar.floor - 0.3f) return;
                float x = Mathf.Clamp(f.x, ar.min + 0.6f, ar.max - 0.6f);
                e.Motor.Teleport(new Vector2(x, ar.floor));
                e.Motor.Velocity = Vector2.zero;
                Debug.Log($"[Game] {e.name} fell under {ar.name}'s floor at ({f.x:F2}, {f.y:F2}); put back at ({x:F2}, {ar.floor:F2})");
            }
            foreach (var e in arenaFoes) Hold(e);
            if (bossSpawned) Hold(boss);
        }

        void FinishArena(ArenaZone ar)
        {
            ar.done = true; fighting = false; cur = null; World.Bounds = World.LevelBounds;
            Sfx.Reward();
            foreach (var pk in ar.revealOnDone) if (pk) pk.hidden = false;
            foreach (var b in ar.switchOnDone) if (b) b.On = true;
            foreach (var b in ar.switchOffDone) if (b) b.On = false;
            if (ar.opensGate && gate) gate.OpenGate();
        }

        void Begin(ArenaZone a)
        {
            cur = a; fighting = true; waveIdx = 0;
            World.Bounds = new Range1(a.min, a.max);
            if (a.boss && a.finalBoss)
            {
                var brain = Game.FinalBoss.FinalBossSpawner.Spawn(a.max - 3.2f, a.floor, true);
                if (brain) { boss = brain.E ? brain.E : brain.GetComponent<Enemy>(); bossSpawned = boss; }
                bossName = GameText.Get("boss.final", Game.FinalBoss.FinalBossSpawner.DisplayName);
                Sfx.Knot();
                if (bossSpawned) { StartBossIntro(boss, bossName, true); return; }
            }
            if (a.boss)
            {
                boss = EnemyFactory.Spawn(EnemyKind.Boss, a.max - 2.6f, new SpawnOpts(y: a.floor, idle: true));
                boss.Cd = 2.2f; boss.Facing = -1; bossSpawned = true;
                if (!a.endsRun && a.midBossKnots > 0) boss.Knots = a.midBossKnots; // the mid boss goes down in two
                bossName = GameText.Get("boss.name", "안개 검객 무영");
                Sfx.Knot();
                StartBossIntro(boss, bossName, a.endsRun);
                return;
            }
            if (a.waves.Count > 0) SpawnWave(a);
        }

        void SpawnWave(ArenaZone a)
        {
            var p = World.Player;
            var kinds = a.waves[waveIdx].kinds;
            float px = p.Feet.x, mid = (a.min + a.max) / 2;
            for (int i = 0; i < kinds.Count; i++)
            {
                var k = kinds[i];
                int side = (i % 2 == 0) == (px < mid) ? 1 : -1;
                float x = side > 0 ? a.max - 0.9f - i * 0.6f : a.min + 0.9f + i * 0.6f;
                x = Mathf.Clamp(x, a.min + 0.7f, a.max - 0.7f);
                var e = k == EnemyKind.Leaper
                    ? EnemyFactory.Spawn(k, Mathf.Clamp(px + side * 3f, a.min + 1.2f, a.max - 1.2f), new SpawnOpts(drop: true, y: a.floor))
                    : EnemyFactory.Spawn(k, x, new SpawnOpts(y: a.floor));
                e.Pinned = true;
                if (World.Fx) World.Fx.Burst(new Vector2(e.Feet.x, a.floor + 0.6f), 18, Color.black, 2f, PartKind.Ink, new PartOpts(size: 0.06f, grav: 0.4f, max: 0.6f));
                arenaFoes.Add(e);
            }
            var sb = new StringBuilder($"{{\"arena\":\"{a.id}\",\"kinds\":[");
            for (int i = 0; i < kinds.Count; i++) sb.Append(i > 0 ? "," : "").Append('"').Append(kinds[i].ToString().ToLowerInvariant()).Append('"');
            World.Telemetry("wave", sb.Append("]}").ToString());
        }

        // ------------------------------------------------------------ oath duel
        Vector2 oathLast;

        void UpdateOath()
        {
            if (!oath || oath.state == OathState.Won) return;
            var e = oath.enemy;
            if (e && e.Alive()) oathLast = e.Feet;
            if (oath.state == OathState.Wait && !fighting && InBox(oath.WorldBox) && e && TakeInteract())
            {
                oath.state = OathState.Fight; World.Bounds = new Range1(oath.min, oath.max);
                e.Dormant = false; e.Engaged = true; e.Cd = 1.2f;
                Sfx.Drum();
            }
            if (oath.state == OathState.Fight && Gone(e))
            {
                oath.state = OathState.Won; World.Bounds = World.LevelBounds;
                AddPickup("oath_" + id, PickupKind.Seal, oath.reward, new Vector2(oathLast.x, oath.FoePos.y));
                RunState.Souls += oath.souls; RunState.Oaths.Add(id);
                Sfx.Reward();
            }
        }

        /// <summary>A pickup made at runtime (the oath reward).</summary>
        void AddPickup(string pid, PickupKind kind, string refId, Vector2 at)
        {
            var go = new GameObject("Pickup " + pid);
            go.transform.position = at;
            var pk = go.AddComponent<Pickup>(); // Awake builds its pictures from the IconSet
            pk.id = pid; pk.kind = kind; pk.refId = refId;
            pk.Rebuild();
            pickups.Add(pk);
        }
    }
}
