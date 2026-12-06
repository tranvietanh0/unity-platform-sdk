using System;
using System.Globalization;
using UnityEngine;

namespace VanhTran.PlatformSdk
{
    /// <summary>Editor and non-WebGL provider: simulated ads, PlayerPrefs storage.</summary>
    internal sealed class EditorProvider : IPlatformProvider
    {
        const string KeyPrefix = "psdk:";

        readonly PlatformSdkSettings _settings;

        public EditorProvider(PlatformSdkSettings settings)
        {
            _settings = settings;
        }

        // The editor provider never raises these; the events exist to satisfy the seam.
        public event Action<bool> PauseRequested { add { } remove { } }
        public event Action<bool> MuteRequested { add { } remove { } }
        public event Action<PlatformFeature> FeaturesChanged { add { } remove { } }

        public async Awaitable<PlatformInfo> InitAsync()
        {
            await Awaitable.NextFrameAsync();
            var features = PlatformFeature.Interstitial | PlatformFeature.Rewarded | PlatformFeature.HappyTime;
            var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
            return new PlatformInfo("editor", features, language, Application.isMobilePlatform, false);
        }

        public void LoadingFinished() => Debug.Log("[PlatformSdk:editor] LoadingFinished");

        public void GameplayStart() => Debug.Log("[PlatformSdk:editor] GameplayStart");

        public void GameplayStop() => Debug.Log("[PlatformSdk:editor] GameplayStop");

        public void HappyTime(float intensity) => Debug.Log($"[PlatformSdk:editor] HappyTime({intensity:0.##})");

        public async Awaitable<AdResult> ShowAdAsync(AdKind kind, string placement)
        {
            Debug.Log($"[PlatformSdk:editor] simulated {kind} ad, placement '{placement}', {_settings.editorAdSeconds:0.##}s");
            var elapsed = 0f;
            while (elapsed < _settings.editorAdSeconds)
            {
                await Awaitable.NextFrameAsync();
                elapsed += Time.unscaledDeltaTime;
            }

            var result = kind == AdKind.Rewarded ? _settings.editorRewardedResult : _settings.editorInterstitialResult;
            return result == SimulatedAdResult.Success ? new AdResult(AdOutcome.Shown) : new AdResult(AdOutcome.NotShown, "simulated");
        }

        public string GetString(string key, string def) => PlayerPrefs.GetString(KeyPrefix + key, def);

        public void SetString(string key, string value) => PlayerPrefs.SetString(KeyPrefix + key, value);

        public void DeleteKey(string key) => PlayerPrefs.DeleteKey(KeyPrefix + key);
    }
}
