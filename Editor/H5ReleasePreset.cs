using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>
    /// The "H5 release" PlayerSettings preset: the Core group of <see cref="OptimizeTable"/>. Opt-in only: it runs from a menu item
    /// or an explicit CLI flag, never during a build. The Build Window's "Max WebGL optimize" applies Core plus Extras.
    /// </summary>
    internal static class H5ReleasePreset
    {
        public static IReadOnlyList<string> Describe() => OptimizeTable.InGroup(OptimizeGroup.Core).Select(s => $"{s.Label}: {s.Target} ({s.Why})").ToList();

        public static void Apply()
        {
            foreach (var setting in OptimizeTable.InGroup(OptimizeGroup.Core))
            {
                setting.Apply();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[PlatformSdk] Applied H5 release preset:\n  " + string.Join("\n  ", Describe()));
        }
    }
}
