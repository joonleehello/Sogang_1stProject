using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Game.EditorTools
{
    /// <summary>
    /// Player builds from the menu or the command line
    /// (Unity -batchmode -quit -projectPath ... -executeMethod Game.EditorTools.BuildTools.Windows -buildPath D:/out).
    /// Uses the scenes enabled in Build Settings, Title first.
    /// </summary>
    public static class BuildTools
    {
        static string Arg(string name, string fallback)
        {
            var a = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : fallback;
        }

        static string[] Scenes() => EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();

        [MenuItem("Tools/Game/Build/Windows")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, Path.Combine(Arg("-buildPath", "Builds/Windows"), PlayerSettings.productName + ".exe"));

        [MenuItem("Tools/Game/Build/WebGL")]
        public static void WebGL()
        {
            // gzip with the JS fallback opens on any static host (Unity Play, itch.io) without special headers
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            // -maxTexture 4096 caps every texture for this build only (Build Profile import override)
            if (int.TryParse(Arg("-maxTexture", "0"), out int max) && max > 0) EditorUserBuildSettings.overrideMaxTextureSize = max;
            Build(BuildTarget.WebGL, Arg("-buildPath", "Builds/WebGL"));
        }

        static void Build(BuildTarget target, string path)
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = Scenes(), locationPathName = path, target = target, options = BuildOptions.None });
            var s = report.summary;
            Debug.Log($"[Build] {target} {s.result} {s.totalSize / 1048576f:0.0} MB in {s.totalTime.TotalSeconds:0}s -> {path}");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
