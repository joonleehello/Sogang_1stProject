using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.Combat;
using Game.Enemies;

namespace Game.FinalBoss
{
    /// <summary>
    /// The final boss's own patterns, layered on an ordinary boss <see cref="Enemy"/> without changing it.
    ///
    /// How it plugs in: between patterns the Enemy keeps its usual AI (walking to its spacing, the
    /// poise counter, parried / sealed / bound / knot states, execution). To run a pattern this sets
    /// the Enemy's State to "fb", which the Enemy AI does not know and therefore leaves alone, and
    /// drives the body and sprite itself. Hits on the player go through
    /// <see cref="CombatDirector.EnemyHitsPlayer"/>, so the house rules hold everywhere:
    /// white = parry (or guard), red = cannot be parried or guarded, dodge it.
    /// If anything else takes the Enemy out of "fb" (a parry stagger, a seal, a bind, a knot), the
    /// pattern stops; hazards already released (echoes, falling ink) still play out.
    ///
    /// Patterns (none of these exist on the stage enemies or the old boss):
    ///  · 잔상 삼연격 Echo     – three slashes; each leaves an ink afterimage that repeats it a beat later.
    ///                          The two rhythms interleave. Phase 2: the last echo is red.
    ///  · 묵우 Ink Rain        – red ink drops fall one after another on where the player stands, then a
    ///                          slam to one side and a slam to the other: one white, one red, side and
    ///                          order both random.
    ///  · 먹물 잠행 Ink Dive   – sinks into the floor, an ink ripple hunts the player, a red pillar erupts
    ///                          under them, then the boss rises there and cuts (white) at once.
    ///  · 흡묵 Vortex (ph. 2)  – drags the player in, then a red burst and a red outgoing ring.
    ///  · 난도 Flurry (ph. 2)  – five cuts on a broken rhythm, the 4th red. Parries do not stagger
    ///                          until the last one; every parry still builds the seal gauge.
    /// </summary>
    [RequireComponent(typeof(Enemy))]
    public class FinalBossBrain : MonoBehaviour, IGameTick, IRealTick
    {
        public const string PatternState = "fb";

        public enum Pattern { None, Intro, Echo, Rain, Dive, Vortex, Flurry }

        [Header("Pacing")]
        [Tooltip("Seconds of plain walking/counter between patterns: random in [x, y], divided by the phase speed.")]
        public Vector2 restTime = new(0.9f, 1.6f);

        [Header("Damage")]
        public int slashDmg = 14;
        public int echoDmg = 12;
        public int dropDmg = 16;
        public int pillarDmg = 20;
        public int burstDmg = 22;
        public int flurryDmg = 12;

        /// <summary>Debug / training: the next pattern to run regardless of the bag (None = normal choice).</summary>
        [System.NonSerialized] public Pattern forceNext;

        public Enemy E { get; private set; }
        public Pattern Current => cur;

        Pattern cur, last;
        float t, rest = 1.2f;
        int step;               // per-pattern progress counter
        bool hidden;            // body sunk into the floor (Ink Dive): invisible
        bool untouchable;       // reads as "enter" to combat: blades and talismans pass through
        float floorY;
        const float QuakeEnd = 1.6f; // intro: the body breaks the surface (appear frame 14)
        float quakeGrit;             // intro: seconds until the next spray of ink grit

        // pattern scratch
        float targetX, rippleX;

        ShapeBatch g;
        readonly List<Echo> echoes = new();
        readonly List<Drop> drops = new();
        readonly List<RingWave> rings = new();
        Vortex vortex;
        readonly LateStep late;
        SpriteRenderer[] bodyRenderers;

        /// <summary>White echo afterimage (attack trails are only ever white = parry, or red = dodge).</summary>
        static readonly Color EchoWhite = new(0.93f, 0.93f, 0.96f, 0.55f);

        class Echo { public SpriteRenderer r, fx; public Vector2 feet; public int facing; public float delay, t; public bool red, warned, glinted, done; public Box box; }
        class Drop { public float x, gy, warn, t; public bool done; public bool big; }
        class RingWave { public Vector2 c; public float r0, r1, dur, t, band; public bool hitDone; }
        class Vortex { public float t, dur; public Vector2 c; }

        int IGameTick.TickOrder => TickOrder.Enemies - 1;   // before the Enemy's own AI
        int IRealTick.TickOrder => 801;                     // right after the Enemy draws (800)

        FinalBossBrain() { late = new LateStep(this); }

        float H => E ? E.H : 4.5f;
        static FxSystem Fx => World.Fx;
        static FxSystem FxTop => World.FxTop;
        float Sm => E ? E.SpeedMul() : 1f;
        int Phase => E ? E.Phase : 0;

        // ------------------------------------------------------------------ setup
        void Awake()
        {
            E = GetComponent<Enemy>();
            var go = new GameObject("FinalBossFx");
            go.transform.SetParent(transform, false);
            g = go.AddComponent<ShapeBatch>();
            g.SetSorting("FX", 5);
        }

        void OnEnable() { GameLoop.Register((IGameTick)this); GameLoop.Register((IRealTick)this); GameLoop.Register(late); }
        void OnDisable()
        {
            GameLoop.Unregister((IGameTick)this); GameLoop.Unregister((IRealTick)this); GameLoop.Unregister(late);
            if (World.Camera) World.Camera.ViewScaleTarget = 1f;
        }

        void OnDestroy()
        {
            foreach (var ec in echoes) { if (ec.r) Destroy(ec.r.gameObject); if (ec.fx) Destroy(ec.fx.gameObject); }
            echoes.Clear();
        }

        /// <summary>Called by the spawner. Intro = rise out of an ink mound before fighting.</summary>
        public void Begin(bool withIntro)
        {
            if (!E) E = GetComponent<Enemy>();
            floorY = E.Feet.y;
            rest = 0.8f;
            if (withIntro) StartPattern(Pattern.Intro);
        }

