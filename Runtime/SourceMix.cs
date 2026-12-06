using System;

namespace VanhTran.PlatformSdk
{
    /// <summary>
    /// Ref-counts the reasons for a pause or mute (an ad, the portal or tab). The aggregate turns false only
    /// when every source is clear, so a tab becoming visible cannot resume the game in the middle of an ad.
    /// </summary>
    internal sealed class SourceMix
    {
        bool _ad;
        bool _portal;

        public Action<bool> Changed;

        public bool Value => _ad || _portal;

        public void SetAd(bool value) => Set(ref _ad, value);

        public void SetPortal(bool value) => Set(ref _portal, value);

        public void Reset()
        {
            _ad = false;
            _portal = false;
        }

        void Set(ref bool field, bool value)
        {
            var before = Value;
            field = value;
            if (before != Value)
            {
                Changed?.Invoke(Value);
            }
        }
    }
}
