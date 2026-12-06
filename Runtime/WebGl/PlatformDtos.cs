using System;

namespace VanhTran.PlatformSdk
{
    // JsonUtility payloads shared with psdk-core.js. Compiled on every platform so tests can parse them.

    [Serializable]
    internal sealed class AdArgs
    {
        public string placement;
    }

    [Serializable]
    internal sealed class HappyTimeArgs
    {
        public float intensity;
    }

    [Serializable]
    internal sealed class StorageArgs
    {
        public string key;
        public string value;
    }

    /// <summary>Envelope of every async answer: v is the JSON text of the value.</summary>
    [Serializable]
    internal sealed class ResponseDto
    {
        public bool ok;
        public string v;
        public string error;
    }

    [Serializable]
    internal sealed class AdResultDto
    {
        public bool shown;
        public string outcome;
        public string reason;

        public AdResult ToResult()
        {
            Enum.TryParse(outcome, true, out AdOutcome parsed);
            return new AdResult(parsed == AdOutcome.None ? AdOutcome.NotShown : parsed, reason);
        }
    }

    [Serializable]
    internal sealed class FeaturesDto
    {
        public string[] features;
    }

    [Serializable]
    internal sealed class InfoDto
    {
        public string id;
        public string[] features;
        public string language;
        public bool mobile;
        public bool degraded;
        public string storageBackend;
        public string error;
    }

    internal static class PlatformParsing
    {
        public static PlatformFeature ParseFeatures(string[] names)
        {
            var result = PlatformFeature.None;
            if (names == null)
            {
                return result;
            }

            foreach (var name in names)
            {
                if (Enum.TryParse(name, true, out PlatformFeature feature))
                {
                    result |= feature;
                }
                else
                {
                    UnityEngine.Debug.LogWarning($"[PlatformSdk] Unknown feature '{name}' reported by the JS adapter.");
                }
            }

            return result;
        }

        public static PlatformInfo ToInfo(InfoDto dto)
        {
            return new PlatformInfo(dto.id, ParseFeatures(dto.features), dto.language ?? "en", dto.mobile, false,
                string.Equals(dto.storageBackend, "portal", StringComparison.OrdinalIgnoreCase) ? StorageBackend.Portal : StorageBackend.Local);
        }
    }
}
