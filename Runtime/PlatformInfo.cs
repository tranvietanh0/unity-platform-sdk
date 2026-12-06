namespace VanhTran.PlatformSdk
{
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

        public PlatformInfo(string id, PlatformFeature features, string language, bool isMobile, bool isInitialized)
        {
            Id = id;
            Features = features;
            Language = language;
            IsMobile = isMobile;
            IsInitialized = isInitialized;
        }

        internal PlatformInfo WithInitialized() => new PlatformInfo(Id, Features, Language, IsMobile, true);
    }
}
