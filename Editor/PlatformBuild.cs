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
                    if (!Build(mode, BuildDir(outDir, mode), NeedsHashedNames(plan[mode])))
                    {
                        return PlatformExitCode.BuildFailed;
                    }
                }
            }

            return PackageAll(plan, ids, outDir, settings, PlayerSettings.productName, PlayerSettings.bundleVersion);
        }

        internal static PlatformExitCode PackageAll(System.Collections.Generic.Dictionary<WebBuildCompression, System.Collections.Generic.List<string>> plan,
            System.Collections.Generic.List<string> ids, string outDir, PlatformSdkSettings settings, string gameName, string version)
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
                            result = PlatformExitCode.OverBudget;
                            continue;
                        }

                        PlatformPackager.WriteZip(staged);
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

        /// <summary>True when any portal of a build group requires Name Files As Hashes (Poki).</summary>
        internal static bool NeedsHashedNames(System.Collections.Generic.IEnumerable<string> ids) => ids.Any(id => Profile(id)?.requireHashedNames == true);

        static bool Build(WebBuildCompression mode, string buildDir, bool hashedNames)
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
            var previousHashed = PlayerSettings.WebGL.nameFilesAsHashes;
            PlayerSettings.WebGL.compressionFormat = ToUnity(mode);
            if (hashedNames)
            {
                PlayerSettings.WebGL.nameFilesAsHashes = true; // a portal of this group (Poki) requires it
            }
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
                PlayerSettings.WebGL.nameFilesAsHashes = previousHashed;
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
