using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace WashYourHands.EditorTools
{
    /// <summary>
    /// Release builds for itch.io (Game Off 2026, version 1.0.0): Windows 64-bit and WebGL.
    /// Never a development build, so everything behind UNITY_EDITOR || DEVELOPMENT_BUILD
    /// (debug menu, F-key jumps, debug overlay, pause-menu debug rows) is compiled out.
    /// Batchmode: -executeMethod WashYourHands.EditorTools.ReleaseBuild.BuildWindowsCli
    /// (or BuildWebGLCli) with -releaseOut &lt;folder&gt;; default output Builds/&lt;version&gt;.
    /// </summary>
    public static class ReleaseBuild
    {
        /// <summary>The version players see in the main menu footer.</summary>
        public const string Version = "1.0.0";

        /// <summary>Window title and WebGL page title.</summary>
        public const string ProductName = "Wash Your Hands";

        /// <summary>Studio name (also the PlayerPrefs and Player.log folder).</summary>
        public const string CompanyName = "Double Y Interactive";

        /// <summary>Sets the release player settings without building.</summary>
        [MenuItem("Wash Your Hands/Release/Apply release settings")]
        public static void ApplySettings()
        {
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.productName = ProductName;
            PlayerSettings.companyName = CompanyName;
            // itch.io serves no Content-Encoding header: gzip with the JavaScript fallback loads anywhere.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            // The game is laid out for 16:9; the default 960x600 page canvas is 16:10.
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.allowDebugging = false;
            EditorUserBuildSettings.connectProfiler = false;
            AssetDatabase.SaveAssets();
        }

        /// <summary>Builds the Windows release into Builds/&lt;version&gt;/Windows.</summary>
        [MenuItem("Wash Your Hands/Release/Build Windows")]
        public static void BuildWindows() =>
            Build(BuildTarget.StandaloneWindows64, Path.Combine(OutRoot(), "Windows", "WashYourHands.exe"));

        /// <summary>Builds the WebGL release into Builds/&lt;version&gt;/WebGL, then fixes up its page.</summary>
        [MenuItem("Wash Your Hands/Release/Build WebGL")]
        public static void BuildWebGL()
        {
            string folder = Path.Combine(OutRoot(), "WebGL");
            Build(BuildTarget.WebGL, folder);
            PatchWebGLPage(Path.Combine(folder, "index.html"));
        }

        /// <summary>
        /// The browser may refuse pointer lock (a click too soon after Esc, or an embed that does not
        /// allow it). The game asks again on the next click, but Unity's loader turns the refused
        /// promise into an "An error occurred running the Unity content" alert. This handler claims
        /// only pointer-lock errors; every other error still reaches Unity's own handler.
        /// </summary>
        public static void PatchWebGLPage(string indexPath)
        {
            const string anchor = "showBanner: unityShowBanner,";
            const string handler =
                "errorHandler: function (err) { return /pointer ?lock|exited the lock/i.test(String(err && (err.message || err))); },";
            string html = File.ReadAllText(indexPath);
            if (!html.Contains(anchor)) throw new InvalidOperationException("WebGL page: config anchor not found in " + indexPath);
            if (!html.Contains(handler)) html = html.Replace(anchor, anchor + "\n        " + handler);
            html = html.Replace("<title>Unity Web Player | ", "<title>");
            File.WriteAllText(indexPath, html);
            Debug.Log("[ReleaseBuild] WebGL page patched: pointer-lock error handler, title " + ProductName);
        }

        /// <summary>Batchmode entry: Windows build, exit code 1 on failure.</summary>
        public static void BuildWindowsCli() => ExitWith(BuildWindows);

        /// <summary>Batchmode entry: WebGL build, exit code 1 on failure.</summary>
        public static void BuildWebGLCli() => ExitWith(BuildWebGL);

        private static void ExitWith(Action build)
        {
            try
            {
                build();
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[ReleaseBuild] " + e);
                EditorApplication.Exit(1);
            }
        }

        private static void Build(BuildTarget target, string location)
        {
            ApplySettings();
            string[] scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0) throw new InvalidOperationException("No enabled scenes in Build Settings.");

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = location,
                target = target,
                targetGroup = BuildPipeline.GetBuildTargetGroup(target),
                options = BuildOptions.None, // never BuildOptions.Development
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary s = report.summary;
            Debug.Log($"[ReleaseBuild] {target} {s.result}: {s.totalErrors} errors, {s.totalWarnings} warnings, " +
                      $"{s.totalSize / (1024f * 1024f):F1} MB, {s.totalTime.TotalSeconds:F0} s -> {location}");
            if (s.result != BuildResult.Succeeded)
                throw new InvalidOperationException($"{target} build {s.result} ({s.totalErrors} errors).");
        }

        private static string OutRoot()
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-releaseOut");
            if (i >= 0 && i + 1 < args.Length) return args[i + 1];
            return Path.Combine(Directory.GetParent(Application.dataPath).FullName, "Builds", Version);
        }
    }
}
