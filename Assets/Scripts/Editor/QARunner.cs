using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Game.Core;
using Game.Dev;
using Game.Stages;

namespace Game.EditorTools
{
    /// <summary>
    /// Plays the GameMap end to end for QA ("qarun" in Temp/dev_cmd.txt, play mode): for each leg it asks
    /// <see cref="MapQA.PathWaypoints"/> for a route from where the player stands and hands it to
    /// <see cref="TestBot"/> (which walks, jumps, drops and fights whatever engages), rides the lift, cuts the
    /// thicket, and records the whole run (Temp/qa/run: JPEG frames + track.csv). Each leg's outcome is
    /// written to Temp/qa/run.txt: reached or not, where it stopped, the bot's trace.
    /// </summary>
    [InitializeOnLoad]
    public static class QARunner
    {
        struct Leg { public string name, kind; public Vector2Int tile; public Vector2 start; public float seconds; public bool once; }

        static List<Leg> Legs;
        static readonly List<Leg> FullRoute = new()
        {
            new Leg { name = "forest: start to arena A on the hill", kind = "go", tile = new Vector2Int(44, 36), seconds = 90 },
            new Leg { name = "forest: on to arena B by the gate", kind = "go", tile = new Vector2Int(104, 42), seconds = 110 },
            new Leg { name = "forest: back to the lift", kind = "go", tile = new Vector2Int(66, 42), seconds = 80 },
            new Leg { name = "lift ride down", kind = "lift", seconds = 25 },
            new Leg { name = "cave: landing down to the waterfall hall", kind = "go", tile = new Vector2Int(58, 137), seconds = 90 },
            new Leg { name = "cave: training hall", kind = "go", tile = new Vector2Int(22, 137), seconds = 70 },
            new Leg { name = "cave: lower passage, arena C, to the thicket", kind = "go", tile = new Vector2Int(128, 136), seconds = 140 },
            new Leg { name = "cut the thicket", kind = "cut", seconds = 8 },
            new Leg { name = "valley (secret)", kind = "go", tile = new Vector2Int(176, 136), seconds = 80 },
            new Leg { name = "back and up into the 도약병 굴 (arena D)", kind = "go", tile = new Vector2Int(100, 124), seconds = 150 },
            new Leg { name = "도약병 굴 west end (arena D)", kind = "go", tile = new Vector2Int(86, 124), seconds = 90 },
            new Leg { name = "climb to the mid shrine (arena M, mid boss)", kind = "go", tile = new Vector2Int(118, 106), seconds = 220 },
            new Leg { name = "hatch up to the surface", kind = "go", tile = new Vector2Int(139, 42), seconds = 150 },
            new Leg { name = "to the final boss (arena F)", kind = "go", tile = new Vector2Int(214, 24), seconds = 260 },
        };

        static int leg = -1, attempt;
        static double legEnd, nextCheck;
        static bool waitingBot, wasLocked;
        static double startAt = -1;
        static double foesSince = -1, finishCheck = -1, lockedSince;
        static readonly StringBuilder log = new();
        const string Dir = "Temp/qa/run";

        static QARunner() { EditorApplication.update += Tick; }

        // single climbs tested on their own: teleport to the take-off, then one try to reach the plank
        static Leg Jump(string n, float sx, float sy, int tx, int ty) => new Leg { name = n, kind = "go", start = new Vector2(sx, sy), tile = new Vector2Int(tx, ty), seconds = 12, once = true };
        static readonly List<Leg> JumpTests = new()
        {
            Jump("start footbridge, walking right", 4f, 42, 24, 42),
            Jump("start footbridge, walking left", 24f, 42, 4, 42),
            Jump("onto the lift deck from the left", 58f, 42, 64, 42),
            Jump("굴 plank 124.1 onto the rock floor (left)", 120.5f, 124.1f, 112, 124),
            Jump("굴 entrance: floor 136 -> plank 132", 115.5f, 136, 115, 132),
            Jump("굴 entrance: 132 -> 128", 116.5f, 132, 120, 128),
            Jump("굴 entrance: 128 -> floor gap 124", 120.5f, 128, 120, 124),
            Jump("굴: floor 124 -> plank 120", 112.5f, 124, 112, 120),
            Jump("굴: 120 -> 116", 111f, 120, 105, 116),
            Jump("굴: 116 -> 113", 103f, 116, 99, 113),
            Jump("굴: 113 -> 110", 100.5f, 113, 104, 110),
            Jump("굴: 110 -> shrine floor gap 106", 104.5f, 110, 104, 106),
        };

