using System;
using System.Text;
using UnityEngine;

namespace VanhTran.PlatformSdk.Editor
{
    /// <summary>Turns the Unity-processed template index.html into the per-portal index.html.</summary>
    internal static class IndexHtmlGenerator
    {
        public const string HeadMarker = "<!--PSDK:HEAD-->";

        [Serializable]
        sealed class PsdkConfigDto
        {
            public string portal;
            public string gameId;
            public string sdkUrl;
            public float minInterstitialSeconds;
            public int firstInterstitialDelayMs;
        }

        public static string Generate(string builtIndexHtml, PortalProfile profile, PortalSettings portal, PlatformSdkSettings settings)
        {
            if (!builtIndexHtml.Contains(HeadMarker))
            {
                throw new InvalidOperationException($"index.html has no {HeadMarker}. Build with the PlatformSdk WebGL template (Tools/Platform SDK/Install WebGL Template).");
            }

            if (PortalSelection.Validate(profile, portal) is string invalid)
            {
                throw new InvalidOperationException(invalid);
            }

            var config = new PsdkConfigDto
            {
                portal = profile.id,
                gameId = portal?.gameId ?? string.Empty,
                sdkUrl = profile.sdkUrl,
                minInterstitialSeconds = settings.minInterstitialSeconds,
                firstInterstitialDelayMs = profile.firstInterstitialDelayMs,
            };

            // "<" is escaped so a hostile gameId cannot close the script element.
            var json = JsonUtility.ToJson(config).Replace("<", "\\u003c");
            var head = new StringBuilder();
            head.AppendLine($"<script>window.PSDK_CONFIG={json};</script>");
            if (!string.IsNullOrEmpty(profile.headPrelude))
            {
                head.AppendLine($"<script>{profile.headPrelude}</script>");
            }

            if (profile.sdkTag && !string.IsNullOrEmpty(profile.sdkUrl))
            {
                // Async by default so the Unity download is not held back; adapters wait for the global. A portal
                // that needs ordering says so (sdkSync + sdkSyncReason in portals.json).
                head.AppendLine($"<script src=\"{profile.sdkUrl}\"{(profile.sdkSync ? string.Empty : " async")}></script>");
            }

            head.AppendLine("<script src=\"psdk-storage.js\"></script>");
            head.AppendLine("<script src=\"psdk-core.js\"></script>");
            head.AppendLine($"<script src=\"adapter-{profile.id}.js\"></script>");
            head.AppendLine("<script>PSDK.init().catch(function (e) { console.error('[PSDK] init failed', e); });</script>");
            var html = builtIndexHtml.Replace(HeadMarker, head.ToString().TrimEnd());
            return WrapBody(html, profile.bodyWrap);
        }

        /// <summary>Puts the portal's marker comments right inside &lt;body&gt; and &lt;/body&gt; (UNVERIFIED placement, see README).</summary>
        static string WrapBody(string html, string[] markers)
        {
            if (markers == null || markers.Length != 2)
            {
                return html;
            }

            var open = html.IndexOf("<body", StringComparison.OrdinalIgnoreCase);
            var openEnd = open < 0 ? -1 : html.IndexOf('>', open);
            var close = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
            if (openEnd < 0 || close < 0)
            {
                throw new InvalidOperationException("index.html has no <body> element to wrap with the portal markers.");
            }

            return html.Substring(0, openEnd + 1) + "\n" + markers[0] + html.Substring(openEnd + 1, close - openEnd - 1) + markers[1] + "\n" + html.Substring(close);
        }
    }
}
