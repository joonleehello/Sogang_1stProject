using UnityEngine.SceneManagement;
using Game.Core;

namespace Game.Stages
{
    /// <summary>
    /// Stage order and scene flow (prototype ORDER and scene.restart). Stage ids map to scenes:
    /// tutorial Tutorial (the training ground in front of the inn, before stage 1), s1 Stage1, shrine1..3 Shrine (one scene; it reads which shrine from <see cref="Pending"/>),
    /// s2 Stage2, s3 Stage3, boss Boss. A scene opened directly (title menu or the editor) starts
    /// a fresh run with its own stage id.
    /// </summary>
    public static class StageFlow
    {
        /// <summary>The run: the training ground, then the one big map (mid boss and final boss inside). Stage 1-3, the shrine and the boss scenes stay in the project but are no longer on the way.</summary>
        public static readonly string[] Order = { "tutorial", "map" };
        public const string TitleScene = "Title", DuelScene = "Duel";
        /// <summary>Build Settings order (Title first).</summary>
        public static readonly string[] BuildScenes = { "Title", "Tutorial", "GameMap", "Stage1", "Shrine", "Stage2", "Stage3", "Boss", "Duel" };

        /// <summary>Stage id the next loaded scene should run (set by <see cref="Go"/>).</summary>
        public static string Pending;
        /// <summary>Stage id running now (null on the title or in the duel).</summary>
        public static string Current { get; private set; }

        public static string SceneFor(string id) => id switch
        {
            "tutorial" => "Tutorial",
            "map" => "GameMap",
            "s1" => "Stage1",
            "s2" => "Stage2",
            "s3" => "Stage3",
            "boss" => "Boss",
            _ => id != null && id.StartsWith("shrine") ? "Shrine" : null,
        };

        public static string NextOf(string id)
        {
            int i = System.Array.IndexOf(Order, id);
            return i >= 0 && i + 1 < Order.Length ? Order[i + 1] : null;
        }

        /// <summary>Title menu "스테이지식": new run from the training ground (which can be skipped there).</summary>
        public static void StartRun() { RunState.Reset(); Go("tutorial"); }

        public static bool IsTutorial(string id) => id == "tutorial";

        public static void StartDuel() { Pending = null; Current = null; GameClock.Paused = false; SceneManager.LoadScene(DuelScene); }

        /// <summary>Load the scene of stage <paramref name="id"/> keeping the run state.</summary>
        public static void Go(string id)
        {
            Pending = id; GameClock.Paused = false;
            SceneManager.LoadScene(SceneFor(id));
        }

        public static void QuitToTitle() { Pending = null; Current = null; GameClock.Paused = false; SceneManager.LoadScene(TitleScene); }

        /// <summary>
        /// Called by the stage director at scene start. Returns the pending id when it belongs to this
        /// scene; otherwise <paramref name="sceneDefault"/> with <paramref name="fresh"/> = true (new run).
        /// </summary>
        public static string Claim(string sceneDefault, out bool fresh)
        {
            string scene = SceneManager.GetActiveScene().name;
            string id = Pending != null && SceneFor(Pending) == scene ? Pending : null;
            fresh = id == null;
            Pending = null;
            Current = id ?? sceneDefault;
            return Current;
        }

        /// <summary>Time of day of each shrine between stages (prototype shrineLevel theme).</summary>
        public static float ShrineTheme(string id) => id == "shrine1" ? 0.55f : id == "shrine2" ? 1.45f : 2f;

        /// <summary>Name of the stage after a shrine (its subtitle reads "다음은 …입니다").</summary>
        public static string ShrineNext(string id) => id == "shrine1" ? GameText.Get("shrine.next1", "二. 해 질 녘 돌계단") : id == "shrine2" ? GameText.Get("shrine.next2", "三. 밤의 신사") : GameText.Get("shrine.next3", "안개 장수 오보로");
    }
}
