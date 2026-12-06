using System.Collections.Generic;
using System.Linq;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>One Aggressive row as the window shows it: its checkbox, its risk and where it stands.</summary>
    internal sealed class AggressiveRow
    {
        public string Id;
        public string Label;
        public string Warning;
        public string Why;
        public string Current;
        public string Target;
        public bool Ticked;
        public bool Met;
    }

    /// <summary>What the Build Window shows for the optimize card, computed in one place so the window has nothing to decide.</summary>
    internal sealed class OptimizeStatus
    {
        public List<OptimizeDiff> Diffs;
        public List<AggressiveRow> Aggressive;
        public bool CanRevert;
        public string Problem;
        /// <summary>How many pending changes come from ticked Aggressive rows.</summary>
        public int RiskyCount => Diffs.Count(d => d.Warning != null);
        public bool IsOptimized => Diffs.Count == 0;
        public string Badge => IsOptimized ? "Optimized" : Diffs.Count == 1 ? "1 setting differs" : $"{Diffs.Count} settings differ";

        /// <summary>Changes whenever the visible card would change, so the window rebuilds it only then.</summary>
        public string Signature => CanRevert + "|" + Problem + "|" + string.Join(";", Diffs.Select(d => d.Id + "=" + d.Current))
            + "|" + string.Join(";", Aggressive.Select(a => a.Id + a.Ticked + a.Current));

        public static OptimizeStatus Of(OptimizeEngine engine) => new OptimizeStatus
        {
            Diffs = engine.Diff(),
            CanRevert = engine.CanRevert,
            Problem = engine.SnapshotProblem,
            Aggressive = engine.AggressiveRows.Select(s => new AggressiveRow
            {
                Id = s.Id, Label = s.Label, Warning = s.Warning, Why = s.Why, Target = s.Target,
                Current = s.Read(), Ticked = engine.IsTicked(s.Id), Met = s.IsMet,
            }).ToList(),
        };
    }

    /// <summary>The Build Window's only way to the optimize engine.</summary>
    internal static class OptimizeService
    {
        public static OptimizeStatus Status() => OptimizeStatus.Of(OptimizeEngine.Default);

        public static void SetTicked(string id, bool on) => OptimizeEngine.Default.SetTicked(id, on);

        public static int Apply() => OptimizeEngine.Default.Apply().Count;

        public static string Revert() => OptimizeEngine.Default.Revert().Message;
    }
}
