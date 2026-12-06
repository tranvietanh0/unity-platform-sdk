using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Pure decisions and text formats of the optimize rows, kept apart from PlayerSettings so they can be tested without touching a project.</summary>
    internal static class OptimizeRules
    {
        public const int InitialMemoryMb = 32;

        /// <summary>Initial heap is only ever LOWERED: a project that chose 16 keeps 16, one that chose 256 goes to 32.</summary>
        public static int InitialMemoryAfter(int current) => current > InitialMemoryMb ? InitialMemoryMb : current;

        /// <summary>"levelIndex|levelName|field=value;field=value": one quality level, only the fields the row owns.</summary>
        public static string EncodeLevel(int index, string name, IEnumerable<KeyValuePair<string, int>> fields) =>
            index.ToString(CultureInfo.InvariantCulture) + "|" + System.Uri.EscapeDataString(name ?? string.Empty) + "|" + string.Join(";", fields.Select(f => f.Key + "=" + f.Value.ToString(CultureInfo.InvariantCulture)));

        public static bool TryDecodeLevel(string text, out int index, out string name, out Dictionary<string, int> fields)
        {
            index = -1;
            name = null;
            fields = new Dictionary<string, int>();
            var parts = text.Split(new[] { '|' }, 3);
            if (parts.Length != 3 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out index))
            {
                return false;
            }

            name = System.Uri.UnescapeDataString(parts[1]);
            foreach (var pair in parts[2].Split(new[] { ';' }, System.StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = pair.Split('=');
                if (kv.Length != 2 || !int.TryParse(kv[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                {
                    return false;
                }

                fields[kv[0]] = value;
            }

            return true;
        }

        /// <summary>"useDefault;API,API": the graphics API list plus whether it was the automatic one.</summary>
        public static string EncodeApis(bool useDefault, IEnumerable<string> apis) => useDefault + ";" + string.Join(",", apis);

        public static bool TryDecodeApis(string text, out bool useDefault, out string[] apis)
        {
            useDefault = false;
            apis = new string[0];
            var parts = text.Split(new[] { ';' }, 2);
            if (parts.Length != 2 || !bool.TryParse(parts[0], out useDefault))
            {
                return false;
            }

            apis = parts[1].Split(new[] { ',' }, System.StringSplitOptions.RemoveEmptyEntries);
            return true;
        }
    }
}
