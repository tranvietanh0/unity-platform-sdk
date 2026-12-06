using System.Collections.Generic;
using System.Linq;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>
    /// The "H5 release" PlayerSettings preset: the SAFE tier of <see cref="OptimizeTable"/>. Opt-in only: it runs from a menu item or an explicit
    /// CLI flag, never during a build. It goes through <see cref="OptimizeEngine"/>, so it takes a snapshot and logs every old -> new value.
    /// The Build Window's Apply adds the Aggressive rows the project ticked.
    /// </summary>
    internal static class H5ReleasePreset
    {
        public static IReadOnlyList<string> Describe() => OptimizeTable.InTier(OptimizeTier.Safe).Select(s => $"{s.Label}: {s.Target} ({s.Why})").ToList();

        public static void Apply() => OptimizeEngine.Default.Apply(true);
    }
}