        public static void StartJumps() { Legs = JumpTests; Begin(); }

        public static void Start() { Legs = FullRoute; Begin(); }

        static void Begin()
        {
            if (!EditorApplication.isPlaying) { Debug.LogWarning("[QA] enter play mode first"); return; }
            if (Directory.Exists(Dir)) Directory.Delete(Dir, true);
            Directory.CreateDirectory(Dir);
            log.Clear();
            foreach (var a in Object.FindObjectsByType<ArenaZone>(FindObjectsSortMode.None)) log.AppendLine($"arena {a.id} trigger x{a.WorldBox.xMin / 0.4f:0}..{a.WorldBox.xMax / 0.4f:0}");
            ShotBot.Jpeg = true;
            ShotBot.Record(Path.GetFullPath(Dir), 1500, 6, 960, 540);
            leg = 0; attempt = 0; waitingBot = false;
            Write($"start {System.DateTime.Now:HH:mm:ss}");
        }

        static void Write(string s) { log.AppendLine(s); File.WriteAllText("Temp/qa/run.txt", log.ToString()); }

        static void Tick()
        {
            if (leg < 0) return;
            if (!EditorApplication.isPlaying) { Write("play mode ended"); leg = -1; return; }
            var p = World.Player;
            if (!p) return;
            double now = EditorApplication.timeSinceStartup;
            if (leg >= Legs.Count) { Finish("all legs done"); return; }
            var L = Legs[leg];

            // combat is out of scope: when an arena's foes (or a boss) show up, log it, let them be seen for a
            // second, then remove them so the arena has to finish by itself (walls open, hatch, gate)
            bool foes = false;
            foreach (var e in World.Enemies) if (e && e.Alive() && (e.Pinned || e.IsBoss)) { foes = true; break; }
            bool locked = World.Bounds.max - World.Bounds.min < World.LevelBounds.max - World.LevelBounds.min - 0.5f;
            if (foes && foesSince < 0) { foesSince = now; Write($"   arena entered at {Tile(p.Feet)}: {Describe()}"); }
            if (foes && foesSince > 0 && now - foesSince > 1.0)
            {
                foreach (var e in new List<Game.Enemies.Enemy>(World.Enemies)) if (e && (e.Pinned || e.IsBoss)) Object.Destroy(e.gameObject);
            }
            if (!foes && foesSince > 0) { foesSince = -1; finishCheck = now + 3; }
            if (finishCheck > 0 && now > finishCheck) { finishCheck = -1; Write(locked ? $"   ARENA DID NOT FINISH: walls still locked x{World.Bounds.min / 0.4f:0}..{World.Bounds.max / 0.4f:0}" : "   arena finished, walls open"); }
            if (locked && !foes && finishCheck < 0 && wasLocked && now - lockedSince > 8) { Write($"   STILL LOCKED with no foes since {now - lockedSince:0}s at {Tile(p.Feet)}"); lockedSince = now; }
            if (locked && !wasLocked) lockedSince = now;
            wasLocked = locked;

            // an arena still running (foes up, or its walls about to open): plan the next leg only once it is over,
            // or the route is planned against a closed hatch
            if (!waitingBot && (foesSince > 0 || finishCheck > 0 || (locked && now - lockedSince < 15))) return;

            if (startAt > 0)
            {
                if (now < startAt) return;
                startAt = -1;
                var to2 = new Vector2((L.tile.x + 0.5f) * 0.4f, -L.tile.y * 0.4f);
                var w2 = MapQA.PathWaypoints(p.Feet, to2, out _, out string n2);
                if (w2 == null) { Write($"[{leg}] {L.name}: NO PATH ({n2})"); Next(false); return; }
                TestBot.StartRoute(w2, L.seconds);
                Write($"[{leg}] {L.name}: route {n2} from {Tile(p.Feet)}");
                return;
            }
            if (!waitingBot)
            {
                legEnd = now + L.seconds;
                waitingBot = true;
                if (L.kind == "go")
                {
                    if (L.start != Vector2.zero)
                    {
                        p.Motor.Teleport(new Vector2(L.start.x * 0.4f, -L.start.y * 0.4f + 0.12f), true);
                        if (World.Camera) World.Camera.Snap();
                        legEnd = now + L.seconds + 0.6;
                        startAt = now + 0.6; // let the body settle before planning
                        waitingBot = true;
                        return;
                    }
                    var to = new Vector2((L.tile.x + 0.5f) * 0.4f, -L.tile.y * 0.4f);
                    var wps = MapQA.PathWaypoints(p.Feet, to, out bool viaLift, out string note);
                    if (wps == null) { Write($"[{leg}] {L.name}: NO PATH ({note}) from {Tile(p.Feet)}"); Next(false); return; }
                    TestBot.StartRoute(wps, L.seconds);
                    Write($"[{leg}] {L.name}: route {note}{(viaLift ? " (to the lift)" : "")} from {Tile(p.Feet)}");
                }
                else if (L.kind == "lift") Write($"[{leg}] {L.name}: waiting on the lift at {Tile(p.Feet)}");
                else if (L.kind == "cut") Write($"[{leg}] {L.name}: attacking from {Tile(p.Feet)}");
                return;
            }

            if (L.kind == "lift")
            {
                var ride = Object.FindFirstObjectByType<LiftRide>();
                if (ride && Mathf.Abs(p.Feet.y - ride.bottomY) < 0.2f && now > legEnd - L.seconds + 2) { Write($"   arrived at the bottom {Tile(p.Feet)}"); Next(true); }
                else if (now > legEnd) { Write($"   lift did not bring the player down (feet {Tile(p.Feet)})"); Next(false); }
                return;
            }
            if (L.kind == "cut")
            {
                var th = Object.FindFirstObjectByType<Thicket>();
                for (int i = 0; i < GameInput.Injected.Length; i++) GameInput.Injected[i] = false;
                if (th && th.Block.On)
                {
                    GameInput.Injected[(int)(th.transform.position.x > p.Feet.x ? Act.Right : Act.Left)] = Mathf.Abs(th.transform.position.x - p.Feet.x) > 0.7f;
                    GameInput.Injected[(int)Act.Attack] = (int)(now * 6) % 2 == 0;
                }
                if (!th || !th.Block.On) { for (int i = 0; i < GameInput.Injected.Length; i++) GameInput.Injected[i] = false; Write($"   thicket cut"); Next(true); }
                else if (now > legEnd) { Write($"   thicket still standing after {L.seconds}s (hits {th.hits}/{th.hp})"); Next(false); }
                return;
            }

            // go: wait for the bot, then check where we ended up
            if (TestBot.Result != null || now > legEnd + 5)
            {
                var target = new Vector2((L.tile.x + 0.5f) * 0.4f, -L.tile.y * 0.4f);
                float d = Vector2.Distance(p.Feet, target);
                // standing on the target's row (not just near it), within a few tiles sideways
                bool ok = p.Motor.OnGround && Mathf.Abs(-p.Feet.y / 0.4f - L.tile.y) < 0.6f && Mathf.Abs(p.Feet.x / 0.4f - (L.tile.x + 0.5f)) < 4f;
                Write($"   {(ok ? "reached" : "STOPPED")} at {Tile(p.Feet)} (target {L.tile.x},{L.tile.y}, {d:0.0}u away) hp {p.Hp} {(p.Dead ? "DEAD" : "")}");
                if (TestBot.Result != null) Write("   bot: " + TestBot.Result);
                if (!ok && attempt < 2)
                {
                    attempt++; waitingBot = false; TestBot.Stop(); TestBot.Result = null;
                    Write($"   retry {attempt}");
                    return;
                }
                // a lift on the way: the next leg rides it
                Next(ok);
            }
        }

        static void Next(bool ok)
        {
            TestBot.Stop(); TestBot.Result = null;
            for (int i = 0; i < GameInput.Injected.Length; i++) GameInput.Injected[i] = false;
            leg++; attempt = 0; waitingBot = false;
        }

        static void Finish(string why)
        {
            Write($"finish: {why} {System.DateTime.Now:HH:mm:ss}");
            ShotBot.StopRec = true;
            leg = -1;
        }

        static string Describe()
        {
            var sb = new StringBuilder();
            foreach (var e in World.Enemies) if (e && e.Alive()) sb.Append($"{e.Kind}@{Tile(e.Feet)} ");
            return sb.ToString();
        }

        static string Tile(Vector2 f) => $"{f.x / 0.4f:0.0},{-f.y / 0.4f:0.0}";
    }
}
