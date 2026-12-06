using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    public static partial class PlatformBuild
    {
        internal static PlatformExitCode PackageAll(System.Collections.Generic.Dictionary<WebBuildCompression, System.Collections.Generic.List<string>> plan,
            System.Collections.Generic.List<string> ids, string outDir, PlatformSdkSettings settings, string gameName, string version, IBuildProgress progress = null)
        {
            var report = new SizeReportFile();
            var code = PlatformExitCode.PackageFailed; // what an unexpected exception leaves in the manifest
            try
            {
                code = PackagePlan(plan, ids, outDir, settings, gameName, version, report, progress);
                return code;
            }
            finally
            {
                report.Write(outDir);
                BuildManifest.WriteFor(outDir, gameName, version, code, report);
            }
        }

        static PlatformExitCode PackagePlan(System.Collections.Generic.Dictionary<WebBuildCompression, System.Collections.Generic.List<string>> plan,
            System.Collections.Generic.List<string> ids, string outDir, PlatformSdkSettings settings, string gameName, string version, SizeReportFile report, IBuildProgress progress)
        {
            var result = PlatformExitCode.Ok;
            foreach (var pair in plan)
            {
                var buildDir = BuildDir(outDir, pair.Key);
                foreach (var id in pair.Value.OrderBy(i => ids.IndexOf(i)))
                {
                    var profile = Profile(id);
                    if (progress != null && progress.Step($"Packaging {id}"))
                    {
                        return PlatformExitCode.Cancelled;
                    }

                    try
                    {
                        var staged = PlatformPackager.Stage(buildDir, outDir, gameName, version, profile, PortalSetting(settings, id), settings);
                        var artifacts = SizeReport.Measure(Path.Combine(staged.PortalDir, "Build"));
                        var budget = SizeReport.EffectiveBudgetBytes(settings.maxInitialMB, profile.maxInitialMB);
                        Debug.Log(SizeReport.Format(id, artifacts, staged.TotalBytes, budget));
                        // The zip is written only after the gate passes: a rejected archive must not exist for an uploader to pick up.
                        if (BudgetGate.Check(profile, settings, artifacts, staged.TotalBytes, out var message) != PlatformExitCode.Ok)
                        {
                            Debug.LogError($"[PlatformSdk] {message} No zip written.");
                            report.Add(id, artifacts, staged.TotalBytes, budget, message, null, pair.Key.ToString());
                            result = PlatformExitCode.OverBudget;
                            continue;
                        }

                        PlatformPackager.WriteZip(staged);
                        report.Add(id, artifacts, staged.TotalBytes, budget, null, staged.ZipPath, pair.Key.ToString());
                        Debug.Log($"[PlatformSdk] zip: {staged.ZipPath} ({new FileInfo(staged.ZipPath).Length:N0} bytes)");
                    }
                    catch (Exception e) when (e is IOException || e is InvalidOperationException)
                    {
                        Debug.LogError($"[PlatformSdk] Packaging '{id}' failed: {e.Message}");
                        return PlatformExitCode.PackageFailed;
                    }
                }
            }

            return result;
        }

        static PlatformExitCode ListPortals(PlatformSdkSettings settings, string outDir)
        {
            var json = PortalSelection.ListJson(settings);
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, "portals.json"), json);
            Debug.Log("PSDK_PORTALS " + json);
            return PlatformExitCode.Ok;
        }
    }
}
