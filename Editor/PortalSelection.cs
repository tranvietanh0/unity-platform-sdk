using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Which portals a CLI run packages and whether their settings are fit to ship. portals.json is the catalog, PlatformSdkSettings the switchboard.</summary>
    internal static class PortalSelection
    {
        public const string All = "all";
        static readonly Regex Placeholder = new Regex("^REPLACE_WITH", RegexOptions.IgnoreCase);
        static readonly Regex IdShape = new Regex("^[A-Za-z0-9][A-Za-z0-9._-]*$");

        [Serializable]
        sealed class PortalRow
        {
            public string id;
            public bool enabled;
            public string compression;
            public bool configured;
        }

        /// <summary>"all" (or no -portals at all) means every portal enabled in the settings asset; explicit ids are kept in order.</summary>
        public static List<string> Resolve(IEnumerable<string> requested, PlatformSdkSettings settings)
        {
            var enabled = settings.portals.Where(p => p.enabled).Select(p => p.id);
            var ids = new List<string>();
            var list = requested.ToList();
            if (list.Count == 0)
            {
                return enabled.ToList();
            }

            foreach (var id in list)
            {
                ids.AddRange(string.Equals(id, All, StringComparison.OrdinalIgnoreCase) ? enabled : new[] { id });
            }

            return ids.Distinct().ToList();
        }

        /// <summary>Null when the portal's gameId is usable. A blank id is only fine for a portal that does not need one.</summary>
        public static string Validate(PortalProfile profile, PortalSettings portal)
        {
            var field = $"PlatformSdkSettings.portals['{profile.id}'].gameId";
            var gameId = portal?.gameId;
            if (string.IsNullOrWhiteSpace(gameId))
            {
                return profile.needsGameId ? $"Portal '{profile.id}' needs a gameId: set {field}." : null;
            }

            if (Placeholder.IsMatch(gameId.Trim()) || !IdShape.IsMatch(gameId))
            {
                return $"Portal '{profile.id}' has a placeholder or invalid gameId '{gameId}': set a real id in {field}.";
            }

            return null;
        }

        public static List<string> Validate(IEnumerable<string> ids, PlatformSdkSettings settings)
        {
            var errors = new List<string>();
            foreach (var id in ids)
            {
                if (PortalCatalog.TryGet(id, out var profile) && Validate(profile, settings.portals.Find(p => p.id == id)) is string error)
                {
                    errors.Add(error);
                }
            }

            return errors;
        }

        /// <summary>JSON array of {id, enabled, compression, configured} for every catalog portal, so tooling never hard-codes the list.</summary>
        public static string ListJson(PlatformSdkSettings settings)
        {
            var rows = PortalCatalog.All.Select(profile =>
            {
                var setting = settings.portals.Find(p => p.id == profile.id);
                return JsonUtility.ToJson(new PortalRow
                {
                    id = profile.id,
                    enabled = setting != null && setting.enabled,
                    compression = profile.compression,
                    configured = Validate(profile, setting) == null,
                });
            });
            return "[" + string.Join(",", rows) + "]";
        }
    }
}
