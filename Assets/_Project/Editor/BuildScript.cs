// BuildScript.cs - UNDERLORD T-043 macOS standalone build entry point.
//
// Menu:  Underlord/Build macOS Player   (-executeMethod Underlord.EditorTools.BuildScript.BuildMac)
//
// Builds City_Ashford.unity + City_B.unity (in that order, index 0 = start scene) to Builds/Mac/Underlord.app
// with BuildTarget.StandaloneOSX. Mac standalone build support is installed on this machine (Windows is not).
// Logs "[BuildScript] result=... totalSize=... totalTime=..." and throws when the result is not Succeeded so
// the batch run exits non-zero. Ran in Unity 6000.7.1f1 on 2026-12-27: result=Succeeded, 95.6 MB, 0 errors, 1 warning.
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Underlord.EditorTools
{
    public static class BuildScript
    {
        public const string OutputDir = "Builds/Mac";
        public const string OutputApp = "Builds/Mac/Underlord.app";

        private static readonly string[] Scenes =
        {
            "Assets/_Project/Scenes/City_Ashford.unity",
            "Assets/_Project/Scenes/City_B.unity",
        };

        /// <summary>Development build for the -ulperf sampler (TownPerfSampler: ProfilerRecorder + frame stats).
        /// Same scenes/settings, BuildOptions.Development, output under Builds/PerfDev (not committed).</summary>
        public const string PerfDevDir = "Builds/PerfDev";
        public const string PerfDevApp = "Builds/PerfDev/Underlord.app";

        [MenuItem("Underlord/Build macOS Perf Dev Player", false, 46)]
        public static void BuildPerfDev()
        {
            Directory.CreateDirectory(PerfDevDir);
            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = PerfDevApp,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.Development,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null) throw new Exception("[BuildScript] BuildPerfDev: BuildPlayer returned no report");
            BuildSummary summary = report.summary;
            string line = "[BuildScript] perfdev result=" + summary.result + " totalSize=" + summary.totalSize + " bytes totalTime=" + summary.totalTime
                + " errors=" + summary.totalErrors + " warnings=" + summary.totalWarnings + " output=" + summary.outputPath;
            if (summary.result == BuildResult.Succeeded) { Debug.Log(line); return; }
            Debug.LogError(line);
            throw new Exception("[BuildScript] perfdev build failed: " + line);
        }

        [MenuItem("Underlord/Build macOS Player", false, 45)]
        public static void BuildMac()
        {
            for (int i = 0; i < Scenes.Length; i++)
            {
                if (File.Exists(Scenes[i])) continue;
                string msg = "[BuildScript] scene missing: " + Scenes[i];
                Debug.LogError(msg);
                throw new Exception(msg);
            }

            Directory.CreateDirectory(OutputDir);

            BuildPlayerOptions options = new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = OutputApp,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report == null)
            {
                Debug.LogError("[BuildScript] BuildPipeline.BuildPlayer returned no report");
                throw new Exception("[BuildScript] BuildPipeline.BuildPlayer returned no report");
            }

            BuildSummary summary = report.summary;
            string line = "[BuildScript] result=" + summary.result
                + " totalSize=" + summary.totalSize + " bytes (" + (summary.totalSize / (1024f * 1024f)).ToString("F1") + " MB)"
                + " totalTime=" + summary.totalTime
                + " errors=" + summary.totalErrors + " warnings=" + summary.totalWarnings
                + " output=" + summary.outputPath;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log(line);
                return;
            }
            Debug.LogError(line);
            throw new Exception("[BuildScript] build failed: " + line);
        }
    }
}
