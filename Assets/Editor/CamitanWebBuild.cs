#if UNITY_EDITOR
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Camitan.App.Editor
{
    /// <summary>
    /// Builds the browser (WebAssembly) player. Every web player setting lives here, so a build is reproducible from any
    /// checkout. Run it through <c>scripts/build-web</c>, which uses its own project copy and never touches an open editor.
    /// </summary>
    public static class WebBuild
    {
        private const string DefaultOutput = "Builds/Web";

        /// <summary>Batchmode entry point. Options: <c>-webOutput &lt;path&gt;</c>, <c>-webVersion &lt;x.y.z&gt;</c>, and <c>-webFast</c> (quick compile, larger and slower player).</summary>
        public static void BuildFromCommandLine()
        {
            var arguments = Environment.GetCommandLineArgs();
            if (ValueOf(arguments, "-webVersion") is { } version) PlayerSettings.bundleVersion = version;
            Build(ValueOf(arguments, "-webOutput") ?? DefaultOutput, arguments.Contains("-webFast"));
        }

        private static string ValueOf(string[] arguments, string option)
        {
            var index = Array.IndexOf(arguments, option);
            return index >= 0 && index + 1 < arguments.Length ? arguments[index + 1] : null;
        }

        private static void Build(string output, bool fast)
        {
            ConfigurePlayer(fast);

            // Localization tables are Addressables; the player shows raw fallback text without this step.
            AddressableAssetSettings.CleanPlayerContent();
            AddressableAssetSettings.BuildPlayerContent(out var content);
            if (!string.IsNullOrEmpty(content.Error)) throw new BuildFailedException("Addressables build failed: " + content.Error);

            if (Directory.Exists(output)) Directory.Delete(output, true);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
                options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException($"The web build ended as {report.summary.result} with {report.summary.totalErrors} error(s).");
            Debug.Log($"Web build finished in {report.summary.totalTime:mm\\:ss}: {Path.GetFullPath(output)}");
        }

        private static void ConfigurePlayer(bool fast)
        {
            PlayerSettings.companyName = "Gatan";
            PlayerSettings.productName = "Gatan";
            PlayerSettings.runInBackground = true;
            PlayerSettings.WebGL.template = "PROJECT:Gatan";
            // The player only loads files from its own page. Without this, a page served over http from anything but
            // localhost (a home server) could not fetch its localization tables and would show no text at all.
            PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;
            // Browsers accept gzip over plain http too; brotli would only load behind https.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.nameFilesAsHashes = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.Low);
            EditorUserBuildSettings.SetPlatformSettings(BuildPipeline.GetBuildTargetName(BuildTarget.WebGL), "CodeOptimization",
                fast ? "buildtimes" : "runtimespeed");
        }
    }
}
#endif
