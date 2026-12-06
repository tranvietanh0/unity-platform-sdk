using System;
using System.Collections.Generic;
using UnityEngine;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>Provider double: completes synchronously, records every call in order.</summary>
    internal sealed class FakeProvider : IPlatformProvider
    {
        public readonly List<string> Calls = new List<string>();
        public readonly Dictionary<string, string> Store = new Dictionary<string, string>();
        public PlatformFeature Features = PlatformFeature.Interstitial | PlatformFeature.Rewarded | PlatformFeature.HappyTime;
        public bool AdResult = true;
        public bool ThrowOnAd;
        public bool ThrowOnInit;
        public float TimeScaleDuringAd = -1f;
        public bool AudioPausedDuringAd;
        public Func<Awaitable<bool>> AdOverride;
        public AdOutcome? OutcomeOverride;
        public string ReasonOverride = string.Empty;

        public event Action<bool> PauseRequested;
        public event Action<bool> MuteRequested;
        public event Action<PlatformFeature> FeaturesChanged;

        public void RaiseFeatures(PlatformFeature features) => FeaturesChanged?.Invoke(features);

        public void RaisePause(bool value) => PauseRequested?.Invoke(value);

        public void RaiseMute(bool value) => MuteRequested?.Invoke(value);

        public async Awaitable<PlatformInfo> InitAsync()
        {
            if (ThrowOnInit)
            {
                throw new InvalidOperationException("init boom");
            }

            return new PlatformInfo("fake", Features, "en", false, false);
        }

        public void LoadingFinished() => Calls.Add("loadingFinished");

        public void GameplayStart() => Calls.Add("gameplayStart");

        public void GameplayStop() => Calls.Add("gameplayStop");

        public void HappyTime(float intensity) => Calls.Add($"happy:{intensity}");

        public async Awaitable<AdResult> ShowAdAsync(AdKind kind, string placement)
        {
            Calls.Add($"ad:{kind}:{placement}");
            TimeScaleDuringAd = Time.timeScale;
            AudioPausedDuringAd = AudioListener.pause;
            if (ThrowOnAd)
            {
                throw new InvalidOperationException("ad boom");
            }

            if (OutcomeOverride.HasValue)
            {
                return new AdResult(OutcomeOverride.Value, ReasonOverride);
            }

            var shown = AdOverride != null ? await AdOverride() : AdResult;
            return new AdResult(shown ? AdOutcome.Shown : AdOutcome.NotShown, shown ? string.Empty : "unknown");
        }

        public string GetString(string key, string def) => Store.TryGetValue(key, out var v) ? v : def;

        public void SetString(string key, string value) => Store[key] = value;

        public void DeleteKey(string key) => Store.Remove(key);
    }

    internal static class AwaitableExtensions
    {
        /// <summary>Unwraps an Awaitable that must already be complete (fake providers never yield).</summary>
        public static T Done<T>(this Awaitable<T> awaitable)
        {
            var awaiter = awaitable.GetAwaiter();
            if (!awaiter.IsCompleted)
            {
                throw new InvalidOperationException("Awaitable did not complete synchronously.");
            }

            return awaiter.GetResult();
        }

        public static void Done(this Awaitable awaitable)
        {
            var awaiter = awaitable.GetAwaiter();
            if (!awaiter.IsCompleted)
            {
                throw new InvalidOperationException("Awaitable did not complete synchronously.");
            }

            awaiter.GetResult();
        }
    }
}