        // ------------------------------------------------------------------ main tick
        public void GameTick(float dt)
        {
            if (!E) return;
            E.FxTintOverride = null; // the atk1 patterns turn the slash art on again below
            if (E.State == "enter" && untouchable) E.State = PatternState; // undo the late-tick mask (see LateStep)
            UpdateHazards(dt);
            if (!E.Alive()) { EndPattern(false); return; }

            if (cur != Pattern.None)
            {
                if (E.State != PatternState) { EndPattern(false); }
                else
                {
                    t += dt;
                    E.Vx *= Mathf.Exp(-dt * 6);
                    switch (cur)
                    {
                        case Pattern.Intro: StepIntro(); break;
                        case Pattern.Echo: StepEcho(); break;
                        case Pattern.Rain: StepRain(); break;
                        case Pattern.Dive: StepDive(dt); break;
                        case Pattern.Vortex: StepVortex(dt); break;
                        case Pattern.Flurry: StepFlurry(); break;
                    }
                }
            }

            if (cur == Pattern.None && (E.State == "idle" || E.State == "move") && E.Engaged)
            {
                rest -= dt * Sm;
                var p = World.Player;
                if (rest <= 0 && p && !p.Dead && E.Motor.OnGround && !(World.Combat && World.Combat.Exec))
                {
                    var next = forceNext != Pattern.None ? forceNext : Choose(p);
                    forceNext = Pattern.None;
                    if (next != Pattern.None) StartPattern(next);
                }
            }
        }

        /// <summary>Runs after the Enemy AI: while sunk, the body reads as "enter" to combat (untouchable).</summary>
        sealed class LateStep : IGameTick
        {
            readonly FinalBossBrain b;
            public LateStep(FinalBossBrain b) { this.b = b; }
            public int TickOrder => Game.Core.TickOrder.Enemies + 1;
            public void GameTick(float dt)
            {
                if (b && b.E && b.untouchable && b.E.State == PatternState) b.E.State = "enter";
            }
        }

        Pattern Choose(Game.Player.PlayerController p)
        {
            float dist = Mathf.Abs(p.Feet.x - E.Feet.x);
            var opts = new List<(Pattern p, float w)>();
            bool p2 = Phase >= 1;
            opts.Add((Pattern.Echo, dist < 4.5f ? 3f : 0.8f));
            opts.Add((Pattern.Rain, dist > 3f ? 2.4f : 1.2f));
            opts.Add((Pattern.Dive, dist > 4f ? 2.6f : 1.2f));
            if (p2)
            {
                opts.Add((Pattern.Vortex, dist > 2.5f ? 2.4f : 1.4f));
                opts.Add((Pattern.Flurry, dist < 4f ? 3f : 0.8f));
            }
            float sum = 0;
            foreach (var o in opts) sum += o.p == last ? o.w * 0.15f : o.w;
            float r = Random.value * sum;
            foreach (var o in opts) { r -= o.p == last ? o.w * 0.15f : o.w; if (r <= 0) return o.p; }
            return opts[0].p;
        }

        void StartPattern(Pattern pt)
        {
            cur = pt; t = 0; step = 0; finRedAt = -1;
            if (pt != Pattern.Intro) last = pt;
            FacePlayer();
            E.Vx = 0;
            E.Set(PatternState);
            World.Telemetry("finalBossPattern", "{\"p\":\"" + pt + "\"}");
            switch (pt)
            {
                case Pattern.Intro:
                    untouchable = true;
                    break;
                case Pattern.Rain:
                case Pattern.Vortex:
                    RedWarn(Top(), pt == Pattern.Rain ? 0.6f : 0.9f);
                    break;
            }
        }

        void EndPattern(bool clean)
        {
            if (cur == Pattern.None) return;
            hidden = false;
            if (untouchable)
            {
                untouchable = false;
                if (E && E.State == "enter") E.State = PatternState;
            }
            vortex = null;
            cur = Pattern.None;
            rest = (restTime.x + Random.value * (restTime.y - restTime.x)) * (Phase >= 1 ? 0.8f : 1f);
            if (clean && E && E.State == PatternState) { E.Set("idle"); E.Cd = 0.4f; }
        }

        // ------------------------------------------------------------------ helpers
        void Anim(string anim, float frame) { if (E.Sprite) E.Sprite.Set(anim, frame); }

        /// <summary>Piecewise-linear frame curve: keys are (time, frame).</summary>
        static float Curve(float time, params Vector2[] keys)
        {
            if (time <= keys[0].x) return keys[0].y;
            for (int i = 1; i < keys.Length; i++)
                if (time <= keys[i].x) return Mathf.Lerp(keys[i - 1].y, keys[i].y, (time - keys[i - 1].x) / Mathf.Max(1e-4f, keys[i].x - keys[i - 1].x));
            return keys[keys.Length - 1].y;
        }

        void FacePlayer()
        {
            var p = World.Player;
            if (!p) return;
            float dx = p.Feet.x - E.Feet.x;
            if (Mathf.Abs(dx) > 0.06f) E.Facing = dx > 0 ? 1 : -1;
        }

        Vector2 Top() => E.Feet + new Vector2(E.Facing * H * 0.25f, H * 0.95f);
        Vector2 Front(float f = 0.6f) => E.Feet + new Vector2(E.Facing * H * f, H * 0.55f);

        void Glint(Vector2 at) { Sfx.Glint(); if (FxTop) FxTop.Star(at, 0.42f * H / 1.4f, Color.white, 0.24f); World.Telemetry("glint", "{\"kind\":\"finalboss\",\"lead\":0.22}"); }

