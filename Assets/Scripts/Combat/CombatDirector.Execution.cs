using System.Collections.Generic;
using UnityEngine;
using Game.Core;
using Game.Enemies;

namespace Game.Combat
{
    // Execution cinematic (prototype tryExecute / startExecution / updateExec / finishExec and the
    // overlay part of drawAll). Game time stops (GameClock.Cinematic) and this runs on real time:
    // the player dashes through the sealed target, the camera frames the pair and zooms, the world
    // goes black except the pair and FxTop, a red cut line grows across the target, then the
    // player heals and the target dies (or a boss loses a knot and stands up again).
    public partial class CombatDirector
    {
        class ExecState
        {
            public Enemy e;
            public float t, dur, fromX, ang;
            public bool final, knot, done;
            public int side, frame;
        }

        ExecState exec;

        /// <summary>True while the execution cinematic plays.</summary>
        public bool Exec => exec != null;
        /// <summary>The enemy being executed, or null.</summary>
        public Enemy ExecTarget => exec?.e;

        // the overlay covers every world layer; the pair and FxTop are lifted above it
        const string OverlayLayer = "Foreground";
        const int OverlayOrder = 30000, PlayerLift = 30100, EnemyLift = 30300, FxTopLift = 32000;

        /// <summary>Start an execution on the nearest sealed enemy in range. False if none.</summary>
        public bool TryExecute()
        {
            var p = World.Player;
            if (exec != null || !p) return false;
            Enemy best = null; float bd = 1e9f;
            foreach (var e in World.Enemies)
            {
                if (!e || e.State != "sealed") continue;
                // big enemies can be reached from further away
                float d = Mathf.Abs(e.Feet.x - p.Feet.x) - (e.H / 1.4f - 1) * 0.6f;
                if (d < T.executeRange && d < bd) { bd = d; best = e; }
            }
            if (!best) return false;
            StartExecution(best);
            return true;
        }

        void StartExecution(Enemy e)
        {
            var p = World.Player;
            bool final = e.IsBoss && e.Knots <= 1, knot = e.IsBoss && !final;
            int side = Sgn(e.Feet.x - p.Feet.x); if (side == 0) side = 1;
            // prototype angle is y-down; negated for Unity
            float ang = -(Rng.Value * 0.5f + 0.35f) * (Rng.Value < 0.5f ? 1 : -1);
            exec = new ExecState { e = e, t = 0, dur = final ? 2.1f : knot ? 1.15f : 0.62f, final = final, knot = knot, side = side, fromX = p.Feet.x, ang = ang, frame = Time.frameCount };
            p.Set("execute"); p.Facing = side; p.IframesUntil = World.Now + 3;
            foreach (var o in World.Enemies) if (o && o.hasToken) World.ReleaseToken(o);
            Sfx.Execute();
            World.Telemetry("execute", J("kind", KindName(e), "final", final, "knot", knot));
            GameClock.Cinematic = true;
            LiftPair(e, p);
        }

        void UpdateExec(float dt)
        {
            var x = exec; var e = x.e; var p = World.Player;
            if (!e || !p) { exec = null; EndCinematicState(); return; }
            // the prototype starts advancing on the frame after the press
            if (x.frame == Time.frameCount) return;
            x.t += dt;
            float k = x.t / x.dur;
            // dash through the target in the first beat
            const float dashEnd = 0.09f;
            if (x.t < dashEnd)
            {
                float nx = x.fromX + (e.Feet.x + x.side * 0.95f - x.fromX) * (x.t / dashEnd);
                p.Motor.Teleport(new Vector2(nx, p.Feet.y), true);
                p.Facing = x.side;
            }
            e.Flash = 1;
            var cam = World.Camera;
            if (cam)
            {
                float z = x.final ? 1.22f : x.knot ? 1.12f : 1.06f;
                cam.Zoom = 1 + (z - 1) * Mathf.Sin(Mathf.Min(1, k) * Mathf.PI);
                cam.FocusOverride = new Vector2((e.Feet.x + p.Feet.x) * 0.5f, p.Feet.y);
            }
            if (x.t > 0.1f && !x.done)
            {
                x.done = true;
                World.Shake(x.final ? 0.14f : 0.08f, 0.25f);
                // the cut lands: blood thrown both ways along the stroke and a white flash where it crosses
                var hitAt = e.Feet + new Vector2(0, e.H * 0.55f);
                var along = new Vector2(Mathf.Cos(x.ang), Mathf.Sin(x.ang));
                float pw = x.final ? 2.4f : x.knot ? 1.9f : 1.6f;
                BloodFx.Spray(hitAt, along, pw);
                BloodFx.Spray(hitAt, -along, pw * 0.6f);
                BloodFx.Flash(hitAt, x.final ? 2.2f : 1.5f);
                if (World.FxTop)
                    for (int i = 0; i < e.Seals.Count; i++)
                        World.FxTop.Burst(e.SealPos(i), 10, Palette.Hex(0xff6a2a), 2.6f, PartKind.Dot, new PartOpts(size: 0.03f, grav: 3f, max: 0.9f));
            }
            if (x.t >= x.dur) FinishExec();
        }

