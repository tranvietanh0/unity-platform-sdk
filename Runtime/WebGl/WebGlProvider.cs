#if UNITY_WEBGL && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace VanhTran.PlatformSdk
{
    /// <summary>WebGL provider: every portal difference lives in the JS adapter behind window.PSDK.</summary>
    internal sealed class WebGlProvider : IPlatformProvider
    {
        readonly Dictionary<int, AwaitableCompletionSource<string>> _pending = new Dictionary<int, AwaitableCompletionSource<string>>();
        int _nextRequestId = 1;

        public event Action<bool> PauseRequested;
        public event Action<bool> MuteRequested;
        public event Action<PlatformFeature> FeaturesChanged;

        public WebGlProvider()
        {
            PlatformInterop.OnResult = OnResult;
            PlatformInterop.OnEvent = OnEvent;
        }

        public async Awaitable<PlatformInfo> InitAsync()
        {
            if (!PlatformInterop.Init())
            {
                throw new InvalidOperationException("window.PSDK is missing. Build with Tools/Platform SDK/Build & Package All.");
            }

            var json = await CallAsync("init", null);
            var dto = JsonUtility.FromJson<InfoDto>(json);
            if (dto.degraded)
            {
                Debug.LogWarning($"[PlatformSdk] Portal '{dto.id}' SDK failed to initialise, running without portal features: {dto.error}");
            }

            return PlatformParsing.ToInfo(dto);
        }

        public void LoadingFinished() => Fire("loadingFinished", null);

        public void GameplayStart() => Fire("gameplayStart", null);

        public void GameplayStop() => Fire("gameplayStop", null);

        public void HappyTime(float intensity) => Fire("happyTime", JsonUtility.ToJson(new HappyTimeArgs { intensity = intensity }));

        public async Awaitable<AdResult> ShowAdAsync(AdKind kind, string placement)
        {
            var method = kind == AdKind.Rewarded ? "rewarded" : "interstitial";
            var json = await CallAsync(method, JsonUtility.ToJson(new AdArgs { placement = placement }));
            return JsonUtility.FromJson<AdResultDto>(json).ToResult();
        }

        public string GetString(string key, string def)
        {
            return PlatformInterop.CallSync("storageGet", JsonUtility.ToJson(new StorageArgs { key = key })) ?? def;
        }

        public void SetString(string key, string value)
        {
            PlatformInterop.CallSync("storageSet", JsonUtility.ToJson(new StorageArgs { key = key, value = value }));
        }

        public void DeleteKey(string key)
        {
            PlatformInterop.CallSync("storageDelete", JsonUtility.ToJson(new StorageArgs { key = key }));
        }

        async Awaitable<string> CallAsync(string method, string argsJson)
        {
            var id = _nextRequestId++;
            var source = new AwaitableCompletionSource<string>();
            _pending[id] = source;
            PlatformInterop.Call(id, method, argsJson);
            return await source.Awaitable;
        }

        // Fire and forget calls: failures are already logged by the jslib.
        void Fire(string method, string argsJson)
        {
            var id = _nextRequestId++;
            PlatformInterop.Call(id, method, argsJson);
        }

        void OnResult(int requestId, string json)
        {
            if (!_pending.Remove(requestId, out var source))
            {
                return; // answer of a Fire call
            }

            var response = JsonUtility.FromJson<ResponseDto>(json);
            if (response.ok)
            {
                source.SetResult(response.v);
            }
            else
            {
                source.SetException(new InvalidOperationException(response.error));
            }
        }

        // Payload format: "<name>\n<json value>"
        void OnEvent(string payload)
        {
            var split = payload.IndexOf('\n');
            if (split < 0)
            {
                Debug.LogError($"[PlatformSdk] Malformed JS event '{payload}'.");
                return;
            }

            var name = payload.Substring(0, split);
            var raw = payload.Substring(split + 1);
            var value = raw == "true";
            if (name == "features")
            {
                FeaturesChanged?.Invoke(PlatformParsing.ParseFeatures(JsonUtility.FromJson<FeaturesDto>(raw).features));
            }
            else if (name == "pause")
            {
                PauseRequested?.Invoke(value);
            }
            else if (name == "mute")
            {
                MuteRequested?.Invoke(value);
            }
        }
    }
}
#endif