        /// <summary>Seconds until the next red hit lands (for test bots and tuning), or +inf.</summary>
        public float NextRedIn
        {
            get
            {
                float best = float.PositiveInfinity;
                foreach (var d in drops) if (!d.done) best = Mathf.Min(best, d.warn - d.t);
                foreach (var ec in echoes) if (ec.red && !ec.done) best = Mathf.Min(best, ec.delay - ec.t);
                foreach (var r in rings) if (!r.hitDone && r.t < r.dur) best = Mathf.Min(best, 0f);
                if (cur == Pattern.Rain && finRedAt > t) best = Mathf.Min(best, finRedAt - t);
                if (cur == Pattern.Dive && step == 2) best = Mathf.Min(best, diveEruptAt - t);
                if (cur == Pattern.Vortex) { float at = VortexRaise + VortexPull + VortexSlam; if (t < at) best = Mathf.Min(best, at - t); }
                if (cur == Pattern.Flurry) { float at = FlurryCuts[FlurryRed] / Sm; if (t < at) best = Mathf.Min(best, at - t); }
                return best;
            }
        }
        void RedWarn(Vector2 at, float lead) { Sfx.Drum(); if (FxTop) FxTop.RedWarn(at, lead, H / 1.4f); }

        /// <summary>Did crossing <paramref name="mark"/> happen during this tick?</summary>
        bool Cross(float mark, float dt) => t >= mark && t - dt < mark;
        bool Cross(float mark) => Cross(mark, GameClock.Dt);

        /// <summary>
        /// Resolve one strike against the player through the shared combat rules.
        /// <paramref name="chain"/> = a mid-combo hit: a parry builds the seal gauge but does not stagger.
        /// </summary>
        string Strike(Box box, bool red, int dmg, float fromX, bool chain, bool echo = false)
        {
            var p = World.Player;
            if (!p || p.Dead || !World.Combat || !box.Overlaps(p.HurtBox())) return null;
            string r = World.Combat.EnemyHitsPlayer(chain ? null : E, red, dmg, fromX, null);
            if (r == "parry" && chain && E.Alive())
            {
                E.Flash = 1;
                E.AddHit(1); // a third of a talisman: a whole chain parried is worth about one plain parry
                _ = echo;
            }
            return r;
        }

        Box SlashBox(Vector2 feet, int facing, float reachMul = 1f) =>
            Box.FromFeet(feet, facing, -0.15f * H, 0.98f * H * reachMul, 0f, 0.95f * H);

        void SlashFx(Vector2 feet, int facing, bool red)
        {
            var c = feet + new Vector2(facing * H * 0.35f, H * 0.45f);
            var col = red ? Palette.Red : Color.white;
            if (FxTop) FxTop.Slash(c, facing, H * 0.62f, 1.9f, -0.5f, col, 0.1f, 0.18f);
            if (Fx) Fx.Directional(feet + new Vector2(facing * H * 0.7f, 0.05f), 10, col, facing, 0.8f, 4f, PartKind.Ink, new PartOpts(size: 0.06f, grav: -8f, max: 0.5f));
            Sfx.Swing(true, true);
            World.Shake(red ? 0.05f : 0.03f, 0.1f);
        }

        void Lunge(float speed) => E.Vx = E.Facing * speed;

        // ------------------------------------------------------------------ Intro: rise out of an ink mound
        void StepIntro()
        {
            // appear 0-8 the mound draws in, 9-14 the body climbs out, 15-23 stands up
            Anim("appear", Curve(t, new Vector2(0, 0), new Vector2(0.9f, 8), new Vector2(1.6f, 14), new Vector2(2.4f, 23)));
            if (untouchable && t >= 1.0f) untouchable = false; // touchable once it is out of the ink
            // earthquake: the ground trembles harder and harder while the mound draws in and the body
            // climbs out, kicking up ink grit on both sides, then one heavy jolt as it breaks the surface
            if (Cross(0.02f)) Sfx.Rumble(1.7f);
            if (t < QuakeEnd)
            {
                float q = Mathf.SmoothStep(0f, 1f, t / QuakeEnd);
                World.Shake(0.05f + 0.13f * q, 0.12f);
                quakeGrit -= GameClock.Dt;
                if (quakeGrit <= 0 && Fx)
                {
                    quakeGrit = Mathf.Lerp(0.1f, 0.03f, q);
                    float side = Random.value < 0.5f ? -1f : 1f;
                    Fx.Burst(E.Feet + new Vector2(side * H * Random.Range(0.1f, 0.9f), 0.04f), 4 + (int)(q * 6), Palette.Ink,
                        1.8f + 3.2f * q, PartKind.Ink, new PartOpts(size: 0.05f + 0.05f * q, grav: -10f, max: 0.6f));
                }
            }
            if (Cross(QuakeEnd))
            {
                World.Shake(0.3f, 0.55f); Sfx.Knot(); Sfx.Drum();
                if (Fx) Fx.Burst(E.Feet + new Vector2(0, 0.3f), 40, Palette.Ink, 4.5f, PartKind.Ink, new PartOpts(size: 0.09f, grav: -6f, max: 0.9f));
                if (FxTop) FxTop.Ring(E.Feet + new Vector2(0, 0.2f), 0.4f, H * 1.4f, Palette.Ink, 0.6f, 0.08f, 0.35f);
            }
            if (t >= 2.6f) EndPattern(true);
        }

        // ------------------------------------------------------------------ 잔상 삼연격 Echo
        // atk1 is a three-cut sheet: cuts land on frames 7, 12 and 19.
        static readonly float[] EchoCuts = { 0.75f, 1.2f, 1.85f };
        static readonly int[] EchoFrames = { 7, 12, 19 };
        /// <summary>Seconds from the third cut to its echo's strike (also the red warning's lead in phase 2).</summary>
        const float EchoLastDelay = 0.4f;

