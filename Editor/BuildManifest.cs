using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>
    /// dist/build-manifest.json: one machine-readable record of a package run for tooling (the H5 Studio dashboard). Schema is documented in the README.
    /// Written for every package run, CLI or window, including failed and cancelled ones (see <c>result</c>).
    /// </summary>
    [Serializable]
    internal sealed class BuildManifest
    {
        public const string FileName = "build-manifest.json";
        public const int Schema = 1;

        public int schemaVersion = Schema;
        public string game;
        public string version;
        public string sdkVersion;
        public string unityVersion;
        /// <summary>HEAD of the project's git repo, or "" when there is none.</summary>
        public string commit;
        public string timestampUtc;
        /// <summary>Absolute output folder.</summary>
        public string outDir;
        public int exitCode;
        public string result;
        /// <summary>True only when the run exited Ok and every portal passed its gate.</summary>
        public bool passed;
        public List<PortalResult> portals = new List<PortalResult>();

        public static BuildManifest Create(string game, string version, string sdkVersion, string unityVersion, string commit,
            DateTime nowUtc, string outDir, PlatformExitCode code, IEnumerable<PortalResult> portals)
        {
            var list = portals.ToList();
            return new BuildManifest
            {
                game = game, version = version, sdkVersion = sdkVersion, unityVersion = unityVersion, commit = commit ?? string.Empty,
                timestampUtc = nowUtc.ToString("yyyy-MM-ddTHH:mm:ssZ"),
                outDir = outDir,
                exitCode = (int)code,
                result = code.ToString(),
                passed = code == PlatformExitCode.Ok && list.Count > 0 && list.All(p => p.passed),
                portals = list,
            };
        }

        /// <summary>Builds the manifest for a finished package run from its size report and the live Editor facts.</summary>
        public static void WriteFor(string outDir, string game, string version, PlatformExitCode code, SizeReportFile report)
        {
            var portals = BuildResults.FromReport(report, outDir, p => File.Exists(p) ? new FileInfo(p).Length : 0);
            Create(game, version, PackagePaths.Version, Application.unityVersion, GitInfo.HeadSha(), DateTime.UtcNow, outDir, code, portals).Write(outDir);
        }

        public void Write(string folder)
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, FileName), JsonUtility.ToJson(this, true));
        }
    }
}
