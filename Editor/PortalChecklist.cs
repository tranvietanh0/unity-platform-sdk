using System.Collections.Generic;
using System.Linq;
using UnityEditor;

namespace VanhTran.PlatformSdk.Editor
{
    internal sealed class PortalRow
    {
        public string Id;
        public string Name;
        public bool Enabled;
        public bool NeedsGameId;
        public string GameId;
        public CompressionRequirement CompressionOverride;
        /// <summary>What the build will use for this portal (portals.json default or the settings override).</summary>
        public string Compression;
        /// <summary>Null when the portal's gameId is fine.</summary>
        public string Warning;
    }

    /// <summary>The Build Window's portal checklist: portals.json is the catalog, PlatformSdkSettings the switchboard. All reads and edits live here, not in the window.</summary>
    internal static class PortalChecklist
    {
        public static PortalRow Row(PlatformSdkSettings settings, string id) => Rows(settings).First(r => r.Id == id);

        public static List<PortalRow> Rows(PlatformSdkSettings settings)
        {
            return PortalCatalog.All.Select(profile =>
            {
                var setting = Find(settings, profile.id);
                return new PortalRow
                {
                    Id = profile.id,
                    Name = profile.name,
                    Enabled = setting != null && setting.enabled,
                    NeedsGameId = profile.needsGameId,
                    GameId = setting?.gameId ?? string.Empty,
                    CompressionOverride = setting?.compression ?? CompressionRequirement.Auto,
                    Compression = DescribeCompression(profile, setting),
                    Warning = PortalSelection.Validate(profile, setting),
                };
            }).ToList();
        }

        /// <summary>Empty when a build can start; otherwise the reasons (nothing enabled, or an enabled portal with a bad gameId).</summary>
        public static List<string> BlockingProblems(PlatformSdkSettings settings)
        {
            var enabled = PortalSelection.Resolve(new string[0], settings);
            if (enabled.Count == 0)
            {
                return new List<string> { "No portal is enabled. Tick at least one." };
            }

            return PortalSelection.Validate(enabled, settings);
        }

        public static void SetEnabled(PlatformSdkSettings settings, string id, bool value) => Edit(settings, id, p => p.enabled = value);

        public static void SetGameId(PlatformSdkSettings settings, string id, string value) => Edit(settings, id, p => p.gameId = value?.Trim() ?? string.Empty);

        public static void SetCompression(PlatformSdkSettings settings, string id, CompressionRequirement value) => Edit(settings, id, p => p.compression = value);

        static string DescribeCompression(PortalProfile profile, PortalSettings setting)
        {
            var mode = BuildPlanner.Required(profile, setting);
            return mode.HasValue ? mode.Value.ToString() : "Any";
        }

        static PortalSettings Find(PlatformSdkSettings settings, string id) => settings.portals.Find(p => p.id == id);

        static void Edit(PlatformSdkSettings settings, string id, System.Action<PortalSettings> change)
        {
            var portal = Find(settings, id);
            if (portal == null)
            {
                SettingsAsset.SyncPortals(settings);
                portal = Find(settings, id);
            }

            if (portal == null)
            {
                throw new System.ArgumentException($"Unknown portal '{id}'.");
            }

            Undo.RecordObject(settings, "Platform SDK portal settings");
            change(portal);
            EditorUtility.SetDirty(settings);
            if (AssetDatabase.Contains(settings))
            {
                AssetDatabase.SaveAssetIfDirty(settings);
            }
        }
    }
}