        void StepEcho()
        {
            float sm = Sm;
            float tt = t * sm;
            Anim("atk1", Curve(tt, new Vector2(0, 0), new Vector2(0.75f, 7), new Vector2(0.9f, 9), new Vector2(1.2f, 12), new Vector2(1.4f, 14), new Vector2(1.85f, 19), new Vector2(2.5f, 21)));
            E.FxTintOverride = Color.white; // the boss's own three cuts are white
            for (int i = 0; i < 3; i++)
            {
                float cut = EchoCuts[i] / sm;
                if (Cross(cut - 0.22f)) { FacePlayer(); Glint(Front(0.7f)); }
                if (Cross(cut))
                {
                    Lunge(i == 2 ? 3.2f : 2.2f);
                    var feet = E.Feet;
                    SlashFx(feet, E.Facing, false);
                    Strike(SlashBox(feet, E.Facing), false, slashDmg, feet.x, chain: i < 2);
                    bool redEcho = Phase >= 1 && i == 2;
                    // the last echo follows its cut sooner, so it chains on instead of trailing after a pause
                    // (phase 1: 0.7 s left a 0.65 s gap after the previous strike; now about 0.35 s)
                    float delay = i == 2 ? EchoLastDelay : Phase >= 1 ? 0.55f : 0.7f;
                    SpawnEcho(feet, E.Facing, delay, redEcho);
                    if (E.State != PatternState) return; // the last cut was parried: staggered
                }
            }
            if (tt >= 2.9f) EndPattern(true);
        }

        void SpawnEcho(Vector2 feet, int facing, float delay, bool red)
        {
            if (!E.Sprite) return;
            var r = E.Sprite.Snapshot(red ? new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, 0.45f) : EchoWhite);
            r.sortingOrder -= 4;
            // the cut's slash art, hidden until the echo strikes (then white, or dyed red for a red echo)
            var fx = E.Sprite.SnapshotFx(Color.clear);
            if (fx) fx.sortingOrder = r.sortingOrder + 1;
            echoes.Add(new Echo { r = r, fx = fx, feet = feet, facing = facing, delay = delay, red = red, box = SlashBox(feet, facing) });
        }

        // ------------------------------------------------------------------ 묵우 Ink Rain
        void StepRain()
        {
            int n = Phase >= 1 ? 6 : 4;
            float gap = Phase >= 1 ? 0.36f : 0.45f;
            float first = 0.6f;
            // raise the weapon (atk2 0-10) and hold it high while the ink falls
            Anim("atk2", t < first ? Mathf.Lerp(0, 10, t / first) : 10 + Mathf.PingPong(t * 4, 0.9f));
            var p = World.Player;
            while (step < n && t >= first + step * gap)
            {
                float x = p ? p.Feet.x + Mathf.Clamp(p.Motor.Vx, -4, 4) * 0.25f : E.Feet.x;
                x = Mathf.Clamp(x, World.Bounds.min + 0.4f, World.Bounds.max - 0.4f);
                float gy = LevelQuery.FloorBelow(new Vector2(x, (p ? p.Feet.y : floorY) + 1f)) ?? floorY;
                drops.Add(new Drop { x = x, gy = gy, warn = 0.85f, big = Phase >= 1 && step == n - 1 });
                step++;
            }
            float end = first + (n - 1) * gap + 0.95f;
            if (t < end) return;
            RainFinisher(end);
        }

        // 묵우 마무리: a slam to one side, then turning to slam the other side. Which side goes first and
        // which slam is red (the other is white) are both random, rolled when the rain stops.
        const float FinWind1 = 0.6f, FinHold = 0.3f, FinWind2 = 0.5f, FinRecover = 0.5f;
        int finSide1;            // world direction of the first slam (-1 left, +1 right)
        bool finRedFirst;
        float finRedAt = -1;     // pattern time of the red slam (for NextRedIn)

        float FinHit1(float end) => end + FinWind1 / Sm;
        float FinStart2(float end) => FinHit1(end) + FinHold;
        float FinHit2(float end) => FinStart2(end) + FinWind2 / Sm;

        void RainFinisher(float end)
        {
            if (Cross(end))
            {
                finSide1 = Random.value < 0.5f ? -1 : 1;
                finRedFirst = Random.value < 0.5f;
                finRedAt = finRedFirst ? FinHit1(end) : FinHit2(end);
            }
            float hit1 = FinHit1(end), start2 = FinStart2(end), hit2 = FinHit2(end), rec = hit2 + FinHold;
            if (t < hit1) RainSlamWind(end, hit1, finSide1, finRedFirst);
            else if (t < start2) { Anim("atk2", Mathf.Lerp(15, 17.99f, (t - hit1) / FinHold)); E.FxTintOverride = finRedFirst ? Palette.Red : Color.white; }
            else if (t < hit2) RainSlamWind(start2, hit2, -finSide1, !finRedFirst);
            else if (t < rec) { Anim("atk2", Mathf.Lerp(15, 17.99f, (t - hit2) / FinHold)); E.FxTintOverride = finRedFirst ? Color.white : Palette.Red; }
            else Anim("atk2", Mathf.Lerp(32, 38, Mathf.Min(1, (t - rec) / FinRecover)));

            if (Cross(hit1)) RainSlam(finSide1, finRedFirst, last: false);
            if (E.State != PatternState) return;
            if (Cross(hit2)) RainSlam(-finSide1, !finRedFirst, last: true);
            if (t >= rec + FinRecover) EndPattern(true);
        }

        /// <summary>Turn to <paramref name="side"/>, raise for the slam (atk2 10-14) and telegraph it.</summary>
        void RainSlamWind(float start, float hit, int side, bool red)
        {
            if (Cross(start))
            {
                E.Facing = side;
                if (red) RedWarn(Front(0.6f), hit - start);
            }
            if (!red && Cross(hit - 0.22f)) Glint(Front(0.7f));
            Anim("atk2", Mathf.Lerp(10, 14.99f, Mathf.InverseLerp(start, hit, t)));
        }

