using System;
using UnityEngine;


namespace VanhTran.PlatformSdk
{
    internal enum AdKind
    {
        Interstitial,
        Rewarded,
    }

    /// <summary>Everything portal specific sits behind this seam. Implementations: EditorProvider, WebGlProvider.</summary>
    internal interface IPlatformProvider
    {
        /// <summary>Raised when the portal or tab asks the game to pause (true) or resume (false).</summary>
        event Action<bool> PauseRequested;

        /// <summary>Raised when the portal asks the game to mute (true) or unmute (false).</summary>
        event Action<bool> MuteRequested;

        /// <summary>Raised when the portal SDK answered after the init timeout and its features became available.</summary>
        event Action<PlatformFeature> FeaturesChanged;

        Awaitable<PlatformInfo> InitAsync();
        void LoadingFinished();
        void GameplayStart();
        void GameplayStop();

        /// <summary>Shown means an impression (interstitial) or an earned reward (rewarded).</summary>
        Awaitable<AdResult> ShowAdAsync(AdKind kind, string placement);

        void HappyTime(float intensity);

        string GetString(string key, string def);
        void SetString(string key, string value);
        void DeleteKey(string key);
    }
}
