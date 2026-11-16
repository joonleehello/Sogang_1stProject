using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Game.Core;

namespace Game.Dev
{
    /// <summary>
    /// Screenshot bot for art passes: teleports the player to tile spots (x right, y down, 0.4u),
    /// lets the camera settle, then renders the main camera into a 1920x1080 PNG. Start it from the
    /// Unity MCP in play mode with <see cref="Run"/>; <see cref="Done"/> turns true when finished.
    /// </summary>
    public class ShotBot : MonoBehaviour
    {
        public struct Shot { public float tx, ty; public string file; public float face; }

        public static bool Done = true;
        /// <summary>Ends a running Record early (the QA runner records until its route is done).</summary>
        public static bool StopRec;
        /// <summary>Record frames as JPEG (long QA runs) instead of PNG.</summary>
        public static bool Jpeg;
        public static string Log = "";

        public static void Run(List<Shot> shots, float settle = 1.2f, int w = 1920, int h = 1080)
        {
            Done = false; Log = "";
            var go = new GameObject("[ShotBot]");
            go.AddComponent<ShotBot>().StartCoroutine(go.GetComponent<ShotBot>().Go(shots, settle, w, h));
        }

        /// <summary>Record the main camera to numbered PNGs (frame_00000.png ...) for <paramref name="seconds"/> at <paramref name="fps"/>.</summary>
        public static void Record(string folder, float seconds, int fps = 20, int w = 1280, int h = 720)
        {
            Done = false; Log = "";
            var go = new GameObject("[ShotBot Rec]");
            var b = go.AddComponent<ShotBot>();
            b.StartCoroutine(b.Rec(folder, seconds, fps, w, h));
        }

        IEnumerator Rec(string folder, float seconds, int fps, int w, int h)
        {
            Directory.CreateDirectory(folder);
            float end = Time.realtimeSinceStartup + seconds, next = 0; int n = 0;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var csv = new System.Text.StringBuilder("frame,t,camX,camY,feetX,feetY,vx,vy,grounded\n");
            StopRec = false;
            while (Time.realtimeSinceStartup < end && !StopRec)
            {
                yield return new WaitForEndOfFrame();
                if (Time.realtimeSinceStartup < next) continue;
                next = Time.realtimeSinceStartup + 1f / fps;
                var cam = Camera.main;
                var prev = cam.targetTexture;
                cam.targetTexture = rt; cam.Render(); cam.targetTexture = prev;
                var old = RenderTexture.active; RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
                RenderTexture.active = old;
                var pl = World.Player;
                var cp = cam.transform.position;
                if (pl) csv.AppendFormat(System.Globalization.CultureInfo.InvariantCulture, "{0},{1:0.000},{2:0.000},{3:0.000},{4:0.000},{5:0.000},{6:0.00},{7:0.00},{8}\n",
                    n, Time.realtimeSinceStartup, cp.x, cp.y, pl.Feet.x, pl.Feet.y, pl.Motor.Vx, pl.Motor.Vy, pl.Motor.OnGround ? 1 : 0);
                if (Jpeg) File.WriteAllBytes(Path.Combine(folder, $"frame_{n++:00000}.jpg"), tex.EncodeToJPG(82));
                else File.WriteAllBytes(Path.Combine(folder, $"frame_{n++:00000}.png"), tex.EncodeToPNG());
            }
            File.WriteAllText(Path.Combine(folder, "track.csv"), csv.ToString());
            RenderTexture.ReleaseTemporary(rt);
            Destroy(tex);
            Log = folder + " frames " + n;
            Done = true;
            Destroy(gameObject);
        }

        /// <summary>
        /// Scripted capture for motion review: a run with jumps through the forest, wading through the
        /// cave pool, and two duels (on the forest floor and in the water), each recorded to its own folder.
        /// </summary>
        public static void Scenario(string folder)
        {
            Done = false; Log = "";
            var go = new GameObject("[ShotBot Scenario]");
            var b = go.AddComponent<ShotBot>();
            b.StartCoroutine(b.Scene(folder));
        }

        static void Hold(Act a, bool v) => GameInput.Injected[(int)a] = v;

