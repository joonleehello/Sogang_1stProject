using System.Collections.Generic;
using UnityEngine;
using Game.UI;
using UnityEngine.InputSystem;
using Game.Core;
using Game.Combat;
using Game.Enemies;

namespace Game.Stages
{
    /// <summary>
    /// The stage-mode controller (prototype CampaignCtl). Reads the stage components placed in the
    /// scene at Start and runs them every game tick (order Stage): arenas and waves, checkpoints and
    /// respawn, pits, the oath duel, pickups, jars, thickets, secret covers, the felling bamboo,
    /// the exit and the result screen. Owns the bag (seal, shop, map tabs) the HUD shows and the
    /// run's flow between scenes (<see cref="StageFlow"/>).
    /// While the bag or a result is open game time is paused and this steps on real time.
    /// </summary>
    public partial class CampaignDirector : MonoBehaviour, IGameTick, IRealTick
    {
        public static CampaignDirector Instance { get; private set; }

        [Tooltip("This scene's stage settings. Found in the scene if empty.")]
        public StageInfo info;
        [Tooltip("Background layers. Found in the scene if empty.")]
        public Parallax parallax;
        [Tooltip("Testing: the ultimate is usable in this scene without being unlocked (on in GameMap until the planner decides where it is earned).")]
        public bool ultimateForTesting;
        [Tooltip("The dash is locked until RunState.UnlockDash (GameMap: earned at the giant tree).")]
        public bool lockDash;

        /// <summary>A side fight outside the arenas (the wraith) shown on the boss bar while it stands.</summary>
        public static Enemy SideBoss;
        public static string SideBossName = "";

        // ---- read by the HUD
        /// <summary>Mode name shown top right.</summary>
        public string Label => GameText.Get("mode.stage", "스테이지식");
        public BagState Bag { get; private set; }
        public ResultData Over { get; private set; }
        public bool Fighting => fighting;
        public string StageId => id;
        public StageInfo Info => info;
        public float Theme => theme;
        /// <summary>Boss or oath foe for the boss bar, else null.</summary>
        public Enemy BossForBar
        {
            get
            {
                // the bar waits for the entrance to finish (the name is written over the lower bar meanwhile)
                if (boss && boss.Alive()) return InBossIntro && introT < introGlide * 2 + introHold - 0.3f ? null : boss;
                if (oath && oath.state == OathState.Fight && oath.enemy && oath.enemy.Alive()) return oath.enemy;
                if (SideBoss && SideBoss.Alive()) return SideBoss;
                return null;
            }
        }
        public string BossName => boss && boss.Alive() ? bossName : oath && oath.state == OathState.Fight ? GameText.Get("oath.name", oath.foeName) : SideBoss && SideBoss.Alive() ? SideBossName : "";

        // ---- state
        string id;
        float theme;
        ArenaZone cur;
        int waveIdx;
        bool fighting;
        readonly List<Enemy> arenaFoes = new();
        Vector2 respawn;
        float deathT;
        string nearShrine;
        Enemy boss;
        bool bossSpawned;
        string bossName = "";
        System.Action overNext;
        bool continued;

        // ---- scene content
        ArenaZone[] arenas = new ArenaZone[0];
        Checkpoint[] checks = new Checkpoint[0];
        ShrineSpot shrine;
        readonly List<Pickup> pickups = new();
        Jar[] jars = new Jar[0];
        Thicket[] thickets = new Thicket[0];
        SecretCover[] covers = new SecretCover[0];
        FellingBamboo bamboo;
        OathDuel oath;
        ExitGate gate;
        SwitchBlock[] blocks = new SwitchBlock[0];
        OneWayPlatform[] plats = new OneWayPlatform[0];
        ShapeBatch ropes;

        int IGameTick.TickOrder => TickOrder.Stage;
        int IRealTick.TickOrder => 820;

        static float Now => GameClock.Now;

        // ------------------------------------------------------------ lifecycle
        void Awake()
        {
            Instance = this;
            if (!info) info = FindAnyObjectByType<StageInfo>();
            if (!parallax) parallax = FindAnyObjectByType<Parallax>();
            var rg = new GameObject("ArenaRopes");
            ropes = rg.AddComponent<ShapeBatch>();
            ropes.SetSorting("Terrain", -5); // prototype depth 33, behind the terrain
        }

        void OnEnable()
        {
            GameLoop.Register((IGameTick)this);
            GameLoop.Register((IRealTick)this);
            CombatDirector.OnBlade += OnBlade;
            CombatDirector.OnProj = OnProj;
            CombatDirector.OnKill += OnKill;
        }