        void FinishExec()
        {
            var x = exec; var e = x.e; var p = World.Player;
            exec = null;
            EndCinematicState();
            if (!p) return;
            p.Set("free"); p.IframesUntil = World.Now + 0.35f;
            p.Stats.executions++;
            p.Hp = Mathf.Min(p.MaxHp, p.Hp + T.executeHeal + (World.Passives.Contains("bloodPrice") ? 10 : 0));
            p.Ammo = Mathf.Min(p.MaxAmmo, p.Ammo + (World.Passives.Contains("recover") ? 2 : 1));
            if (!e) return;
            if (x.knot)
            {
                e.Knots--; e.Phase++; e.Seals.Clear(); e.Partial = 0; e.Hp = e.MaxHp; e.Set("knot"); e.Flash = 1;
                Sfx.Knot(); World.Shake(0.1f, 0.4f);
                if (World.FxTop) World.FxTop.Ring(e.Feet + new Vector2(0, 1.2f), 0.3f, 4.2f, Palette.Red, 0.9f, 0.1f, 0.4f);
                if (World.Fx) World.Fx.Burst(e.Feet + new Vector2(0, 0.9f), 30, Palette.Red, 4.2f, PartKind.Paper, new PartOpts(size: 0.04f, grav: -5f, max: 1.2f));
                BloodFx.Flash(e.Feet + new Vector2(0, 1.2f), 2f, new Color(1f, 0.55f, 0.5f, 1f));
                OnKnot?.Invoke(e);
                return;
            }
            if (World.Passives.Contains("chain"))
                for (int i = 0; i < World.Enemies.Count; i++)
                {
                    var o = World.Enemies[i];
                    if (o && o != e && o.Alive() && Mathf.Abs(o.Feet.x - e.Feet.x) < 3.4f) o.AddSeal(Element.Basic);
                }
            KillEnemy(e, x.ang);
        }

        /// <summary>Undo everything the cinematic changed outside this component.</summary>
        void EndCinematicState()
        {
            GameClock.Cinematic = false;
            if (World.Camera) { World.Camera.Zoom = 1; World.Camera.FocusOverride = null; }
            RestoreSorting();
        }

        // ---------------------------------------------------------------- sorting
        struct SavedSort { public Renderer r; public int layer, order; }
        readonly List<SavedSort> savedSorts = new();
        readonly List<SilhouetteSprite> boosted = new();
        bool fxTopLifted; string fxTopLayer; int fxTopOrder;

        void LiftPair(Enemy e, Component p)
        {
            RestoreSorting();
            Lift(p, World.Player ? World.Player.Sprite : null, PlayerLift);
            Lift(e, e.Sprite, EnemyLift);
            BloodFx.Lift(true);
            var top = World.FxTop ? World.FxTop.Batch : null;
            if (top)
            {
                fxTopLifted = true; fxTopLayer = top.sortingLayer; fxTopOrder = top.sortingOrder;
                top.SetSorting(OverlayLayer, FxTopLift);
            }
        }

