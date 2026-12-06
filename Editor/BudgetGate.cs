using System.Collections.Generic;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Pure size gate: the initial download against the smallest budget, the total against the portal cap.</summary>
    internal static class BudgetGate
    {
        public static PlatformExitCode Check(PortalProfile profile, PlatformSdkSettings settings, IReadOnlyList<ArtifactSize> artifacts,
            long totalBytes, out string message)
        {
            var budget = SizeReport.EffectiveBudgetBytes(settings.maxInitialMB, profile.maxInitialMB);
            var initial = SizeReport.InitialBytes(artifacts);
            if (budget > 0 && initial > budget)
            {
                message = $"'{profile.id}' initial download {initial / (double)SizeReport.Mb:0.00} MB exceeds budget {budget / SizeReport.Mb} MB.";
                return PlatformExitCode.OverBudget;
            }

            if (profile.maxTotalMB > 0 && totalBytes > profile.maxTotalMB * SizeReport.Mb)
            {
                message = $"'{profile.id}' total size {totalBytes / (double)SizeReport.Mb:0.00} MB exceeds the portal cap {profile.maxTotalMB} MB.";
                return PlatformExitCode.OverBudget;
            }

            message = string.Empty;
            return PlatformExitCode.Ok;
        }
    }
}
