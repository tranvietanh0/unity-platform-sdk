using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Build once per needed compression mode, then package every portal from the matching build.</summary>
    public static partial class PlatformBuild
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

        internal static PlatformExitCode Run(BuildRequest request) => Run(request, SettingsAsset.GetOrCreate());

        /// <summary>
        /// A run that is not -listPortals ALWAYS ends with a fresh build-manifest.json (and never leaves an older run's size report behind):
        /// the studio reads these files, so a stale "passed" must not survive a failed or cancelled run.
        /// </summary>
        internal static PlatformExitCode Run(BuildRequest request, PlatformSdkSettings settings)
        {
            var outDir = Path.GetFullPath(request.OutDir);
            if (request.ListPortals)
            {
                return ListPortals(settings, outDir);
            }

            BuildManifest.DeleteStale(outDir);
            var code = PlatformExitCode.PackageFailed; // what an unexpected exception leaves behind
            try
            {
                code = RunBuild(request, settings, outDir);
                return code;
            }
            finally
            {
                BuildManifest.EnsureWritten(outDir, PlayerSettings.productName, PlayerSettings.bundleVersion, code);
            }
        }

        static PlatformExitCode RunBuild(BuildRequest request, PlatformSdkSettings settings, string outDir)
        {
            H5ReleasePreset.ApplyFor(OptimizeEngine.Default, request.ApplyPreset, request.ApplyOptimize);

            var ids = PortalSelection.Resolve(request.Portals, settings);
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

            var invalid = PortalSelection.Validate(ids, settings);
            if (invalid.Count > 0)
            {
                invalid.ForEach(e => Debug.LogError($"[PlatformSdk] {e}"));
                return PlatformExitCode.InvalidSettings;
            }

            var plan = BuildPlanner.Plan(ids.Select(id => (id, BuildPlanner.Required(Profile(id), PortalSetting(settings, id)))));
            request.Progress?.Begin((request.PackageOnly ? 0 : plan.Count) + ids.Count);
            if (!request.PackageOnly)
            {
                WebTemplateInstaller.EnsureInstalled();
                foreach (var mode in plan.Keys.OrderBy(k => k))
                {
                    if (request.Progress != null && request.Progress.Step($"Unity WebGL build ({mode})"))
                    {
                        return PlatformExitCode.Cancelled;
                    }

                    try
                    {
                        if (!Build(mode, BuildDir(outDir, mode), NeedsHashedNames(plan[mode])))
                        {
                            return PlatformExitCode.BuildFailed;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        return PlatformExitCode.Cancelled; // the user cancelled in Unity's own build dialog
                    }
                }
            }

            return PackageAll(plan, ids, outDir, settings, PlayerSettings.productName, PlayerSettings.bundleVersion, request.Progress);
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
                if (report.summary.result == BuildResult.Cancelled)
                {
                    throw new OperationCanceledException();
                }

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