        void OnDisable()
        {
            GameLoop.Unregister((IGameTick)this);
            GameLoop.Unregister((IRealTick)this);
            CombatDirector.OnBlade -= OnBlade;
            if (CombatDirector.OnProj == (System.Func<Proj, bool>)OnProj) CombatDirector.OnProj = null;
            CombatDirector.OnKill -= OnKill;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (ropes) Destroy(ropes.gameObject);
        }

        void Start()
        {
            if (!info) { Debug.LogError("[Game] CampaignDirector: no StageInfo in the scene"); enabled = false; return; }
            PlaceSounds();
            id = StageFlow.Claim(info.id, out bool fresh);
            if (fresh) RunState.Reset();
            World.DashLocked = lockDash && !RunState.DashUnlocked;
            SideBoss = null;
            theme = info.theme;
            if (info.kind == StageKind.Shrine) theme = StageFlow.ShrineTheme(id);

            World.LevelBounds = World.Bounds = new Range1(0, info.Width);
            World.LevelBottom = info.Bottom;
            var th = Palette.At(theme);
            World.Rim = th.rim;
            if (World.Camera) { World.Camera.levelTop = 0; World.Camera.levelBottom = info.Bottom - World.Camera.bottomMargin; }
            if (parallax) { parallax.theme = theme; parallax.light = true; parallax.levelTop = 0; }
            Sfx.StartAmbient(theme > 1.5f);

            Gather();
            foreach (var c in checks) c.Tint(th.ground);
            if (shrine) shrine.Tint(th.ground);

            var p = World.Player;
            if (p)
            {
                Vector2 st = info.start ? (Vector2)info.start.position : p.Feet;
                p.Motor.Teleport(st);
                p.SafePos = st; respawn = st;
                p.MaxPotions = RunState.Potions; p.Potions = p.MaxPotions;
                p.MaxAmmo = RunState.Ammo; p.Ammo = p.MaxAmmo;
                p.Slot2 = RunState.Special; p.HealBonus = RunState.HealBonus;
            }
            ApplySeals();
            foreach (var f in FindObjectsByType<PlacedEnemy>(FindObjectsSortMode.None))
            {
                var e = EnemyFactory.Spawn(f.kind, f.transform.position.x, new SpawnOpts(y: f.transform.position.y, idle: true));
                e.Engaged = false; e.Facing = f.facing;
                f.spawned = e;
            }
            if (oath) SpawnOathFoe();
            if (World.Camera) World.Camera.Snap();
            World.Telemetry("level", $"{{\"id\":\"{id}\"}}");
        }

