using System;
using System.Collections.Generic;
using System.Linq;

namespace VanhTran.PlatformSdk.Editor
{
    internal enum WebBuildCompression
    {
        Disabled,
        Gzip,
        Brotli,
    }

    /// <summary>Groups portals by the Unity compression they need so each mode costs one Unity build.</summary>
    internal static class BuildPlanner
    {
        /// <summary>Returns the requirement of one portal, or null when any compression is fine.</summary>
        public static WebBuildCompression? Required(PortalProfile profile, PortalSettings settings)
        {
            var overrideMode = settings?.compression ?? CompressionRequirement.Auto;
            switch (overrideMode)
            {
                case CompressionRequirement.Disabled: return WebBuildCompression.Disabled;
                case CompressionRequirement.Gzip: return WebBuildCompression.Gzip;
                case CompressionRequirement.Brotli: return WebBuildCompression.Brotli;
            }

            switch (profile.compression)
            {
                case "any": return null;
                case "disabled": return WebBuildCompression.Disabled;
                case "gzip": return WebBuildCompression.Gzip;
                case "brotli": return WebBuildCompression.Brotli;
                default: throw new InvalidOperationException($"Portal '{profile.id}': unknown compression '{profile.compression}' in portals.json.");
            }
        }

        /// <summary>
        /// Portals with no preference ride the Disabled build when one exists, else the first build already needed,
        /// else a Disabled build. Result keys are the builds to run, in a stable order.
        /// </summary>
        public static Dictionary<WebBuildCompression, List<string>> Plan(IEnumerable<(string id, WebBuildCompression? required)> portals)
        {
            var list = portals.ToList();
            var plan = new Dictionary<WebBuildCompression, List<string>>();
            foreach (var (id, required) in list.Where(p => p.required.HasValue))
            {
                Add(plan, required.Value, id);
            }

            var flexible = list.Where(p => !p.required.HasValue).Select(p => p.id).ToList();
            if (flexible.Count == 0)
            {
                return plan;
            }

            var target = plan.ContainsKey(WebBuildCompression.Disabled) || plan.Count == 0
                ? WebBuildCompression.Disabled
                : plan.Keys.OrderBy(k => k).First();
            flexible.ForEach(id => Add(plan, target, id));
            return plan;
        }

        static void Add(Dictionary<WebBuildCompression, List<string>> plan, WebBuildCompression mode, string id)
        {
            if (!plan.TryGetValue(mode, out var ids))
            {
                plan[mode] = ids = new List<string>();
            }

            ids.Add(id);
        }
    }
}
