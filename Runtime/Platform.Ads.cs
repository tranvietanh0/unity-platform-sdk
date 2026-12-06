using System;
using UnityEngine;

namespace VanhTran.PlatformSdk
{
    public static partial class Platform
    {
        static bool s_adRunning;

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

            var pause = AdPause.Begin(PlatformSdkSettings.Current.pauseDuringAds);
            PauseChanged?.Invoke(true);
            MuteChanged?.Invoke(true);
            var result = new AdResult(AdOutcome.NotShown, "error");
            try
            {
                result = await s_provider.ShowAdAsync(kind, placement ?? string.Empty);
            }
            catch (Exception e)
            {
                Debug.LogError($"[PlatformSdk] {kind} failed: {e}");
            }
            finally
            {
                pause.End();
                MuteChanged?.Invoke(false);
                PauseChanged?.Invoke(false);
                if (resumeGameplay && s_gameplayActive)
                {
                    s_provider.GameplayStart();
                }

                s_adRunning = false;
            }

            return Record(kind, result);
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
