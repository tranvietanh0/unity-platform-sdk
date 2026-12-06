using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Build once per needed compression mode, then package every portal from the matching build.</summary>
    public static class PlatformBuild
    {
        /// <summary>
        /// Batchmode entry: -executeMethod VanhTran.PlatformSdk.Editor.PlatformBuild.BuildAndPackageCli -quit -portals a,b -out dist
        /// Exits with a <see cref="PlatformExitCode"/>.
        /// </summary>
        public static void BuildAndPackageCli()
        {
            var code = PlatformExitCode.BadArgs;
            try
            {
                if (BuildRequest.TryParse(Environment.GetCommandLineArgs(), out var request, out var error))
                {
                    code = Run(request);
                }
                else
                {
                    Debug.LogError($"[PlatformSdk] {error}");
                }
            }
            catch (Exception e)
            {
                Debug.LogError($"[PlatformSdk] Unexpected failure: {e}");
                code = PlatformExitCode.PackageFailed;
            }

            Debug.Log($"[PlatformSdk] exit code {(int)code} ({code})");
            EditorApplication.Exit((int)code);
        }

        internal static PlatformExitCode Run(BuildRequest request)
        {
            var settings = SettingsAsset.GetOrCreate();
            if (request.ApplyPreset)
            {
                H5ReleasePreset.Apply();
            }

            var ids = request.Portals.Count > 0
                ? request.Portals.Distinct().ToList()
                : settings.portals.Where(p => p.enabled).Select(p => p.id).ToList();
            if (ids.Count == 0)
            {
                Debug.LogError("[PlatformSdk] No portals selected. Enable some in PlatformSdkSettings or pass -portals a,b.");
                return PlatformExitCode.UnknownPortal;
            }

            var unknown = ids.Where(id => !PortalCatalog.TryGet(id, out _)).ToList();
            if (unknown.Count > 0)
            {
                Debug.LogError($"[PlatformSdk] Unknown portal id(s): {string.Join(", ", unknown)}. Known: {string.Join(", ", PortalCatalog.All.Select(p => p.id))}");
                return PlatformExitCode.UnknownPortal;
            }

            var outDir = Path.GetFullPath(request.OutDir);
            var plan = BuildPlanner.Plan(ids.Select(id => (id, BuildPlanner.Required(Profile(id), PortalSetting(settings, id)))));
            if (!request.PackageOnly)
            {
                WebTemplateInstaller.EnsureInstalled();
                foreach (var mode in plan.Keys.OrderBy(k => k))
                {
                    if (!Build(mode, BuildDir(outDir, mode)))
                    {
                        return PlatformExitCode.BuildFailed;
                    }
                }
            }

            return PackageAll(plan, ids, outDir, settings);
        }

        static PlatformExitCode PackageAll(System.Collections.Generic.Dictionary<WebBuildCompression, System.Collections.Generic.List<string>> plan,
            System.Collections.Generic.List<string> ids, string outDir, PlatformSdkSettings settings)
        {
            var result = PlatformExitCode.Ok;
            var gameName = PlayerSettings.productName;
            var version = PlayerSettings.bundleVersion;
            foreach (var pair in plan)
            {
                var buildDir = BuildDir(outDir, pair.Key);
                foreach (var id in pair.Value.OrderBy(i => ids.IndexOf(i)))
                {
                    var profile = Profile(id);
                    try
                    {
                        var packaged = PlatformPackager.Package(buildDir, outDir, gameName, version, profile, PortalSetting(settings, id), settings);
                        var artifacts = SizeReport.Measure(Path.Combine(packaged.PortalDir, "Build"));
                        var budget = SizeReport.EffectiveBudgetBytes(settings.maxInitialMB, profile.maxInitialMB);
                        Debug.Log(SizeReport.Format(id, artifacts, packaged.TotalBytes, budget) + $"\n  zip: {packaged.ZipPath} ({new FileInfo(packaged.ZipPath).Length:N0} bytes)");
                        var initial = SizeReport.InitialBytes(artifacts);
                        if (budget > 0 && initial > budget)
                        {
                            Debug.LogError($"[PlatformSdk] '{id}' initial download {initial / (double)SizeReport.Mb:0.00} MB exceeds budget {budget / SizeReport.Mb} MB.");
                            result = PlatformExitCode.OverBudget;
                        }

                        var totalCap = profile.maxTotalMB * SizeReport.Mb;
                        if (profile.maxTotalMB > 0 && packaged.TotalBytes > totalCap)
                        {
                            Debug.LogError($"[PlatformSdk] '{id}' total size {packaged.TotalBytes / (double)SizeReport.Mb:0.00} MB exceeds portal cap {profile.maxTotalMB} MB.");
                            result = PlatformExitCode.OverBudget;
                        }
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

        static bool Build(WebBuildCompression mode, string buildDir)
        {
            var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
            if (scenes.Length == 0)
            {
                Debug.LogError("[PlatformSdk] No enabled scenes in Build Settings.");
                return false;
            }

            if (Directory.Exists(buildDir))
            {
                Directory.Delete(buildDir, true);
            }

            var previous = PlayerSettings.WebGL.compressionFormat;
            PlayerSettings.WebGL.compressionFormat = ToUnity(mode);
            try
            {
                Debug.Log($"[PlatformSdk] Unity WebGL build, compression {mode} -> {buildDir}");
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = buildDir,
                    target = BuildTarget.WebGL,
                    targetGroup = BuildTargetGroup.WebGL,
                    options = BuildOptions.None,
                });
                if (report.summary.result != BuildResult.Succeeded)
                {
                    Debug.LogError($"[PlatformSdk] Unity build {report.summary.result}: {report.summary.totalErrors} error(s).");
                    return false;
                }

                return true;
            }
            finally
            {
                PlayerSettings.WebGL.compressionFormat = previous;
            }
        }

        internal static string BuildDir(string outDir, WebBuildCompression mode) => Path.Combine(outDir, "_build", mode.ToString().ToLowerInvariant());

        static WebGLCompressionFormat ToUnity(WebBuildCompression mode)
        {
            switch (mode)
            {
                case WebBuildCompression.Gzip: return WebGLCompressionFormat.Gzip;
                case WebBuildCompression.Brotli: return WebGLCompressionFormat.Brotli;
                default: return WebGLCompressionFormat.Disabled;
            }
        }

        static PortalProfile Profile(string id)
        {
            PortalCatalog.TryGet(id, out var profile);
            return profile;
        }

        static PortalSettings PortalSetting(PlatformSdkSettings settings, string id) => settings.portals.Find(p => p.id == id);
    }
}
