using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    internal sealed class BuildOutcome
    {
        public PlatformExitCode Code;
        public string OutDir;
        public List<PortalResult> Results = new List<PortalResult>();

        public string Summary => Describe(Code);

        public static string Describe(PlatformExitCode code)
        {
            switch (code)
            {
                case PlatformExitCode.Ok: return "Done: every portal packaged within budget.";
                case PlatformExitCode.OverBudget: return "Packaged, but at least one portal is over its size budget (no zip for it).";
                case PlatformExitCode.Cancelled: return "Cancelled. Settings were restored; completed zips (if any) are kept.";
                case PlatformExitCode.BuildFailed: return "The Unity build failed. See the Console.";
                case PlatformExitCode.InvalidSettings: return "A portal has an invalid gameId. See the checklist and the Console.";
                case PlatformExitCode.UnknownPortal: return "No usable portal selected. See the Console.";
                default: return $"Failed ({code}). See the Console.";
            }
        }

        /// <summary>size-report.json is rewritten by every run that reaches packaging; for earlier failures the file on disk is an older run's.</summary>
        public static bool ReportIsFresh(PlatformExitCode code) =>
            code == PlatformExitCode.Ok || code == PlatformExitCode.OverBudget || code == PlatformExitCode.PackageFailed || code == PlatformExitCode.Cancelled;
    }

    /// <summary>EditorUtility progress bar with a Cancel button. Unity blocks the UI thread during a player build, so this updates between steps.</summary>
    internal sealed class EditorBuildProgress : IBuildProgress
    {
        const string Title = "Platform SDK: Build & Package";
        int total = 1;
        int done;

        public void Begin(int totalSteps)
        {
            total = Math.Max(1, totalSteps);
            done = 0;
        }

        public bool Step(string message)
        {
            var cancel = EditorUtility.DisplayCancelableProgressBar(Title, message, Mathf.Clamp01(done / (float)total));
            done++;
            return cancel;
        }
    }

    /// <summary>Everything the Build Window does on a build click and when it opens: output folder preference, the run, the result rows.</summary>
    internal static class BuildService
    {
        const string DefaultOutDir = "dist";

        static string PrefKey => "VanhTran.PlatformSdk.OutDir:" + Application.dataPath;

        public static string OutDir
        {
            get => EditorPrefs.GetString(PrefKey, DefaultOutDir);
            set => EditorPrefs.SetString(PrefKey, string.IsNullOrWhiteSpace(value) ? DefaultOutDir : value.Trim());
        }

        public static string FullOutDir(string outDir) => Path.GetFullPath(string.IsNullOrWhiteSpace(outDir) ? DefaultOutDir : outDir);

        public static string FullZipPath(string outDir, PortalResult result) => string.IsNullOrEmpty(result.zip) ? string.Empty : Path.GetFullPath(Path.Combine(FullOutDir(outDir), result.zip));

        public static List<PortalResult> LastResults(string outDir) => BuildResults.Load(FullOutDir(outDir));

        /// <summary>When the shown size report was written ("" when there is none).</summary>
        public static string LastResultsStamp(string outDir) => BuildResults.Stamp(FullOutDir(outDir));

        public static void RevealFolder(string outDir) => EditorUtility.RevealInFinder(FullOutDir(outDir));

        public static void OpenFile(string path) => EditorUtility.OpenWithDefaultApp(path);

        public static BuildOutcome Run(string outDir)
        {
            var full = FullOutDir(outDir);
            var outcome = new BuildOutcome { OutDir = full, Code = PlatformExitCode.PackageFailed };
            try
            {
                outcome.Code = PlatformBuild.Run(new BuildRequest { OutDir = full, Progress = new EditorBuildProgress() });
            }
            catch (Exception e)
            {
                Debug.LogError($"[PlatformSdk] Build window run failed: {e}");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            if (BuildOutcome.ReportIsFresh(outcome.Code))
            {
                outcome.Results = BuildResults.Load(full);
            }

            return outcome;
        }
    }
}
