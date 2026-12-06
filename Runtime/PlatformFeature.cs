using System;

namespace VanhTran.PlatformSdk
{
    /// <summary>Capabilities of the current portal. Check with <see cref="Platform.Supports"/> before relying on one.</summary>
    [Flags]
    public enum PlatformFeature
    {
        None = 0,
        Interstitial = 1 << 0,
        Rewarded = 1 << 1,
        HappyTime = 1 << 2,
        /// <summary>Flag only in v0.1: storage already uses the portal store when one exists.</summary>
        CloudSave = 1 << 3,
        /// <summary>Flag only in v0.1, no API yet.</summary>
        User = 1 << 4,
        /// <summary>Flag only in v0.1, no API yet.</summary>
        Leaderboard = 1 << 5,
        /// <summary>Flag only in v0.1, no API yet.</summary>
        Purchase = 1 << 6,
    }
}
