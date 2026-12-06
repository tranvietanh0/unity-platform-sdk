using System.Collections.Generic;
using System.IO;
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
        public readonly string Warning;

        public OptimizeDiff(OptimizeSetting setting, string current)
        {
            Id = setting.Id;
            Label = setting.Label;
            Current = current;
            Target = setting.Target;
            Why = setting.Why;
            Warning = setting.Warning;
        }
    }

    internal sealed class RevertReport
    {
        public readonly List<string> Restored = new List<string>();
        /// <summary>Rows left alone, each "label: reason" (changed since apply, unknown row).</summary>
        public readonly List<string> Skipped = new List<string>();

        public string Message => $"Reverted {Restored.Count} setting(s)." + (Skipped.Count == 0 ? string.Empty : "\nLeft as they are:\n  " + string.Join("\n  ", Skipped));
    }

    /// <summary>
    /// Diff, apply and revert over a settings table: every Safe row plus the Aggressive rows the project ticked. The table, the snapshot
    /// file and the tick file are injectable for tests. Only the Build Window service and the H5 preset call this.
    /// </summary>
    internal sealed class OptimizeEngine
    {
        static OptimizeEngine s_default;

        public static OptimizeEngine Default => s_default ??= new OptimizeEngine(OptimizeTable.All, OptimizeSnapshot.DefaultPath, OptimizeTicks.DefaultPath);

        readonly IReadOnlyList<OptimizeSetting> table;
        readonly string snapshotPath;
        readonly string ticksPath;
        string loggedProblem;

        public OptimizeEngine(IReadOnlyList<OptimizeSetting> table, string snapshotPath, string ticksPath)
        {
            this.table = table;
            this.snapshotPath = snapshotPath;
            this.ticksPath = ticksPath;
        }

        public IEnumerable<OptimizeSetting> AggressiveRows => table.Where(s => s.Tier == OptimizeTier.Aggressive);

        public bool IsTicked(string id) => OptimizeTicks.Has(ticksPath, id);

        public void SetTicked(string id, bool on) => OptimizeTicks.Set(ticksPath, id, on);

        public bool CanRevert => TryLoad() != null;

        /// <summary>Non-null when a snapshot file exists but cannot be read; Revert is then off.</summary>
        public string SnapshotProblem
        {
            get
            {
                OptimizeSnapshot.Load(snapshotPath, out var error);
                return error;
            }
        }

        /// <summary>Safe rows, plus ticked Aggressive rows unless <paramref name="safeOnly"/>.</summary>
        public List<OptimizeSetting> Active(bool safeOnly) => table.Where(s => s.Tier == OptimizeTier.Safe || (!safeOnly && IsTicked(s.Id))).ToList();

        /// <summary>Only the active settings that are not met, in table order.</summary>
        public List<OptimizeDiff> Diff(bool safeOnly = false) => Active(safeOnly).Where(s => !s.IsMet).Select(s => new OptimizeDiff(s, s.Read())).ToList();

        /// <summary>
        /// Captures each row's own previous values (a row already in the snapshot keeps its ORIGINAL), saves the snapshot BEFORE the first write
        /// (a crash mid-apply is still revertable), applies, then records what each row reads so Revert can tell a later edit from its own change.
        /// </summary>
        public List<OptimizeDiff> Apply(bool safeOnly = false)
        {
            var diffs = Diff(safeOnly);
            if (diffs.Count == 0)
            {
                return diffs;
            }

            var snapshot = TryLoad() ?? new OptimizeSnapshot();
            var byId = table.ToDictionary(s => s.Id);
            foreach (var diff in diffs.Where(d => snapshot.Find(d.Id) == null))
            {
                var setting = byId[diff.Id];
                snapshot.Add(setting.Id, (setting.Capture ?? setting.Read)());
            }

            snapshot.Save(snapshotPath);
            foreach (var diff in diffs)
            {
                byId[diff.Id].Apply();
            }

            Persist();
            foreach (var diff in diffs)
            {
                snapshot.Find(diff.Id).applied = byId[diff.Id].Read();
            }

            snapshot.Save(snapshotPath);
            Debug.Log($"[PlatformSdk] Optimize applied {diffs.Count} setting(s):\n  " + string.Join("\n  ", diffs.Select(d => $"{d.Label}: {d.Current} -> {byId[d.Id].Read()}")));
            return diffs;
        }

        /// <summary>Restores every row that still reads what Apply left; a row edited since is skipped and reported. Deletes the snapshot.</summary>
        public RevertReport Revert()
        {
            var report = new RevertReport();
            var snapshot = TryLoad();
            if (snapshot == null)
            {
                return report;
            }

            var byId = table.ToDictionary(s => s.Id);
            foreach (var entry in snapshot.entries)
            {
                if (!byId.TryGetValue(entry.id, out var setting))
                {
                    report.Skipped.Add($"{entry.id}: unknown setting");
                }
                else if (!string.IsNullOrEmpty(entry.applied) && setting.Read() != entry.applied)
                {
                    report.Skipped.Add($"{setting.Label}: changed since apply (now {setting.Read()})");
                }
                else
                {
                    setting.Restore(entry.value);
                    report.Restored.Add(setting.Label);
                }
            }

            Persist();
            File.Delete(snapshotPath);
            Debug.Log("[PlatformSdk] " + report.Message);
            return report;
        }

        OptimizeSnapshot TryLoad()
        {
            var snapshot = OptimizeSnapshot.Load(snapshotPath, out var error);
            if (error != null && loggedProblem != error)
            {
                loggedProblem = error;
                Debug.LogError($"[PlatformSdk] {snapshotPath} is unreadable ({error}); Revert is off. Delete the file to clear this.");
            }

            return snapshot;
        }

        static void Persist() => AssetDatabase.SaveAssets();
    }
}