        /// <summary>
        /// The slam itself (atk2 frame 15, the ink arc in front). The first slam never staggers when parried
        /// (so the second one still comes); a parried white second slam staggers as usual.
        /// </summary>
        void RainSlam(int side, bool red, bool last)
        {
            E.Facing = side;
            var feet = E.Feet;
            SlashFx(feet, side, red);
            if (Fx) Fx.Burst(feet + new Vector2(side * H * 0.75f, 0.1f), 16, red ? Palette.Red : Color.white, 3.5f, PartKind.Ink, new PartOpts(size: 0.07f, grav: -9f, max: 0.6f));
            World.Shake(red ? 0.07f : 0.04f, 0.15f);
            var box = Box.FromFeet(feet, side, -0.2f * H, 1.05f * H, 0f, 0.9f * H);
            Strike(box, red, red ? dropDmg + 4 : slashDmg, feet.x, chain: !last && !red);
        }

        // ------------------------------------------------------------------ 먹물 잠행 Ink Dive
        const float DiveSink = 0.7f, DiveHuntMax = 1.1f, DiveWarn = 0.6f, DiveRise = 0.8f;
        float diveLockAt, diveEruptAt;
        float pillarT = -1, pillarX;   // the eruption's ink spike (drawn for PillarLife seconds)
        const float PillarLife = 0.5f;

        void StepDive(float dt)
        {
            var p = World.Player;
            if (step == 0)
            {
                // melt into a puddle (death 4-10)
                Anim("death", Mathf.Lerp(3, 10, Mathf.Min(1, t / DiveSink)));
                if (t >= DiveSink)
                {
                    step = 1; hidden = untouchable = true; rippleX = E.Feet.x;
                    if (Fx) Fx.Burst(E.Feet, 14, Palette.Ink, 2.2f, PartKind.Ink, new PartOpts(size: 0.06f, grav: -5f, max: 0.5f));
                }
                return;
            }
            if (step == 1)
            {
                // the ripple hunts the player along the floor
                float tx = p ? p.Feet.x : rippleX;
                rippleX = Mathf.MoveTowards(rippleX, tx, 6.5f * Sm * dt);
                if (Fx && Random.value < 0.5f) Fx.Burst(new Vector2(rippleX, floorY + 0.03f), 1, Palette.Ink, 1.2f, PartKind.Ink, new PartOpts(size: 0.07f, grav: 0.5f, max: 0.4f));
                if (Mathf.Abs(rippleX - tx) < 0.15f || t >= DiveSink + DiveHuntMax)
                {
                    step = 2; targetX = Mathf.Clamp(rippleX, World.Bounds.min + 0.8f, World.Bounds.max - 0.8f);
                    diveLockAt = t; diveEruptAt = t + DiveWarn / Sm;
                    RedWarn(new Vector2(targetX, floorY + 1.4f), DiveWarn / Sm);
                }
                return;
            }
            if (step == 2)
            {
                if (t >= diveEruptAt)
                {
                    step = 3;
                    // red pillar
                    var box = new Box(targetX - 0.65f, floorY - 0.2f, 1.3f, 3.2f);
                    Strike(box, true, pillarDmg, targetX, chain: false);
                    World.Shake(0.09f, 0.3f); Sfx.Hit(true);
                    if (Fx) Fx.Burst(new Vector2(targetX, floorY + 0.2f), 30, Palette.Red, 5f, PartKind.Ink, new PartOpts(size: 0.08f, grav: -9f, max: 0.9f));
                    pillarT = 0; pillarX = targetX;
                    // rise beside the pillar, facing the player
                    float side = p && p.Feet.x < targetX ? 1 : -1;
                    float bx = Mathf.Clamp(targetX + side * 0.9f, World.Bounds.min + 0.6f, World.Bounds.max - 0.6f);
                    E.Motor.Teleport(new Vector2(bx, floorY));
                    FacePlayer();
                    hidden = false; // rising: seen, still untouchable for a moment
                    diveLockAt = t;
                }
                return;
            }
            float since = t - diveLockAt;
            if (step == 3)
            {
                Anim("appear", Mathf.Lerp(9, 23, Mathf.Min(1, since / (DiveRise / Sm))));
                if (since > 0.3f && untouchable) untouchable = false;
                if (since >= DiveRise / Sm) { step = 4; diveLockAt = t; }
                return;
            }
            if (step == 4)
            {
                // instant answer: a white cut straight out of the rise
                const float wind = 0.42f;
                Anim("atk1", Mathf.Lerp(3, 6.99f, Mathf.Min(1, since / wind))); // raise (3-6); the cut frame 7 lands with the strike
                E.FxTintOverride = Color.white;
                if (Cross(diveLockAt + wind - 0.22f)) { FacePlayer(); Glint(Front(0.7f)); }
                if (since >= wind)
                {
                    step = 5; diveLockAt = t;
                    Lunge(3.4f);
                    SlashFx(E.Feet, E.Facing, false);
                    Strike(SlashBox(E.Feet, E.Facing, 1.1f), false, slashDmg, E.Feet.x, chain: false);
                }
                return;
            }
            // the cut: hold frame 7 so its slash reads, then stay down with the weapon driven into the ground (8: the
            // recovery reads as deliberate), lift it (9, a passing frame: it is mid-motion) and stand up through the
            // windup frames backwards (2-1-0, arms hanging; 0 is the idle pose). 10-21 belong to the other cuts
            // (their raises, arcs, the big cut's ground splash, and 21's crossed claws without the brush): skipped.
            // Same 0.9 s as before, so the opening after the cut does not change.
            Anim("atk1", since < 0.1f ? 7 : since < 0.5f ? 8 : since < 0.6f ? 9 : since < 0.7f ? 2 : since < 0.8f ? 1 : 0);
            E.FxTintOverride = Color.white;
            if (since >= 0.9f) EndPattern(true);
        }

