using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    public sealed class PortalProfileTests
    {
        static PortalProfile Get(string id)
        {
            Assert.IsTrue(PortalCatalog.TryGet(id, out var profile), id);
            return profile;
        }

        static string Html(string portal, string gameId = "id") =>
            IndexHtmlGenerator.Generate("<html><head><!--PSDK:HEAD--></head><body><canvas></canvas></body></html>", Get(portal),
                new PortalSettings { id = portal, gameId = gameId }, ScriptableObject.CreateInstance<PlatformSdkSettings>());

        [Test]
        public void Compression_PokiDisabled_CrazyGamesBrotli_UnknownPortalsDefaultToDisabled()
        {
            Assert.AreEqual(WebBuildCompression.Disabled, BuildPlanner.Required(Get("poki"), null));
            Assert.AreEqual(WebBuildCompression.Brotli, BuildPlanner.Required(Get("crazygames"), null));
            foreach (var id in new[] { "playgama", "yandex", "gamedistribution", "gamepix", "gamemonetize" })
            {
                Assert.AreEqual(WebBuildCompression.Disabled, BuildPlanner.Required(Get(id), null), id);
            }
        }

        [Test]
        public void AllPortals_NeedAtMostTwoUnityBuilds()
        {
            var all = PortalCatalog.All.Select(p => (p.id, BuildPlanner.Required(p, null)));
            var plan = BuildPlanner.Plan(all);
            Assert.AreEqual(2, plan.Count);
            CollectionAssert.Contains(plan[WebBuildCompression.Brotli], "crazygames");
            CollectionAssert.Contains(plan[WebBuildCompression.Disabled], "poki");
            CollectionAssert.Contains(plan[WebBuildCompression.Disabled], "none");
        }

        [Test]
        public void Poki_BodyIsWrappedInThePokiIncludeMarkers()
        {
            var html = Html("poki");
            var open = html.IndexOf("<!-- poki include body -->");
            var end = html.IndexOf("<!-- poki include end -->");
            Assert.Greater(open, html.IndexOf("<body"));
            Assert.Greater(html.IndexOf("<canvas>"), open);
            Assert.Greater(end, html.IndexOf("</canvas>"));
            Assert.Less(end, html.IndexOf("</body>"));
            StringAssert.DoesNotContain("poki include", Html("crazygames"));
        }

        [Test]
        public void GamePix_ConfigRunsBeforeTheSdkTag_BothBeforeCoreAndGameBundle()
        {
            var html = Html("gamepix");
            var config = html.IndexOf("GamePixConfig");
            var sdk = html.IndexOf("<script src=\"https://integration.gamepix.com/sdk/v3/gamepix.sdk.js\">");
            Assert.GreaterOrEqual(config, 0);
            Assert.Greater(sdk, config);
            Assert.Greater(html.IndexOf("<script src=\"psdk-core.js\">"), sdk);
        }

        [Test]
        public void Yandex_RejectsSpacesInFileNames_AndKeepsIndexHtmlAtZipRoot()
        {
            var tmp = Path.Combine(Path.GetTempPath(), "psdk-yandex-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var build = Path.Combine(tmp, "build");
                Directory.CreateDirectory(Path.Combine(build, "Build"));
                File.WriteAllText(Path.Combine(build, "index.html"), "<head><!--PSDK:HEAD--></head>");
                File.WriteAllText(Path.Combine(build, "Build", "ok.data"), "x");
                var settings = ScriptableObject.CreateInstance<PlatformSdkSettings>();
                var result = PlatformPackager.Package(build, Path.Combine(tmp, "dist"), "g", "1", Get("yandex"), null, settings);
                using (var zip = System.IO.Compression.ZipFile.OpenRead(result.ZipPath))
                {
                    CollectionAssert.Contains(zip.Entries.Select(e => e.FullName).ToList(), "index.html");
                }

                File.WriteAllText(Path.Combine(build, "Build", "bad name.data"), "x");
                var ex = Assert.Throws<System.InvalidOperationException>(() =>
                    PlatformPackager.Package(build, Path.Combine(tmp, "dist2"), "g", "1", Get("yandex"), null, settings));
                StringAssert.Contains("forbids spaces", ex.Message);
            }
            finally
            {
                Directory.Delete(tmp, true);
            }
        }
    }
}
