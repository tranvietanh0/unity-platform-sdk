namespace VanhTran.PlatformSdk
{
    /// <summary>
    /// What really happened to the last ad request. The public bool results map Shown to true and everything
    /// else to false; Undetermined means the portal gives no impression signal (Poki commercialBreak, GamePix interstitial).
    /// </summary>
    public enum AdOutcome
    {
        None,
        Shown,
        NotShown,
        Undetermined,
    }

    /// <summary>Provider answer for one ad request. Reason is a short code such as noFill, adblock, cooldown, notEnabled, error, unknown.</summary>
    internal readonly struct AdResult
    {
        public readonly AdOutcome Outcome;
        public readonly string Reason;

        public AdResult(AdOutcome outcome, string reason = "")
        {
            Outcome = outcome;
            Reason = reason ?? string.Empty;
        }

        public bool Shown => Outcome == AdOutcome.Shown;
    }
}
