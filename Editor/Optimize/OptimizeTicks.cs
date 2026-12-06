using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>
    /// Which Aggressive rows a project opted into: ProjectSettings/PlatformSdkOptimize.json, so the choice is committed with the project.
    /// Format: {"version":1,"aggressive":["colorSpace","quality"]}. A missing or unreadable file means nothing is ticked.
    /// </summary>
    [Serializable]
    internal sealed class OptimizeTicks
    {
        public const string FileName = "PlatformSdkOptimize.json";
        public int version = 1;
        public List<string> aggressive = new List<string>();

        public static string DefaultPath => Path.Combine(Path.GetDirectoryName(Application.dataPath), "ProjectSettings", FileName);

        public static OptimizeTicks Load(string path)
        {
            if (!File.Exists(path))
            {
                return new OptimizeTicks();
            }

            try
            {
                return JsonUtility.FromJson<OptimizeTicks>(File.ReadAllText(path)) ?? new OptimizeTicks();
            }
            catch (ArgumentException e)
            {
                Debug.LogError($"[PlatformSdk] {path} is not valid JSON, treating every aggressive row as unticked: {e.Message}");
                return new OptimizeTicks();
            }
        }

        public static bool Has(string path, string id) => Load(path).aggressive.Contains(id);

        public static void Set(string path, string id, bool on)
        {
            var ticks = Load(path);
            ticks.aggressive.Remove(id);
            if (on)
            {
                ticks.aggressive.Add(id);
            }

            ticks.aggressive = ticks.aggressive.Distinct().OrderBy(i => i, StringComparer.Ordinal).ToList(); // stable order: a clean diff in git
            AtomicFile.Write(path, JsonUtility.ToJson(ticks, true));
        }
    }
}
