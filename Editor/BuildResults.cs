using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>One packaged portal of a run: what the result table shows and what build-manifest.json carries.</summary>
    [Serializable]
    internal sealed class PortalResult
    {
        public string portal;
        public string compression;
        public long initialBytes;
        public long totalBytes;
        public long zipBytes;
        public long budgetBytes;
        public bool passed;
        public string message;
        /// <summary>Zip path relative to the output folder (forward slashes); empty when no zip was written.</summary>
        public string zip;
    }

    /// <summary>Turns size-report.json into result rows.</summary>
    internal static class BuildResults
    {
        public static SizeReportFile LoadReport(string outDir)
        {
            var path = Path.Combine(outDir, SizeReportFile.FileName);
            return File.Exists(path) ? JsonUtility.FromJson<SizeReportFile>(File.ReadAllText(path)) : null;
        }

        /// <summary>UTC time the size report was written, "yyyy-MM-dd HH:mm:ss UTC"; "" when there is no report.</summary>
        public static string Stamp(string outDir)
        {
            var path = Path.Combine(outDir, SizeReportFile.FileName);
            return File.Exists(path) ? File.GetLastWriteTimeUtc(path).ToString("yyyy-MM-dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture) + " UTC" : string.Empty;
        }

        public static List<PortalResult> Load(string outDir) => FromReport(LoadReport(outDir), outDir, ZipLength);

        public static List<PortalResult> FromReport(SizeReportFile report, string outDir, Func<string, long> zipLength)
        {
            if (report == null)
            {
                return new List<PortalResult>();
            }

            return report.portals.Select(p => new PortalResult
            {
                portal = p.portal,
                compression = p.compression ?? string.Empty,
                initialBytes = p.initialBytes,
                totalBytes = p.totalBytes,
                zipBytes = string.IsNullOrEmpty(p.zip) ? 0 : zipLength(p.zip),
                budgetBytes = p.budgetBytes,
                passed = p.passed,
                message = p.message ?? string.Empty,
                zip = Relative(outDir, p.zip),
            }).ToList();
        }

        public static string Mb(long bytes) => (bytes / (double)SizeReport.Mb).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);

        static string Relative(string outDir, string zip)
        {
            if (string.IsNullOrEmpty(zip))
            {
                return string.Empty;
            }

            var relative = Path.GetRelativePath(outDir, zip);
            return (relative.StartsWith("..") ? zip : relative).Replace(Path.DirectorySeparatorChar, '/');
        }

        static long ZipLength(string path) => File.Exists(path) ? new FileInfo(path).Length : 0;
    }
}
