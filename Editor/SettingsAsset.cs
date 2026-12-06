using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    internal static class SettingsAsset
    {
        /// <summary>Loads Assets/Settings/PlatformSdkSettings.asset, creating it (and registering it as a preloaded asset) when absent.</summary>
        public static PlatformSdkSettings GetOrCreate()
        {
            var settings = AssetDatabase.LoadAssetAtPath<PlatformSdkSettings>(PlatformSdkSettings.AssetPath);
            if (settings == null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PlatformSdkSettings.AssetPath));
                settings = ScriptableObject.CreateInstance<PlatformSdkSettings>();
                AssetDatabase.CreateAsset(settings, PlatformSdkSettings.AssetPath);
                Debug.Log($"[PlatformSdk] Created {PlatformSdkSettings.AssetPath}.");
            }

            var changed = SyncPortals(settings);
            changed |= RegisterPreloaded(settings);
            if (changed)
            {
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
            }

            return settings;
        }

        /// <summary>Adds an entry for every catalog portal missing from the asset. Portals needing a gameId start disabled.</summary>
        internal static bool SyncPortals(PlatformSdkSettings settings)
        {
            var changed = false;
            foreach (var profile in PortalCatalog.All)
            {
                if (settings.portals.Any(p => p.id == profile.id))
                {
                    continue;
                }

                settings.portals.Add(new PortalSettings { id = profile.id, enabled = !profile.needsGameId, gameId = string.Empty });
                changed = true;
            }

            return changed;
        }

        static bool RegisterPreloaded(PlatformSdkSettings settings)
        {
            var preloaded = PlayerSettings.GetPreloadedAssets().ToList();
            if (preloaded.Contains(settings))
            {
                return false;
            }

            preloaded.Add(settings);
            PlayerSettings.SetPreloadedAssets(preloaded.ToArray());
            return true;
        }
    }
}
