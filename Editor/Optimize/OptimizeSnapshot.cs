using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    [Serializable]
    internal sealed class SnapshotEntry
    {
        public string id;
        public string value;
    }

    /// <summary>The values captured before "Max WebGL optimize" changed them, kept in a JSON file (Library/PlatformSdk by default, never committed) so Revert survives a domain reload.</summary>
    [Serializable]
    internal sealed class OptimizeSnapshot
    {
        public string capturedAtUtc;
        public List<SnapshotEntry> entries = new List<SnapshotEntry>();

        public static string DefaultPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library", "PlatformSdk", "optimize-snapshot.json");

        public bool Has(string id) => entries.Any(e => e.id == id);

        public void Add(string id, string value) => entries.Add(new SnapshotEntry { id = id, value = value });

        public static OptimizeSnapshot Load(string path) => File.Exists(path) ? JsonUtility.FromJson<OptimizeSnapshot>(File.ReadAllText(path)) : null;

        public void Save(string path)
        {
            capturedAtUtc = DateTime.UtcNow.ToString("o");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(this, true));
        }
    }
}
