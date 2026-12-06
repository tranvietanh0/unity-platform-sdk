using System;
using UnityEngine;

namespace VanhTran.PlatformSdk
{
    public static partial class Platform
    {
        /// <summary>C# ceilings sit just above the JS holds (75 s / 180 s), so a dead jslib cannot freeze the game either.</summary>
        internal const float AdCeilingInterstitialSeconds = 90f;
        internal const float AdCeilingRewardedSeconds = 200f;

        /// <summary>Frame and delta sources of the watchdog, replaceable in tests.</summary>
        internal static Func<Awaitable> NextFrame = () => Awaitable.NextFrameAsync();
        internal static Func<float> FrameDelta = () => Time.unscaledDeltaTime;

        static bool s_adRunning;
        static AdPause s_deferredAdPause;

        /// <summary>Outcome of the most recent ad request (None before the first). Shown, NotShown, or Undetermined when the portal cannot say.</summary>
        public static AdOutcome LastAdOutcome { get; private set; }

        /// <summary>Short reason code of the last request: noFill, adblock, cooldown, notEnabled, notRewarded, error, unsupported, busy, unknown. Empty when shown.</summary>
        public static string LastAdReason { get; private set; } = string.Empty;

        /// <summary>
        /// Full screen ad between levels. False when unsupported, blocked, throttled or another ad is running.
        /// The SDK pauses audio and time and wraps GameplayStop/Start; the game only reacts to the result.
        /// </summary>
        public static Awaitable<bool> ShowInterstitialAsync(string placement = null)
            => ShowAdAsync(AdKind.Interstitial, PlatformFeature.Interstitial, placement);

        /// <summary>User-initiated ad that grants a reward. True only when the reward was earned.</summary>
        public static Awaitable<bool> ShowRewardedAsync(string placement = null)
            => ShowAdAsync(AdKind.Rewarded, PlatformFeature.Rewarded, placement);

        static async Awaitable<bool> ShowAdAsync(AdKind kind, PlatformFeature feature, string placement)
        {
            if (!RequireInit($"Show{kind}Async"))
            {
                return false;
            }

            if (!Supports(feature))
            {
                return Record(kind, new AdResult(AdOutcome.NotShown, "unsupported"));
            }

            if (s_adRunning)
            {
                Debug.LogWarning($"[PlatformSdk] {kind} ignored: another ad is already running.");
                return Record(kind, new AdResult(AdOutcome.NotShown, "busy"));
            }

            s_adRunning = true;
            var resumeGameplay = s_gameplayActive;
            if (resumeGameplay)
            {
                s_provider.GameplayStop();
            }

            // Sources first: a PauseChanged handler runs (and may touch timeScale) before the SDK's own pause is applied.
            s_pause.SetAd(true);
            s_mute.SetAd(true);
            var pause = AdPause.Begin(PlatformSdkSettings.Current.pauseDuringAds);
            AdResult result;
            try
            {
                var gate = new AdGate();
                RunProvider(gate, kind, placement ?? string.Empty);
                if (!gate.Settled)
                {
                    Watchdog(gate, kind == AdKind.Rewarded ? AdCeilingRewardedSeconds : AdCeilingInterstitialSeconds, kind);
                }

                result = await gate.Source.Awaitable;
            }
            finally
            {
                // Always runs: whatever the provider or JS does, time and audio come back.
                s_mute.SetAd(false);
                s_pause.SetAd(false);
                EndAdPause(pause);
                if (resumeGameplay && s_gameplayActive)
                {
                    s_provider.GameplayStart();
                }

                s_adRunning = false;
            }

            return Record(kind, result);
        }

        sealed class AdGate
        {
            public readonly AwaitableCompletionSource<AdResult> Source = new AwaitableCompletionSource<AdResult>();
            public bool Settled { get; private set; }

            public bool TrySet(AdResult result)
            {
                if (Settled)
                {
                    return false;
                }

                Settled = true;
                Source.SetResult(result);
                return true;
            }
        }

        static async void RunProvider(AdGate gate, AdKind kind, string placement)
        {
            try
            {
                gate.TrySet(await s_provider.ShowAdAsync(kind, placement));
            }
            catch (Exception e)
            {
                Debug.LogError($"[PlatformSdk] {kind} failed: {e}");
                gate.TrySet(new AdResult(AdOutcome.NotShown, "error"));
            }
        }

        static async void Watchdog(AdGate gate, float ceilingSeconds, AdKind kind)
        {
            var waited = 0f;
            while (!gate.Settled)
            {
                await NextFrame();
                waited += FrameDelta();
                if (waited >= ceilingSeconds && gate.TrySet(new AdResult(AdOutcome.Undetermined, "timeout")))
                {
                    Debug.LogError($"[PlatformSdk] {kind} gave no answer within {ceilingSeconds:0} s; releasing time, audio and pause.");
                }
            }
        }

        /// <summary>Another pause source (tab, portal) still holds the game: the SDK's ad pause is handed over and ended when that source clears.</summary>
        static void EndAdPause(AdPause pause)
        {
            if (s_pause.Value)
            {
                s_deferredAdPause = pause;
                return;
            }

            pause.End();
        }

        static bool Record(AdKind kind, AdResult result)
        {
            LastAdOutcome = result.Outcome;
            LastAdReason = result.Reason;
            if (!result.Shown)
            {
                Debug.Log($"[PlatformSdk] {kind}: {result.Outcome}{(result.Reason.Length > 0 ? $" ({result.Reason})" : string.Empty)}");
            }

            return result.Shown;
        }
    }
}