        /// <summary>
        /// Move every renderer of an actor onto the overlay layer, keeping their relative order.
        /// SetSortingBoost(lift / 10) puts the silhouette layers at the same lifted orders.
        /// </summary>
        void Lift(Component root, SilhouetteSprite spr, int lift)
        {
            if (!root) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                savedSorts.Add(new SavedSort { r = r, layer = r.sortingLayerID, order = r.sortingOrder });
                r.sortingLayerName = OverlayLayer;
                r.sortingOrder = Mathf.Clamp(lift + r.sortingOrder, short.MinValue, short.MaxValue);
            }
            if (spr) { spr.SetSortingBoost(lift / 10); boosted.Add(spr); }
        }

        void RestoreSorting()
        {
            foreach (var s in boosted) if (s) s.SetSortingBoost(0);
            boosted.Clear();
            foreach (var s in savedSorts) if (s.r) { s.r.sortingLayerID = s.layer; s.r.sortingOrder = s.order; }
            savedSorts.Clear();
            if (fxTopLifted && World.FxTop && World.FxTop.Batch) World.FxTop.Batch.SetSorting(fxTopLayer, fxTopOrder);
            fxTopLifted = false;
            BloodFx.Lift(false);
        }

        // a brush stroke along the cut: thin at both ends, swelling in the middle, its edges broken a little
        static readonly System.Collections.Generic.List<Vector2> cutA = new(), cutB = new();
        static void BrushCut(ShapeBatch o, Vector2 c, Vector2 n, float L, float width, Color col, float seed)
        {
            cutA.Clear(); cutB.Clear();
            var side = new Vector2(-n.y, n.x);
            const int N = 24;
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N;
                float prof = Mathf.Pow(Mathf.Sin(u * Mathf.PI), 0.55f) * (1f - 0.35f * u); // heavier where the stroke starts
                float j1 = (Mathf.PerlinNoise(seed * 3.1f, u * 9f) - 0.5f) * 0.35f;
                float j2 = (Mathf.PerlinNoise(seed * 5.7f + 2, u * 11f) - 0.5f) * 0.35f;
                var pt = c + n * L * (u * 2f - 1f);
                cutA.Add(pt + side * width * 0.5f * prof * (1 + j1));
                cutB.Add(pt - side * width * 0.5f * prof * (1 + j2));
            }
            o.Strip(cutA, cutB, col);
        }

        // ---------------------------------------------------------------- overlay
        /// <summary>Black world, white target, red cut (drawn after the camera has moved this frame).</summary>
        void DrawOverlay()
        {
            var o = overlay;
            if (!o) return;
            o.Clear();
            var x = exec;
            if (x != null && x.e)
            {
                var cam = UnityEngine.Camera.main;
                Vector2 cp = cam ? (Vector2)cam.transform.position : x.e.Feet;
                // ShapeBatch positions follow-camera batches in LateUpdate; match this frame's camera now
                if (o.followCamera) o.transform.position = new Vector3(cp.x, cp.y, 0);
                float k = x.t / x.dur;
                float a = x.t < 0.06f ? x.t / 0.06f : k > 0.78f ? Mathf.Max(0, (1 - k) / 0.22f) : 1;
                o.Rect(cp.x - 60, cp.y - 40, 120, 80, Palette.Hex(0x020203, 0.9f * a));
                if (x.t > 0.07f)
                {
                    var e = x.e;
                    var c = e.Feet + new Vector2(0, e.H * 0.55f);
                    float grow = Mathf.Min(1, (x.t - 0.07f) / 0.06f);
                    float L = 1.5f * e.H * grow;
                    var n = new Vector2(Mathf.Cos(x.ang), Mathf.Sin(x.ang));
                    BrushCut(o, c, n, L, e.H * 0.11f, new Color(Palette.Red.r, Palette.Red.g, Palette.Red.b, a), x.ang);
                    BrushCut(o, c, n, L * 0.92f, 0.035f, new Color(1, 1, 1, a), x.ang + 1f);
                }
            }
            o.Flush();
        }
    }
}
