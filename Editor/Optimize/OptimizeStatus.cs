using System.Collections.Generic;
using System.Linq;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>What the Build Window shows for the optimize card, computed in one place so the window has nothing to decide.</summary>
    internal sealed class OptimizeStatus
    {
        public List<OptimizeDiff> Diffs;
        public bool CanRevert;
        public bool IsOptimized => Diffs.Count == 0;
        public string Badge => IsOptimized ? "Optimized" : Diffs.Count == 1 ? "1 setting differs" : $"{Diffs.Count} settings differ";

        /// <summary>Changes whenever the visible list would change, so the window rebuilds it only then.</summary>
        public string Signature => CanRevert + "|" + string.Join(";", Diffs.Select(d => d.Id + "=" + d.Current));

        public static OptimizeStatus Of(OptimizeEngine engine) => new OptimizeStatus { Diffs = engine.Diff(), CanRevert = engine.CanRevert };
    }
}