        // ------------------------------------------------------------------ 흡묵 Vortex (phase 2)
        const float VortexRaise = 0.9f, VortexPull = 1.5f, VortexSlam = 0.28f;
        /// <summary>After a slam: 15→17 takes this long, then the get-up starts at once.</summary>
        const float SlamSettle = 0.3f, VortexGetUp = 0.8f;

        void StepVortex(float dt)
        {
            float pullEnd = VortexRaise + VortexPull;
            if (t < VortexRaise) Anim("atk2", Mathf.Lerp(0, 10, t / VortexRaise));
            else if (t < pullEnd) Anim("atk2", 10 + Mathf.PingPong(t * 5, 0.9f));
            else if (t < pullEnd + VortexSlam) Anim("atk2", Mathf.Lerp(11, 15, (t - pullEnd) / VortexSlam));
            else
            {
                // after the slam: 15-17 (weapon in the ground in front), then straight into getting up (32-38).
                // No hold: 17, 30 and 31 are near-identical bent poses, so holding or playing them reads as a freeze.
                // Frame 19 is a strike behind and 20-29 the back-and-forth sweeps: skipped on purpose.
                float after = t - pullEnd - VortexSlam;
                if (after < SlamSettle) { Anim("atk2", Mathf.Lerp(15, 17.99f, after / SlamSettle)); E.FxTintOverride = Palette.Red; }
                else Anim("atk2", Mathf.Lerp(32, 38, Mathf.Min(1, (after - SlamSettle) / VortexGetUp)));
            }

            var c = E.Feet;
            if (t >= VortexRaise * 0.6f && t < pullEnd)
            {
                vortex ??= new Vortex { dur = pullEnd - VortexRaise * 0.6f };
                vortex.t += dt; vortex.c = c + new Vector2(0, H * 0.5f);
                Pull(c, 2.1f, 7.5f, dt);
            }
            else vortex = null;

            if (Cross(pullEnd + VortexSlam - 0.25f)) RedWarn(c + new Vector2(0, H * 0.6f), 0.25f);
            if (Cross(pullEnd + VortexSlam))
            {
                // inner burst, then a ring that runs outward: inside the burst dodge it, outside dodge the ring
                var box = new Box(c.x - 2.4f, c.y - 0.2f, 4.8f, H * 1.1f);
                Strike(box, true, burstDmg, c.x, chain: false);
                World.Shake(0.12f, 0.35f); Sfx.Knot();
                if (FxTop) FxTop.Ring(c + new Vector2(0, 0.6f), 0.4f, 2.6f, Palette.Red, 0.35f, 0.12f, 0.45f);
                if (Fx) Fx.Burst(c + new Vector2(0, 0.4f), 36, Palette.Red, 6f, PartKind.Ink, new PartOpts(size: 0.08f, grav: -7f, max: 0.9f));
                rings.Add(new RingWave { c = c, r0 = 2.4f, r1 = 5.2f, dur = 0.45f, band = 0.45f });
            }
            if (t >= pullEnd + VortexSlam + SlamSettle + VortexGetUp + 0.1f) EndPattern(true);
        }

        /// <summary>Drag the player toward <paramref name="c"/> (u/s); they can walk out slowly or dash out.</summary>
        void Pull(Vector2 c, float speed, float range, float dt)
        {
            var p = World.Player;
            if (!p || p.Dead || p.State == "execute") return;
            float dx = c.x - p.Feet.x;
            if (Mathf.Abs(dx) < 0.5f || Mathf.Abs(dx) > range || Mathf.Abs(p.Feet.y - c.y) > 3f) return;
            int d = dx > 0 ? 1 : -1;
            float step = d * speed * dt;
            // never through walls
            var size = new Vector2(p.Motor.width * 0.9f, p.Motor.height * 0.8f);
            var from = p.Feet + new Vector2(0, p.Motor.height * 0.5f + 0.08f);
            if (Physics2D.BoxCast(from, size, 0, new Vector2(d, 0), Mathf.Abs(step) + 0.02f, LayerMask.GetMask("Ground"))) return;
            p.Motor.Teleport(p.Feet + new Vector2(step, 0), false);
        }

        // ------------------------------------------------------------------ 난도 Flurry (phase 2)
        // strike times (seconds at phase speed 1) and which atk1 cut pose each one uses
        static readonly float[] FlurryCuts = { 0.55f, 0.95f, 1.2f, 1.95f, 2.3f };
        static readonly int[] FlurryPose = { 7, 12, 7, 19, 12 };
        const int FlurryRed = 3;

        void StepFlurry()
        {
            float sm = Sm, tt = t * sm;
            // pose: raised before each cut, the cut frame on it, the follow-through just after
            int k = 0;
            while (k < FlurryCuts.Length - 1 && tt > FlurryCuts[k] + 0.1f) k++;
            float cut = FlurryCuts[k], prev = k > 0 ? FlurryCuts[k - 1] + 0.1f : 0f;
            int pose = FlurryPose[k];
            if (tt < cut) Anim("atk1", Mathf.Lerp(pose == 7 ? 3 : pose - 2, pose - 0.01f, Mathf.InverseLerp(prev, cut, tt)));
            else if (tt < cut + 0.1f) Anim("atk1", tt < cut + 0.05f ? pose : pose + 1); // the cut frame (with its slash art), then follow-through
            else
            {
                // last follow-through: hold it, then the landing splash and recovery (20-21); the frames in
                // between belong to the other cuts, whose arcs are painted in black ink on the body
                float ft = Mathf.Min(1, (tt - cut - 0.1f) / 0.7f);
                Anim("atk1", ft < 0.4f ? pose + 1 : Mathf.Lerp(20, 21.99f, (ft - 0.4f) / 0.6f));
            }
            // the slash art (and the trail ink) is white, or dyed red on the red cut
            E.FxTintOverride = k == FlurryRed ? Palette.Red : Color.white;

            for (int i = 0; i < FlurryCuts.Length; i++)
            {
                float at = FlurryCuts[i] / sm;
                bool red = i == FlurryRed;
                if (red && Cross(at - 0.6f / sm)) { FacePlayer(); RedWarn(Front(0.7f), 0.6f / sm); }
                if (!red && Cross(at - 0.22f)) { FacePlayer(); Glint(Front(0.7f)); }
                if (Cross(at))
                {
                    Lunge(red ? 4.2f : 2.4f);
                    var feet = E.Feet;
                    SlashFx(feet, E.Facing, red);
                    bool lastCut = i == FlurryCuts.Length - 1;
                    Strike(SlashBox(feet, E.Facing, red ? 1.15f : 1f), red, red ? flurryDmg + 6 : flurryDmg, feet.x, chain: !lastCut && !red);
                    if (E.State != PatternState) return;
                }
            }
            if (tt >= FlurryCuts[FlurryCuts.Length - 1] + 0.9f) EndPattern(true);
        }

