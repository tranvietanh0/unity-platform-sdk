using System;
using System.Collections.Generic;
using UnityEngine;

namespace VanhTran.PlatformSdk
{
    /// <summary>
    /// The only class a game talks to. Portal agnostic: the same C# runs on every portal.
    /// Call order: await InitAsync, load the game, LoadingFinished, GameplayStart/Stop around play.
    /// </summary>
    public static partial class Platform
    {
        enum InitState
        {
            None,
            Running,
            Done,
        }

        static IPlatformProvider s_provider;
        static PlatformInfo s_info;
        static InitState s_initState;
        static bool s_gameplayActive;
        static readonly List<AwaitableCompletionSource> s_initWaiters = new List<AwaitableCompletionSource>();

        public static PlatformInfo Info => s_info;

        public static bool Supports(PlatformFeature feature) => feature != PlatformFeature.None && (s_info.Features & feature) == feature;

        /// <summary>Idempotent. Awaits the portal SDK init the loader already started. Never throws: a failed portal init is logged and the game runs without portal features.</summary>
        public static async Awaitable InitAsync()
        {
            if (s_initState == InitState.Done)
            {
                return;
            }

            var waiter = new AwaitableCompletionSource();
            s_initWaiters.Add(waiter);
            if (s_initState == InitState.None)
            {
                s_initState = InitState.Running;
                RunInit();
            }

            await waiter.Awaitable;
        }

        static async void RunInit()
        {
            s_provider ??= CreateProvider();
            s_provider.PauseRequested += OnPauseRequested;
            s_provider.MuteRequested += OnMuteRequested;
            s_provider.FeaturesChanged += OnFeaturesChanged;
            try
            {
                s_info = (await s_provider.InitAsync()).WithInitialized();
            }
            catch (Exception e)
            {
                Debug.LogError($"[PlatformSdk] Init failed, continuing without portal features: {e}");
                s_info = new PlatformInfo("none", PlatformFeature.None, "en", false, true);
            }

            s_initState = InitState.Done;
            foreach (var waiter in s_initWaiters)
            {
                waiter.SetResult();
            }

            s_initWaiters.Clear();
        }

        /// <summary>Game is loaded and playable. Call once, after InitAsync.</summary>
        public static void LoadingFinished()
        {
            if (RequireInit(nameof(LoadingFinished)))
            {
                s_provider.LoadingFinished();
            }
        }

        public static void GameplayStart()
        {
            if (!RequireInit(nameof(GameplayStart)) || s_gameplayActive)
            {
                return;
            }

            s_gameplayActive = true;
            s_provider.GameplayStart();
        }

        public static void GameplayStop()
        {
            if (!RequireInit(nameof(GameplayStop)) || !s_gameplayActive)
            {
                return;
            }

            s_gameplayActive = false;
            s_provider.GameplayStop();
        }

        /// <summary>Celebration moment (new best, level cleared). Portals that support it use it to boost ad value.</summary>
        public static void HappyTime(float intensity = 0.5f)
        {
            if (RequireInit(nameof(HappyTime)) && Supports(PlatformFeature.HappyTime))
            {
                s_provider.HappyTime(Mathf.Clamp01(intensity));
            }
        }

        static bool RequireInit(string caller)
        {
            if (s_initState == InitState.Done)
            {
                return true;
            }

            Debug.LogError($"[PlatformSdk] Platform.{caller} called before InitAsync completed. Await Platform.InitAsync() first.");
            return false;
        }

        static IPlatformProvider CreateProvider()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            return new WebGlProvider();
#else
            return new EditorProvider(PlatformSdkSettings.Current);
#endif
        }

        static void OnPauseRequested(bool paused) => s_pause.SetPortal(paused);

        static void OnMuteRequested(bool muted) => s_mute.SetPortal(muted);

        static void OnFeaturesChanged(PlatformFeature features)
        {
            s_info = new PlatformInfo(s_info.Id, features, s_info.Language, s_info.IsMobile, s_info.IsInitialized, s_info.StorageBackend);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetState()
        {
            if (s_provider != null)
            {
                s_provider.PauseRequested -= OnPauseRequested;
                s_provider.MuteRequested -= OnMuteRequested;
                s_provider.FeaturesChanged -= OnFeaturesChanged;
            }

            s_provider = null;
            s_info = default;
            s_initState = InitState.None;
            s_gameplayActive = false;
            s_adRunning = false;
            LastAdOutcome = AdOutcome.None;
            LastAdReason = string.Empty;
            s_initWaiters.Clear();
            s_pauseChanged = null;
            s_muteChanged = null;
            s_pause.Reset();
            s_deferredAdPause = default;
            s_mute.Reset();
            NextFrame = () => Awaitable.NextFrameAsync();
            FrameDelta = () => Time.unscaledDeltaTime;
        }

        /// <summary>Test seam: replaces the provider. Call before InitAsync.</summary>
        internal static void UseProvider(IPlatformProvider provider)
        {
            ResetState();
            s_provider = provider;
        }
    }
}
