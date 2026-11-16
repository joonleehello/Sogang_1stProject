using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Dev automation without an editor connection: write a command into Temp/dev_cmd.txt and the
    /// editor runs it (one command per line):
    ///   build                         Tools/Game/Build Game Map Scene
    ///   play | stop                   enter / leave play mode
    ///   shot tx ty path               (play mode) queue a ShotBot screenshot at tile (tx, ty)
    ///   scenario folder               (play mode) run ShotBot.Scenario into folder
    /// Results are appended to Temp/dev_log.txt.
    /// </summary>
    [InitializeOnLoad]
    static class DevCommandFile
    {
        const string Cmd = "Temp/dev_cmd.txt", Log = "Temp/dev_log.txt";
        static double next;
        static readonly List<string> pending = new();

        static DevCommandFile() { EditorApplication.update += Poll; }

        static void Write(string s) { File.AppendAllText(Log, System.DateTime.Now.ToString("HH:mm:ss ") + s + "\n"); }

        static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 0.5;
            if (File.Exists(Cmd))
            {
                pending.AddRange(File.ReadAllLines(Cmd));
                File.Delete(Cmd);
            }
            if (pending.Count == 0 || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            // shots wait for play mode to be running
            var line = pending[0].Trim();
            var a = line.Split(' ');
            if ((a[0] == "shot" || a[0] == "scenario" || a[0] == "qarun" || a[0] == "qajump") && !EditorApplication.isPlaying) return;
            pending.RemoveAt(0);
            try
            {
                switch (a[0])
                {
                    case "build":
                        StageBuilder.SkipConfirm = true;
                        try { Write("build " + EditorApplication.ExecuteMenuItem("Tools/Game/Build Game Map Scene")); }
                        finally { StageBuilder.SkipConfirm = false; }
                        break;
                    case "qa": MapQA.Run(); Write("qa"); break;
                    case "qarun": QARunner.Start(); Write("qarun"); break;
                    case "qajump": QARunner.StartJumps(); Write("qajump"); break;
                    case "rebake":
                    {
                        var ml = Object.FindFirstObjectByType<Game.Stages.MapLook>();
                        if (ml) MapLookBaker.Rebake(ml);
                        Write("rebake " + (ml != null));
                    }
                        break;
                    case "play": EditorApplication.isPlaying = true; Write("play"); break;
                    case "stop": EditorApplication.isPlaying = false; Write("stop"); break;
                    case "shot":
                    {
                        var shots = new List<Game.Dev.ShotBot.Shot>();
                        shots.Add(new Game.Dev.ShotBot.Shot { tx = float.Parse(a[1], CultureInfo.InvariantCulture), ty = float.Parse(a[2], CultureInfo.InvariantCulture), file = a[3], face = 1 });
                        // gather the following shot lines into one run
                        while (pending.Count > 0 && pending[0].StartsWith("shot "))
                        {
                            var b = pending[0].Trim().Split(' '); pending.RemoveAt(0);
                            shots.Add(new Game.Dev.ShotBot.Shot { tx = float.Parse(b[1], CultureInfo.InvariantCulture), ty = float.Parse(b[2], CultureInfo.InvariantCulture), file = b[3], face = 1 });
                        }
                        Game.Dev.ShotBot.Run(shots, 1.6f);
                        Write("shots " + shots.Count);
                        break;
                    }
                    case "scenario": Game.Dev.ShotBot.Scenario(a[1]); Write("scenario " + a[1]); break;
                    default: Write("unknown " + line); break;
                }
            }
            catch (System.Exception e) { Write("error " + line + ": " + e.Message); }
        }
    }
}
