using UnityEngine;

namespace VanhTran.PlatformSdk
{
    public static partial class Platform
    {
        /// <summary>
        /// Synchronous string key-value store. Backed by the portal data module when the portal has one,
        /// else localStorage (WebGL) or PlayerPrefs (Editor). Writes are flushed asynchronously.
        /// Never use PlayerPrefs directly in a game: portals clear or isolate it.
        /// </summary>
        public static string GetString(string key, string def = null)
        {
            return StorageReady(nameof(GetString), key) ? s_provider.GetString(key, def) : def;
        }

        public static void SetString(string key, string value)
        {
            if (StorageReady(nameof(SetString), key))
            {
                s_provider.SetString(key, value ?? string.Empty);
            }
        }

        public static void DeleteKey(string key)
        {
            if (StorageReady(nameof(DeleteKey), key))
            {
                s_provider.DeleteKey(key);
            }
        }

        static bool StorageReady(string caller, string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                Debug.LogError($"[PlatformSdk] Platform.{caller}: key must not be empty.");
                return false;
            }

            return RequireInit(caller);
        }
    }
}
