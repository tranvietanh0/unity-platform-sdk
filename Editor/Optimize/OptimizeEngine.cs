using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    internal readonly struct OptimizeDiff
    {
        public readonly string Id;
        public readonly string Label;
        public readonly string Current;
        public readonly string Target;
        public readonly string Why;

        public OptimizeDiff(OptimizeSetting setting, string current)
        {
            Id = setting.Id;
            Label = setting.Label;
            Current = current;
            Target = setting.Target;
            Why = setting.Why;
        }
    }

    /// <summary>Diff, apply and revert over a settings table. The Build Window and the H5 preset both go through here; the table and the snapshot file are injectable for tests.</summary>
    internal sealed class OptimizeEngine
    {
        public static OptimizeEngine Default => new OptimizeEngine(OptimizeTable.All, OptimizeSnapshot.DefaultPath);

        readonly IReadOnlyList<OptimizeSetting> table;
        readonly string snapshotPath;

        public OptimizeEngine(IReadOnlyList<OptimizeSetting> table, string snapshotPath)
        {
            this.table = table;
            this.snapshotPath = snapshotPath;
        }

        public bool CanRevert => OptimizeSnapshot.Load(snapshotPath) != null;

        /// <summary>Only the settings that differ from their target, in table order.</summary>
        public List<OptimizeDiff> Diff()
        {
            var diffs = new List<OptimizeDiff>();
            foreach (var setting in table)
            {
                var current = setting.Read();
                if (current != setting.Target)
                {
                    diffs.Add(new OptimizeDiff(setting, current));
                }
            }

            return diffs;
        }

        /// <summary>
        /// Captures the previous value of every setting it changes (a setting already in the snapshot keeps its ORIGINAL value, so applying twice never loses it), then applies them.
        /// Returns the diffs that were applied.
        /// </summary>
        public List<OptimizeDiff> Apply()
        {
            var diffs = Diff();
            if (diffs.Count == 0)
            {
                return diffs;
            }

            var snapshot = OptimizeSnapshot.Load(snapshotPath) ?? new OptimizeSnapshot();
            var byId = table.ToDictionary(s => s.Id);
            foreach (var diff in diffs.Where(d => !snapshot.Has(d.Id)))
            {
                var setting = byId[diff.Id];
                snapshot.Add(setting.Id, (setting.Capture ?? setting.Read)());
            }

            snapshot.Save(snapshotPath); // before the first write: a crash mid-apply is still revertable
            foreach (var diff in diffs)
            {
                byId[diff.Id].Apply();
            }

            Persist();
            Debug.Log($"[PlatformSdk] Max WebGL optimize applied {diffs.Count} setting(s):\n  " + string.Join("\n  ", diffs.Select(d => $"{d.Label}: {d.Current} -> {d.Target}")));
            return diffs;
        }

        /// <summary>Restores every captured value and deletes the snapshot. Returns how many settings were restored.</summary>
        public int Revert()
        {
            var snapshot = OptimizeSnapshot.Load(snapshotPath);
            if (snapshot == null)
            {
                return 0;
            }

            var byId = table.ToDictionary(s => s.Id);
            var restored = 0;
            foreach (var entry in snapshot.entries.Where(e => byId.ContainsKey(e.id)))
            {
                byId[entry.id].Restore(entry.value);
                restored++;
            }

            Persist();
            System.IO.File.Delete(snapshotPath);
            Debug.Log($"[PlatformSdk] Reverted {restored} setting(s) to their pre-optimize values.");
            return restored;
        }

        static void Persist()
        {
            AssetDatabase.SaveAssets();
        }
    }
}
