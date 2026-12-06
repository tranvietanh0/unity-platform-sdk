using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    [Serializable]
    internal sealed class SizeFileEntry
    {
        public string name;
        public long raw;
        public long gzip;
        public long brotli;
    }

    [Serializable]
    internal sealed class SizePortalEntry
    {
        public string portal;
        public long initialBytes;
        public long totalBytes;
        public long budgetBytes;
        public bool passed;
        public string message;
        public string zip;
        /// <summary>The Unity build mode this portal was packaged from: Disabled, Gzip or Brotli.</summary>
        public string compression;
        public List<SizeFileEntry> files = new List<SizeFileEntry>();
    }

    /// <summary>Machine-readable twin of the size report: written to dist/size-report.json and logged as one "PSDK_SIZE_REPORT" line.</summary>
    [Serializable]
    internal sealed class SizeReportFile
    {
        public const string FileName = "size-report.json";
        public const string LogMarker = "PSDK_SIZE_REPORT ";
        public List<SizePortalEntry> portals = new List<SizePortalEntry>();

        public void Add(string portal, IReadOnlyList<ArtifactSize> artifacts, long totalBytes, long budgetBytes, string failure, string zip, string compression = "")
        {
            portals.Add(new SizePortalEntry
            {
                portal = portal,
                initialBytes = SizeReport.InitialBytes(artifacts),
                totalBytes = totalBytes,
                budgetBytes = budgetBytes,
                passed = string.IsNullOrEmpty(failure),
                message = failure ?? string.Empty,
                zip = zip ?? string.Empty,
                compression = compression ?? string.Empty,
                files = artifacts.Select(a => new SizeFileEntry { name = a.Name, raw = a.Raw, gzip = a.Gzip, brotli = a.Brotli }).ToList(),
            });
        }

        public void Write(string outDir)
        {
            var json = JsonUtility.ToJson(this);
            Directory.CreateDirectory(outDir);
            File.WriteAllText(Path.Combine(outDir, FileName), json);
            Debug.Log(LogMarker + json);
        }
    }
}
