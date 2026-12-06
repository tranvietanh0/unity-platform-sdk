using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    public static partial class PlatformBuild
    {
        internal static PlatformExitCode PackageAll(System.Collections.Generic.Dictionary<WebBuildCompression, System.Collections.Generic.List<string>> plan,
            System.Collections.Generic.List<string> ids, string outDir, PlatformSdkSettings settings, string gameName, string version)
        {
            var report = new SizeReportFile();
            try
            {
                return PackagePlan(plan, ids, outDir, settings, gameName, version, report);
            }
            finally
            {
                report.Write(outDir);
            }
        }

        static PlatformExitCode PackagePlan(System.Collections.Generic.Dictionary<WebBuildCompression, System.Collections.Generic.List<string>> plan,
            System.Collections.Generic.List<string> ids, string outDir, PlatformSdkSettings settings, string gameName, string version, SizeReportFile report)
        {
            var result = PlatformExitCode.Ok;
            foreach (var pair in plan)
            {
                var buildDir = BuildDir(outDir, pair.Key);
                foreach (var id in pair.Value.OrderBy(i => ids.IndexOf(i)))
                {
                    var profile = Profile(id);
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
                            report.Add(id, artifacts, staged.TotalBytes, budget, message, null);
                            result = PlatformExitCode.OverBudget;
                            continue;
                        }

                        PlatformPackager.WriteZip(staged);
                        report.Add(id, artifacts, staged.TotalBytes, budget, null, staged.ZipPath);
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