        void Gather()
        {
            arenas = FindObjectsByType<ArenaZone>(FindObjectsSortMode.None);
            System.Array.Sort(arenas, (a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
            checks = FindObjectsByType<Checkpoint>(FindObjectsSortMode.None);
            shrine = FindAnyObjectByType<ShrineSpot>();
            pickups.Clear(); pickups.AddRange(FindObjectsByType<Pickup>(FindObjectsSortMode.None));
            jars = FindObjectsByType<Jar>(FindObjectsSortMode.None);
            thickets = FindObjectsByType<Thicket>(FindObjectsSortMode.None);
            covers = FindObjectsByType<SecretCover>(FindObjectsSortMode.None);
            bamboo = FindAnyObjectByType<FellingBamboo>();
            oath = FindAnyObjectByType<OathDuel>();
            gate = info.gate ? info.gate : FindAnyObjectByType<ExitGate>();
            blocks = FindObjectsByType<SwitchBlock>(FindObjectsSortMode.None);
            plats = FindObjectsByType<OneWayPlatform>(FindObjectsSortMode.None);
            foreach (var c in covers) c.a = 1f;
            CacheSolids();
        }

        /// <summary>Equipped seals (plus the bought parry heal) become the world's passives.</summary>
        void ApplySeals()
        {
            World.Passives.Clear();
            foreach (var s in RunState.Equipped) World.Passives.Add(s);
            if (RunState.Bought.Contains("parryHeal")) World.Passives.Add("parryHeal");
            if (RunState.UltimateUnlocked || ultimateForTesting) World.Passives.Add(RunState.UltimatePassive);
        }

        void SpawnOathFoe()
        {
            var f = oath.FoePos;
            var e = EnemyFactory.Spawn(oath.kind, f.x, new SpawnOpts(y: f.y, idle: true));
            e.MakeElite(); e.Dormant = true; e.Engaged = false; e.Facing = -1;
            oath.enemy = e;
        }

        // ------------------------------------------------------------ hud helpers
        public (string a, string b) SlotNames()
        {
            var p = World.Player;
            if (!p) return (Seals.ElementName(Element.Basic), null);
            return (Seals.ElementName(Element.Basic), p.Slot2.HasValue ? Seals.ElementName(p.Slot2.Value) + (RunState.Specials.Count > 1 ? GameText.Get("hud.specialCycle", " ([특수부적]마다 바뀜)") : "") : null);
        }

        /// <summary>Is a point (default: 0.4u above the player's feet) inside the box?</summary>
        bool InBox(Box b, Vector2? at = null)
        {
            var p = World.Player;
            if (!p) return false;
            return b.Contains(at ?? p.Feet + new Vector2(0, 0.4f));
        }

        static bool Gone(Enemy e) => !e || e.State == "dead" || (e.Removed && e.State != "dying");

        // F belongs to the execution first: shrines and duels only take it when no sealed enemy is in reach
        public static bool TakeInteract()
        {
            var p = World.Player;
            if (p)
                foreach (var e in World.Enemies)
                    if (e && e.State == "sealed" && Mathf.Abs(e.Feet.x - p.Feet.x) < CombatTuning.I.executeRange + 0.6f) return false;
            return GameInput.Take(Act.Execute, Now, 0.15f);
        }

        // ------------------------------------------------------------ loop
        public void GameTick(float dt) => Step(dt);

        public void RealTick(float dtR)
        {
            if (GameClock.Paused) Step(dtR);
            TickBossIntro(dtR);
            TickMusic();
            var dp = World.Player;
            if (dp && (dp.Dead || deathPhase != DeathPhase.None) && Bag == null && !Game.UI.DialogueBox.Active) TickDeath();
            // dev shortcut for testers: F4 skips to the next level
            if (GameInput.DebugKeyDown(Key.F4) && Over == null) GoNext();
            // F7 for testers: the fight going on now (arena waves, a boss, the oath duel, the wraith) is won at once
            if (GameInput.DebugKeyDown(Key.F7) && Over == null && !GameClock.Paused) SkipFight();
            // F8 for testers: straight to the ferry on the river bank (the boss's wall opened)
            if (GameInput.DebugKeyDown(Key.F8) && Over == null && !GameClock.Paused) WarpToEnding();
            DrawProps();
        }

        void Step(float dt)
        {
            // a conversation pauses the game; nothing in the stage should move on under it
            if (Bag != null || Game.UI.DialogueBox.Active) return;
            if (Over != null)
            {
                if (Over.hasNext && (GameInput.Take(Act.Confirm, Now, 0.5f) || GameInput.Take(Act.Attack, Now, 0.5f))) Continue();
                return;
            }
            var p = World.Player;
            if (!p) return;
            if (p.Dead) return; // the death sequence runs on real time (RealTick)
            if (p.Feet.y < World.LevelBottom - 0.6f)
            {
                // fell off the map: lose a little health, back to the last safe footing
                if (!Game.Dev.DevMode.Invincible) p.Hp -= 15;
                p.Motor.Teleport(p.SafePos, true); p.IframesUntil = Now + 1; Sfx.Hurt();
                if (p.Hp <= 0) { p.Hp = 0; p.Dead = true; p.Set("dead"); }
            }
            UpdateChecks();
            UpdateArenas();
            UpdateOath();
            UpdatePickups();
            UpdateCovers(dt);
            UpdateBamboo(dt);
            if (p.Feet.x > info.exitX && !fighting && (!gate || gate.Open)) Finish();
        }

        /// <summary>Dev: put the player on the river bank by the ferryman, every arena on the way done.</summary>
        void WarpToEnding()
        {
            var ferry = FindAnyObjectByType<FerryEnding>();
            var p = World.Player;
            if (!ferry || !p) return;
            SkipFight();
            foreach (var a in arenas)
            {
                if (a.done) continue;
                a.done = true;
                foreach (var b in a.switchOnDone) if (b) b.On = true;
                foreach (var b in a.switchOffDone) if (b) b.On = false;
                if (a.opensGate && gate) gate.OpenGate();
            }
            fighting = false; cur = null; boss = null; bossSpawned = false;
            World.Bounds = World.LevelBounds;
            var at = (Vector2)ferry.transform.position + new Vector2(-1.6f, 0.05f);
            p.Motor.Teleport(at); p.SafePos = at; respawn = at;
            if (World.Camera) World.Camera.Snap();
            World.Telemetry("warpEnding");
        }

        /// <summary>Dev: end the current fight as if every foe in it were beaten.</summary>
        void SkipFight()
        {
            if (fighting && cur)
            {
                waveIdx = Mathf.Max(waveIdx, cur.waves.Count - 1); // no further waves come
                foreach (var e in arenaFoes) Despawn(e);
                if (bossSpawned && boss) Despawn(boss);
            }
            if (oath && oath.state == OathState.Fight && oath.enemy) Despawn(oath.enemy);
            if (SideBoss) Despawn(SideBoss);
            World.Telemetry("skipFight");
        }

        /// <summary>Enter on the result screen.</summary>
        public void Continue()
        {
            if (Over == null || !Over.hasNext || continued) return;
            continued = true;
            overNext?.Invoke();
        }

        void Refill()
        {
            var p = World.Player;
            if (!p) return;
            p.Hp = p.MaxHp; p.Potions = p.MaxPotions; p.Ammo = p.MaxAmmo;
        }

        // ------------------------------------------------------------ checkpoints and shrines
        void UpdateChecks()
        {
            var p = World.Player; var pf = p.Feet;
            nearShrine = null;
            foreach (var c in checks)
            {
                if (Mathf.Abs(pf.x - c.Pos.x) < 0.7f && Mathf.Abs(pf.y - c.Pos.y) < 0.6f)
                {
                    if (!c.reached)
                    {
                        c.reached = true; respawn = c.Pos;
                        Refill(); Sfx.Reward();
                    }
                    if (!fighting) nearShrine = "small";
                }
            }
            if (shrine && Mathf.Abs(pf.x - shrine.Pos.x) < shrine.reach) nearShrine = "big";
            if (nearShrine != null && !fighting)
            {
                // the key cap over the shrine, and its picture lit
                if (nearShrine == "big") InteractPrompt.Offer(shrine, shrine.Pos + new Vector2(0, 1.75f), GameText.Get("prompt.shrineBig", "공양 드리기"), shrine.shrine);
                else foreach (var c in checks)
                    if (Mathf.Abs(pf.x - c.Pos.x) < 0.7f && Mathf.Abs(pf.y - c.Pos.y) < 0.6f)
                    { InteractPrompt.Offer(c, c.Pos + new Vector2(0, 1.7f), GameText.Get("prompt.shrine", "사당에서 쉬기"), c.Highlight); break; }
            }
            if (nearShrine != null && !fighting && TakeInteract())
            {
                // an offering at the big shrine makes it the place the soul returns to, like the small ones
                if (nearShrine == "big") { respawn = new Vector2(Mathf.Clamp(pf.x, shrine.Pos.x - 0.6f, shrine.Pos.x + 0.6f), shrine.Pos.y); p.SafePos = respawn; }
                Refill(); OpenBag(nearShrine);
            }
        }

        void DoRespawn()
        {
            ResetStageForRespawn();
            var p = World.Player;
            p.ResetForRespawn(respawn);
            Refill();
            if (World.Camera) World.Camera.Snap();
        }

        /// <summary>Everything but the player goes back to how it was: arenas reopen, foes return to their posts.</summary>
        void ResetStageForRespawn()
        {
            if (cur) { cur.done = false; fighting = false; cur = null; }
            foreach (var e in arenaFoes) Despawn(e);
            arenaFoes.Clear();
            // the prototype left the old boss standing and spawned a second one on re-entry
            if (bossSpawned) Despawn(boss);
            boss = null; bossSpawned = false;
            if (oath && oath.state == OathState.Fight) { oath.state = OathState.Wait; Despawn(oath.enemy); SpawnOathFoe(); }
            foreach (var e in World.Enemies)
            {
                if (!e || !e.Alive()) continue;
                e.Seals.Clear(); e.Partial = 0; e.Hp = e.MaxHp; e.Engaged = false;
                if (e.hasToken) World.ReleaseToken(e);
                e.Atk = null; e.Set("idle");
            }
            World.Enemies.RemoveAll(e => !e || e.Removed);
            if (World.Projectiles) World.Projectiles.Clear();
            World.Bounds = World.LevelBounds;
        }

        static void Despawn(Enemy e)
        {
            if (!e) return;
            if (e.hasToken) World.ReleaseToken(e);
            e.Removed = true;
            World.Enemies.Remove(e);
            Destroy(e.gameObject);
        }

        // ------------------------------------------------------------ kills (Combat hooks)
        void OnKill(Enemy e)
        {
            int n = e.Elite ? 0 : CampaignData.SoulsFor(e.Kind);
            if (n > 0) RunState.Souls += n;
        }

        // ------------------------------------------------------------ level end
        void Finish()
        {
            if (Over != null) return;
            // shrines and the training ground have no result screen
            if (info.kind == StageKind.Shrine || StageFlow.IsTutorial(id)) { GoNext(); return; }
            var p = World.Player; var s = p.Stats;
            int found = RunState.SecretsOf(id).Count;
            string grade = found >= info.secrets && s.hitsTaken <= 4 ? GameText.Get("result.gradeHigh", "상") : found >= 1 || s.hitsTaken <= 8 ? GameText.Get("result.gradeMid", "중") : GameText.Get("result.gradeLow", "하");
            float time = Now;
            Bank();
            RunState.Results.Add((id, grade));
            string oathTxt = oath ? (oath.state == OathState.Won ? GameText.Get("result.oathWon", "이김") : GameText.Get("result.oathSkipped", "받지 않음")) : null;
            GameClock.Paused = true;
            Over = new ResultData
            {
                title = GameText.Format("result.title", "{0} 통과", GameText.Get("stage." + id, info.title)),
                grade = grade,
                lines =
                {
                    GameText.Format("result.time", "걸린 시간 {0}", CampaignData.FmtTime(time)),
                    GameText.Format("result.counts", "피격 {0}회    정확한 튕겨내기 {1}회    처형 {2}회", s.hitsTaken, s.perfect, s.executions),
                    GameText.Format("result.secrets", "숨은 길 {0} / {1}", found, info.secrets) + (oathTxt != null ? GameText.Format("result.oath", "    맹세 결투 {0}", oathTxt) : ""),
                    $"{UiUtil.Coin} {RunState.Souls}",
                    GameText.Format("result.grade", "등급  {0}", grade),
                },
            };
            overNext = GoNext;
            Sfx.Reward();
        }

        /// <summary>Add this stage's counters to the run totals and clear them.</summary>
        void Bank()
        {
            var s = World.Player.Stats;
            RunState.TotalParries += s.parries; RunState.TotalPerfect += s.perfect; RunState.TotalExecutions += s.executions; RunState.TotalHitsTaken += s.hitsTaken;
            RunState.TotalTime += Now;
            s.parries = s.perfect = s.executions = s.hitsTaken = 0;
        }

        void GoNext()
        {
            string next = StageFlow.NextOf(id);
            if (next == null) StageFlow.QuitToTitle();
            else StageFlow.Go(next);
        }

        /// <summary>The run's end screen (the ferry calls it when the boat has gone).</summary>
        public void Ending()
        {
            if (Over != null) return;
            Bank();
            int sec = 0, secT = 0;
            foreach (var st in CampaignData.Stages) { sec += RunState.Secrets.TryGetValue(st.id, out var l) ? l.Count : 0; secT += st.secrets; }
            GameClock.Paused = true;
            Over = new ResultData
            {
                title = GameText.Get("ending.title", "봉인 완료"),
                ending = true,
                lines =
                {
                    GameText.Format("ending.time", "전체 시간 {0}", CampaignData.FmtTime(RunState.TotalTime)),
                    GameText.Format("ending.counts", "튕겨내기 {0}회 (정확 {1})    처형 {2}회    피격 {3}회", RunState.TotalParries, RunState.TotalPerfect, RunState.TotalExecutions, RunState.TotalHitsTaken),
                    GameText.Format("ending.found", "숨은 길 {0} / {1}    맹세 결투 {2} / 1    두루마리 {3} / 2", sec, secT, RunState.Oaths.Count, RunState.Scrolls.Count),
                    GameText.Format("ending.seals", "모은 인장 {0}개    남은 엽전 " + UiUtil.Coin + " {1}", RunState.Owned.Count, RunState.Souls),
                    RunState.Scrolls.Count >= 2 ? GameText.Get("ending.scrollsAll", "두루마리를 모두 모아 안개 너머의 이야기를 읽었습니다.") : GameText.Get("ending.scrollsMissing", "못 찾은 두루마리가 남아 있습니다."),
                },
            };
            overNext = StageFlow.QuitToTitle;
        }
    }
}
