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
        /// <summary>The row's own captured field values before Apply (never a whole asset, never instance ids).</summary>
        public string value;
        /// <summary>What the row read after Apply; Revert only restores a row that still reads this. Empty = Apply did not finish.</summary>
        public string applied;
    }

    /// <summary>What "Apply" changed, so Revert can undo exactly that. Library/PlatformSdk by default, never committed.</summary>
    [Serializable]
    internal sealed class OptimizeSnapshot
    {
        public int version = 1;
        public string capturedAtUtc;
        public List<SnapshotEntry> entries = new List<SnapshotEntry>();

        public static string DefaultPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "Library", "PlatformSdk", "optimize-snapshot.json");

        public SnapshotEntry Find(string id) => entries.FirstOrDefault(e => e.id == id);

        public void Add(string id, string value) => entries.Add(new SnapshotEntry { id = id, value = value });

        /// <summary>Null and no error when there is no snapshot; null plus an error when the file exists but is unreadable.</summary>
        public static OptimizeSnapshot Load(string path, out string error)
        {
            error = null;
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                var snapshot = JsonUtility.FromJson<OptimizeSnapshot>(File.ReadAllText(path));
                if (snapshot == null || snapshot.version != 1 || string.IsNullOrEmpty(snapshot.capturedAtUtc) || snapshot.entries == null)
                {
                    error = "unexpected content";
                    return null;
                }

                return snapshot;
            }
            catch (ArgumentException e)
            {
                error = e.Message;
                return null;
            }
        }

        public void Save(string path)
        {
            capturedAtUtc = DateTime.UtcNow.ToString("o");
            AtomicFile.Write(path, JsonUtility.ToJson(this, true));
        }
    }
}