        IEnumerator Scene(string folder)
        {
            foreach (var a in FindObjectsByType<Game.Stages.ArenaZone>(FindObjectsSortMode.None)) a.gameObject.SetActive(false);
            var p = World.Player;
            IEnumerator Run(string name, float tx, float ty, float seconds, bool jumps)
            {
                World.Bounds = World.LevelBounds;
                foreach (var e in new List<Game.Enemies.Enemy>(World.Enemies)) if (e) Destroy(e.gameObject);
                World.Enemies.Clear();
                p.Motor.Teleport(new Vector2(tx * 0.4f, -ty * 0.4f + 0.05f), true);
                p.Facing = 1;
                if (World.Camera) World.Camera.Snap();
                float w = Time.realtimeSinceStartup + 0.8f; while (Time.realtimeSinceStartup < w) yield return null;
                var rec = new GameObject("[rec]").AddComponent<ShotBot>();
                rec.StartCoroutine(rec.Rec(Path.Combine(folder, name), seconds, 20, 1280, 720));
                float end = Time.realtimeSinceStartup + seconds, nextJump = Time.realtimeSinceStartup + 0.9f;
                Hold(Act.Right, true);
                while (Time.realtimeSinceStartup < end)
                {
                    if (jumps && Time.realtimeSinceStartup > nextJump) { Hold(Act.Jump, true); nextJump = Time.realtimeSinceStartup + 1.3f; }
                    else if (Time.realtimeSinceStartup > nextJump - 1.15f) Hold(Act.Jump, false);
                    yield return null;
                }
                Hold(Act.Right, false); Hold(Act.Jump, false);
                while (!Done) yield return null;
            }
            IEnumerator Duel(string name, float tx, float ty, Game.Enemies.EnemyKind kind, float seconds)
            {
                World.Bounds = World.LevelBounds;
                foreach (var e in new List<Game.Enemies.Enemy>(World.Enemies)) if (e) Destroy(e.gameObject);
                World.Enemies.Clear();
                p.Motor.Teleport(new Vector2(tx * 0.4f, -ty * 0.4f + 0.05f), true);
                p.Facing = 1;
                if (World.Camera) World.Camera.Snap();
                float w = Time.realtimeSinceStartup + 0.6f; while (Time.realtimeSinceStartup < w) yield return null;
                TestBot.StartDuel(kind, seconds);
                var rec = new GameObject("[rec]").AddComponent<ShotBot>();
                rec.StartCoroutine(rec.Rec(Path.Combine(folder, name), seconds, 20, 1280, 720));
                while (!Done) yield return null;
                TestBot.Stop();
            }
            IEnumerator Ride(string name, float tx, float ty, float seconds)
            {
                World.Bounds = World.LevelBounds;
                foreach (var e in new List<Game.Enemies.Enemy>(World.Enemies)) if (e) Destroy(e.gameObject);
                World.Enemies.Clear();
                p.Motor.Teleport(new Vector2(tx * 0.4f, -ty * 0.4f + 0.05f), true);
                if (World.Camera) World.Camera.Snap();
                var rec = new GameObject("[rec]").AddComponent<ShotBot>();
                rec.StartCoroutine(rec.Rec(Path.Combine(folder, name), seconds, 20, 1280, 720));
                while (!Done) yield return null;
            }
            IEnumerator Walk(string name, float tx, float ty, float seconds, float startAfter, int dir)
            {
                World.Bounds = World.LevelBounds;
                foreach (var e in new List<Game.Enemies.Enemy>(World.Enemies)) if (e) Destroy(e.gameObject);
                World.Enemies.Clear();
                p.Motor.Teleport(new Vector2(tx * 0.4f, -ty * 0.4f + 0.05f), true);
                if (World.Camera) World.Camera.Snap();
                var rec = new GameObject("[rec]").AddComponent<ShotBot>();
                rec.StartCoroutine(rec.Rec(Path.Combine(folder, name), seconds, 20, 1280, 720));
                float go = Time.realtimeSinceStartup + startAfter;
                while (Time.realtimeSinceStartup < go) yield return null;
                Hold(dir > 0 ? Act.Right : Act.Left, true);
                while (!Done) yield return null;
                Hold(Act.Right, false); Hold(Act.Left, false);
            }
            IEnumerator Drop(string name, float tx, float ty)
            {
                World.Bounds = World.LevelBounds;
                p.Motor.Teleport(new Vector2(tx * 0.4f, -ty * 0.4f + 0.05f), true);
                if (World.Camera) World.Camera.Snap();
                var rec = new GameObject("[rec]").AddComponent<ShotBot>();
                rec.StartCoroutine(rec.Rec(Path.Combine(folder, name), 2.6f, 20, 640, 360));
                float t0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup < t0 + 0.8f) yield return null;
                Hold(Act.Down, true);
                while (Time.realtimeSinceStartup < t0 + 1.0f) yield return null;
                Hold(Act.Jump, true);
                while (Time.realtimeSinceStartup < t0 + 1.12f) yield return null;
                Hold(Act.Jump, false);
                while (Time.realtimeSinceStartup < t0 + 1.5f) yield return null;
                Hold(Act.Down, false);
                while (!Done) yield return null;
            }
            if (folder.EndsWith("waterfall"))
            {
                Done = false; yield return Ride("w1_foot", 59, 136, 4f);
                Done = false; yield return Ride("w2_upper", 55, 116, 3f);
                Log = "scenario done"; Done = true; Destroy(gameObject); yield break;
            }
            if (folder.EndsWith("droptest"))
            {
                Done = false; yield return Drop("d1_tower_plank", 42.5f, 32.8f);
                Done = false; yield return Drop("d2_tunnel_plank", 72f, 100.2f);
                Log = "scenario done"; Done = true; Destroy(gameObject); yield break;
            }
            if (folder.EndsWith("descent"))
            {
                // ride the lift down, then walk right into the tunnel; then walk left off the landing
                Done = false; yield return Walk("6_lift_then_right", 66, 42, 17f, 12f, 1);
                Done = false; yield return Walk("7_landing_left", 62, 97, 6f, 0.5f, -1);
                Log = "scenario done"; Done = true; Destroy(gameObject); yield break;
            }
            Done = false; yield return Run("1_forest_run", 25, 36, 7f, true);
            Done = false; yield return Run("2_pool_wade", 8, 136, 6f, false);
            Done = false; yield return Duel("3_forest_duel", 28, 36, Game.Enemies.EnemyKind.Swordsman, 8f);
            Done = false; yield return Duel("4_pool_duel", 24, 137, Game.Enemies.EnemyKind.Swordsman, 8f);
            Done = false; yield return Ride("5_lift_ride", 66, 42, 7.5f);
            Log = "scenario done";
            Done = true;
            Destroy(gameObject);
        }