        // ------------------------------------------------------------------ hazards (keep running between patterns)
        void UpdateHazards(float dt)
        {
            var p = World.Player;
            if (pillarT >= 0) { pillarT += dt; if (pillarT > PillarLife) pillarT = -1; }
            for (int i = echoes.Count - 1; i >= 0; i--)
            {
                var ec = echoes[i];
                ec.t += dt;
                if (!ec.done)
                {
                    if (ec.red && !ec.warned) { ec.warned = true; RedWarn(ec.feet + new Vector2(ec.facing * H * 0.6f, H * 0.6f), ec.delay); }
                    if (!ec.red && !ec.glinted && ec.t >= ec.delay - 0.22f) { ec.glinted = true; Glint(ec.feet + new Vector2(ec.facing * H * 0.7f, H * 0.55f)); }
                    if (ec.t >= ec.delay)
                    {
                        ec.done = true;
                        SlashFx(ec.feet, ec.facing, ec.red);
                        Strike(ec.box, ec.red, echoDmg, ec.feet.x, chain: true, echo: true);
                    }
                }
                if (ec.r)
                {
                    // fade in, flash just before the strike, dissolve after it
                    var c = ec.red ? Palette.Red : EchoWhite;
                    float a = ec.done ? Mathf.Max(0, 0.6f - (ec.t - ec.delay) * 2.5f)
                        : Mathf.Lerp(0.15f, ec.red ? 0.75f : 0.65f, ec.t / ec.delay);
                    if (!ec.done && ec.delay - ec.t < 0.12f) c = ec.red ? new Color(1f, 0.55f, 0.55f) : Color.white;
                    ec.r.color = new Color(c.r, c.g, c.b, a);
                }
                if (ec.fx)
                {
                    var c = ec.red ? Palette.Red : Color.white;
                    ec.fx.color = new Color(c.r, c.g, c.b, ec.done ? Mathf.Max(0, 1f - (ec.t - ec.delay) * 3.3f) : 0f);
                }
                if (ec.done && ec.t > ec.delay + 0.3f)
                {
                    if (ec.r) Destroy(ec.r.gameObject);
                    if (ec.fx) Destroy(ec.fx.gameObject);
                    echoes.RemoveAt(i);
                }
            }

            for (int i = drops.Count - 1; i >= 0; i--)
            {
                var d = drops[i];
                d.t += dt;
                if (!d.done && d.t >= d.warn)
                {
                    d.done = true;
                    float w = d.big ? 1.1f : 0.55f;
                    Strike(new Box(d.x - w, d.gy - 0.2f, w * 2, 2.2f), true, dropDmg, d.x, chain: false);
                    World.Shake(d.big ? 0.07f : 0.035f, 0.12f);
                    Sfx.Hit(d.big);
                    if (Fx) Fx.Burst(new Vector2(d.x, d.gy + 0.05f), d.big ? 26 : 14, Palette.Red, d.big ? 4.5f : 3f, PartKind.Ink, new PartOpts(size: 0.07f, grav: -9f, max: 0.6f));
                }
                if (d.t > d.warn + 0.5f) drops.RemoveAt(i);
            }

            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i];
                r.t += dt;
                float rad = Mathf.Lerp(r.r0, r.r1, Mathf.Min(1, r.t / r.dur));
                if (!r.hitDone && p && !p.Dead)
                {
                    float dx = Mathf.Abs(p.Feet.x - r.c.x);
                    bool onFront = dx > rad - r.band && dx < rad + 0.15f && p.Feet.y < r.c.y + 1.2f && p.Feet.y > r.c.y - 0.4f;
                    if (onFront && World.Combat)
                    {
                        r.hitDone = true;
                        World.Combat.EnemyHitsPlayer(E, true, burstDmg - 6, r.c.x + Mathf.Sign(p.Feet.x - r.c.x) * (rad - 0.3f), null);
                    }
                }
                if (r.t > r.dur + 0.2f) rings.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------------ drawing (real time)
        public void RealTick(float dtR)
        {
            // the boss is too big for the normal view: pull the camera back while it stands (eases back once it is killed)
            if (World.Camera) World.Camera.ViewScaleTarget = E && !E.Removed ? FinalBossSpawner.CameraView : 1f;
            if (!E || !g) return;
            // hide the body while it is under the floor (the Enemy drew it at 800)
            if (hidden)
            {
                bodyRenderers ??= E.Sprite ? E.Sprite.GetComponentsInChildren<SpriteRenderer>(true) : new SpriteRenderer[0];
                foreach (var r in bodyRenderers) if (r) r.enabled = false;
                if (E.Deco) { E.Deco.Clear(); E.Deco.Flush(); }
            }
            g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            g.transform.localScale = Vector3.one;
            g.Clear();
            float real = GameClock.Real;

            // the ripple hunting under the floor, and the pillar warning
            if (cur == Pattern.Dive && step == 1)
            {
                g.Ellipse(new Vector2(rippleX, floorY + 0.03f), 0.55f, 0.09f, new Color(0.03f, 0.03f, 0.04f, 0.9f));
                g.Arc(new Vector2(rippleX, floorY + 0.03f), 0.75f + Mathf.Sin(real * 18) * 0.1f, 0, Mathf.PI, 0.03f, new Color(0, 0, 0, 0.6f), 0.15f);
            }
            if (cur == Pattern.Dive && step == 2)
            {
                float a = 0.35f + Mathf.Sin(real * 30) * 0.2f;
                g.Ellipse(new Vector2(targetX, floorY + 0.03f), 0.7f, 0.12f, new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, a));
                g.Rect(targetX - 0.65f, floorY, 1.3f, 3.2f, new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, 0.08f));
            }

            if (pillarT >= 0)
            {
                // red spike shooting out of the floor (dark red body, bright core), side spikes, then sinking back
                float k = pillarT / PillarLife;
                float h = 3.3f * (k < 0.2f ? k / 0.2f : 1f) * (k > 0.6f ? 1f - (k - 0.6f) / 0.4f * 0.7f : 1f);
                float a = k > 0.6f ? 1f - (k - 0.6f) / 0.4f : 1f;
                var ink = new Color(Palette.RedDark.r, Palette.RedDark.g, Palette.RedDark.b, a);
                var red = new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, 0.9f * a);
                g.Tri(new Vector2(pillarX - 0.55f, floorY), new Vector2(pillarX + 0.55f, floorY), new Vector2(pillarX + 0.05f, floorY + h), ink);
                g.Tri(new Vector2(pillarX - 0.18f, floorY), new Vector2(pillarX + 0.18f, floorY), new Vector2(pillarX, floorY + h * 0.82f), red);
                foreach (int s in new[] { -1, 1 })
                {
                    float sx = pillarX + s * 0.55f;
                    g.Tri(new Vector2(sx - 0.22f, floorY), new Vector2(sx + 0.22f, floorY), new Vector2(sx + s * 0.25f, floorY + h * 0.42f), ink);
                    g.Tri(new Vector2(sx - 0.08f, floorY), new Vector2(sx + 0.08f, floorY), new Vector2(sx + s * 0.18f, floorY + h * 0.3f), red);
                }
            }

            foreach (var d in drops)
            {
                if (!d.done)
                {
                    float k = d.t / d.warn, w = d.big ? 1.1f : 0.55f;
                    float a = 0.25f + Mathf.Sin(real * 30) * 0.15f;
                    g.Ellipse(new Vector2(d.x, d.gy + 0.02f), w * (0.4f + 0.6f * k), 0.09f, new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, a + 0.2f * k));
                    if (k > 0.55f)
                    {
                        // the drop falls in the last part of the warning
                        float f = (k - 0.55f) / 0.45f;
                        float y = Mathf.Lerp(d.gy + 6f, d.gy, f * f);
                        g.Line(new Vector2(d.x, y + 0.9f), new Vector2(d.x, y), (d.big ? 0.32f : 0.16f), new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, 0.95f));
                        g.Circle(new Vector2(d.x, y), d.big ? 0.22f : 0.12f, Palette.Red, 12);
                    }
                }
                else
                {
                    float f = Mathf.Clamp01((d.t - d.warn) / 0.5f);
                    g.Ellipse(new Vector2(d.x, d.gy + 0.02f), (d.big ? 1.3f : 0.7f) * (1 + f * 0.3f), 0.1f, new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, 0.9f * (1 - f)));
                }
            }

            foreach (var r in rings)
            {
                float rad = Mathf.Lerp(r.r0, r.r1, Mathf.Min(1, r.t / r.dur));
                float a = r.t < r.dur ? 0.9f : Mathf.Max(0, 0.9f - (r.t - r.dur) * 4.5f);
                foreach (int s in new[] { -1, 1 })
                {
                    float x = r.c.x + s * rad;
                    g.Tri(new Vector2(x - 0.28f, r.c.y), new Vector2(x + 0.28f, r.c.y), new Vector2(x + s * 0.12f, r.c.y + 0.9f), new Color(Palette.RedDark.r, Palette.RedDark.g, Palette.RedDark.b, a));
                    g.Tri(new Vector2(x - 0.13f, r.c.y), new Vector2(x + 0.13f, r.c.y), new Vector2(x + s * 0.06f, r.c.y + 0.6f), new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, a * 0.9f));
                }
                g.Arc(r.c, rad, 0, Mathf.PI, 0.05f, new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, a * 0.35f), 0.35f);
            }

            if (vortex != null)
            {
                // red streaks spiralling in toward the boss (the pull leads into the red burst)
                float k = Mathf.Min(1, vortex.t / 0.3f);
                for (int i = 0; i < 10; i++)
                {
                    float ang = i * Mathf.PI * 2 / 10 + real * 3.2f;
                    float rr = 3.6f - Mathf.Repeat(real * 2.6f + i * 0.37f, 3f);
                    var a0 = vortex.c + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang) * 0.45f) * rr;
                    var a1 = vortex.c + new Vector2(Mathf.Cos(ang + 0.5f), Mathf.Sin(ang + 0.5f) * 0.45f) * (rr - 0.5f);
                    g.Line(a0, a1, 0.05f, new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, 0.6f * k));
                }
                g.Arc(vortex.c, 1.1f + Mathf.Sin(real * 12) * 0.08f, 0, Mathf.PI * 2, 0.04f, new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, 0.45f * k), 0.45f);
            }
            g.Flush();
        }
    }
}
