namespace VanhTran.PlatformSdk
{
    /// <summary>Which store holds the saves in this session.</summary>
    public enum StorageBackend
    {
        Local,
        Portal,
    }

    /// <summary>Immutable snapshot of the running portal. Valid after <see cref="Platform.InitAsync"/>.</summary>
    public readonly struct PlatformInfo
    {
        /// <summary>Portal id: none, poki, crazygames, playgama, yandex, gamedistribution, gamepix, gamemonetize, editor.</summary>
        public readonly string Id;
        public readonly PlatformFeature Features;
        /// <summary>ISO 639-1 code such as "en".</summary>
        public readonly string Language;
        public readonly bool IsMobile;
        public readonly bool IsInitialized;
        /// <summary>Where saves live this session: Portal (cloud) or Local (localStorage / PlayerPrefs). Local after a portal store timeout.</summary>
        public readonly StorageBackend StorageBackend;

        public PlatformInfo(string id, PlatformFeature features, string language, bool isMobile, bool isInitialized, StorageBackend storageBackend = StorageBackend.Local)
        {
            Id = id;
            Features = features;
            Language = language;
            IsMobile = isMobile;
            IsInitialized = isInitialized;
            StorageBackend = storageBackend;
        }

        internal PlatformInfo WithInitialized() => new PlatformInfo(Id, Features, Language, IsMobile, true, StorageBackend);
    }
}