        IEnumerator Go(List<Shot> shots, float settle, int w, int h)
        {
            // art shots: no fights, no camera locks, no enemies in the frame
            foreach (var a in FindObjectsByType<Game.Stages.ArenaZone>(FindObjectsSortMode.None)) a.gameObject.SetActive(false);
            foreach (var e in new List<Game.Enemies.Enemy>(World.Enemies)) if (e) Destroy(e.gameObject);
            World.Enemies.Clear();
            foreach (var s in shots)
            {
                World.Bounds = World.LevelBounds;
                var p = World.Player;
                if (p)
                {
                    p.Hp = p.MaxHp;
                    p.Motor.Teleport(new Vector2(s.tx * 0.4f, -s.ty * 0.4f + 0.05f), true);
                    if (s.face != 0) p.Facing = s.face > 0 ? 1 : -1;
                }
                float until = Time.realtimeSinceStartup + settle;
                while (Time.realtimeSinceStartup < until) yield return null;
                yield return new WaitForEndOfFrame();
                var cam = Camera.main;
                var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32);
                var prev = cam.targetTexture;
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = prev;
                var old = RenderTexture.active;
                RenderTexture.active = rt;
                var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
                tex.Apply();
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                Directory.CreateDirectory(Path.GetDirectoryName(s.file));
                File.WriteAllBytes(s.file, tex.EncodeToPNG());
                Destroy(tex);
                Log += s.file + "\n";
            }
            Done = true;
            Destroy(gameObject);
        }
    }
}
