using System;
using System.Collections.Generic;
using UnityEngine;

namespace VanhTran.PlatformSdk
{
    public enum CompressionRequirement
    {
        /// <summary>Use the default of the portal profile (portals.json).</summary>
        Auto,
        Disabled,
        Gzip,
        Brotli,
    }

    public enum SimulatedAdResult
    {
        Success,
        Fail,
    }

    [Serializable]
    public sealed class PortalSettings
    {
        public string id;
        public bool enabled;
        /// <summary>GameDistribution / GameMonetize game id. Empty for portals that do not need one.</summary>
        public string gameId;
        public CompressionRequirement compression;
    }

    /// <summary>
    /// Project wide SDK settings. One asset, created by Tools/Platform SDK/Select Settings
    /// and registered as a preloaded asset so a player build can read it without Resources.
    /// </summary>
    public sealed class PlatformSdkSettings : ScriptableObject
    {
        public const string AssetPath = "Assets/Settings/PlatformSdkSettings.asset";

        public List<PortalSettings> portals = new List<PortalSettings>();

        [Tooltip("Pause audio and set Time.timeScale to 0 while an ad runs.")]
        public bool pauseDuringAds = true;

        [Tooltip("Minimum seconds between interstitials. Enforced in the JS core.")]
        public float minInterstitialSeconds = 30f;

        [Tooltip("Packager fails when the estimated initial download is larger than this.")]
        public int maxInitialMB = 50;

        [Header("Editor simulation")]
        public float editorAdSeconds = 1f;
        public SimulatedAdResult editorInterstitialResult = SimulatedAdResult.Success;
        public SimulatedAdResult editorRewardedResult = SimulatedAdResult.Success;

        static PlatformSdkSettings s_current;

        /// <summary>Settings asset, or an in-memory default instance when the project has none.</summary>
        public static PlatformSdkSettings Current
        {
            get
            {
                if (s_current != null)
                {
                    return s_current;
                }

                s_current = Find();
                if (s_current == null)
                {
                    Debug.LogWarning("[PlatformSdk] No PlatformSdkSettings asset found, using defaults. Create one with Tools/Platform SDK/Select Settings.");
                    s_current = CreateInstance<PlatformSdkSettings>();
                }

                return s_current;
            }
        }

        internal static void OverrideForTests(PlatformSdkSettings settings) => s_current = settings;

        static PlatformSdkSettings Find()
        {
#if UNITY_EDITOR
            return UnityEditor.AssetDatabase.LoadAssetAtPath<PlatformSdkSettings>(AssetPath);
#else
            var all = Resources.FindObjectsOfTypeAll<PlatformSdkSettings>();
            return all.Length > 0 ? all[0] : null;
#endif
        }
    }
}
