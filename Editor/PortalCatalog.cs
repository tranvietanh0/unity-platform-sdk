using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    [Serializable]
    internal sealed class ExtraFile
    {
        public string name;
        public string content;
    }

    [Serializable]
    internal sealed class PortalProfile
    {
        public string id;
        public string name;
        public string sdkUrl;
        /// <summary>True: the packager writes a script tag. False: the adapter loads the SDK itself after setting its options.</summary>
        public bool sdkTag;
        public string compression; // any | disabled | gzip | brotli
        public int maxInitialMB;
        public int maxTotalMB;
        public bool needsGameId;
        public ExtraFile[] extraFiles;
        /// <summary>Optional pair of marker comments the portal wants around the page body (Poki).</summary>
        public string[] bodyWrap;
        /// <summary>Inline JavaScript that must run before the portal SDK tag (GamePix config).</summary>
        public string headPrelude;
        public bool forbidSpacesInNames;
        /// <summary>True: the SDK tag is synchronous (it blocks the page, so sdkSyncReason must say why). Default is async, so the Unity download starts at once.</summary>
        public bool sdkSync;
        public string sdkSyncReason;
        /// <summary>The build must use Name Files As Hashes (Poki).</summary>
        public bool requireHashedNames;
        /// <summary>Portal-specific wait before the first interstitial (ms) when its docs differ from the 30 s default. -1 = default.</summary>
        public int firstInterstitialDelayMs = -1;
    }

    [Serializable]
    sealed class PortalCatalogDto
    {
        public PortalProfile[] portals;
    }

    /// <summary>Single source of truth for portal facts: Web~/portals.json.</summary>
    internal static class PortalCatalog
    {
        static PortalProfile[] s_all;

        public static IReadOnlyList<PortalProfile> All => s_all ??= Load(Path.Combine(PackagePaths.WebDir, "portals.json"));

        public static PortalProfile[] Load(string path)
        {
            var dto = JsonUtility.FromJson<PortalCatalogDto>(File.ReadAllText(path));
            if (dto?.portals == null || dto.portals.Length == 0)
            {
                throw new InvalidDataException($"{path} has no portals.");
            }

            return dto.portals;
        }

        public static bool TryGet(string id, out PortalProfile profile)
        {
            foreach (var candidate in All)
            {
                if (candidate.id == id)
                {
                    profile = candidate;
                    return true;
                }
            }

            profile = null;
            return false;
        }
    }
}
