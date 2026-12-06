using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    public sealed class PipelineTests
    {
        string _tmp;

        [SetUp]
        public void SetUp()
        {
            _tmp = Path.Combine(Path.GetTempPath(), "psdk-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
        }

        [TearDown]
        public void TearDown() => Directory.Delete(_tmp, true);

        [Test]
        public void Catalog_EveryPortalHasAnAdapterFile_AndIdsAreUnique()
        {
            Assert.AreEqual(8, PortalCatalog.All.Count);
            Assert.AreEqual(PortalCatalog.All.Count, PortalCatalog.All.Select(p => p.id).Distinct().Count());
            foreach (var profile in PortalCatalog.All)
            {
                Assert.IsTrue(File.Exists(PackagePaths.AdapterFile(profile.id)), profile.id);
            }
        }

        [Test]
        public void BuildPlanner_FlexiblePortalsRideTheDisabledBuild_NoExtraBuild()
        {
            var plan = BuildPlanner.Plan(new (string, WebBuildCompression?)[] { ("poki", WebBuildCompression.Disabled), ("cg", null), ("yandex", null) });
            Assert.AreEqual(1, plan.Count);
            Assert.AreEqual(new[] { "poki", "cg", "yandex" }, plan[WebBuildCompression.Disabled]);
        }

        [Test]
        public void BuildPlanner_BrotliRequirementCostsExactlyOneExtraBuild()
        {
            var plan = BuildPlanner.Plan(new (string, WebBuildCompression?)[] { ("poki", WebBuildCompression.Disabled), ("x", WebBuildCompression.Brotli), ("y", WebBuildCompression.Brotli), ("any", null) });
            Assert.AreEqual(2, plan.Count);
            Assert.AreEqual(new[] { "x", "y" }, plan[WebBuildCompression.Brotli]);
            CollectionAssert.Contains(plan[WebBuildCompression.Disabled], "any");
        }

        [Test]
        public void BuildPlanner_OnlyFlexible_DefaultsToDisabled_AndFlexibleJoinsABrotliOnlyPlan()
        {
            Assert.AreEqual(new[] { WebBuildCompression.Disabled }, BuildPlanner.Plan(new (string, WebBuildCompression?)[] { ("a", null) }).Keys.ToArray());
            var plan = BuildPlanner.Plan(new (string, WebBuildCompression?)[] { ("b", WebBuildCompression.Brotli), ("a", null) });
            Assert.AreEqual(1, plan.Count);
            CollectionAssert.Contains(plan[WebBuildCompression.Brotli], "a");
        }

        [Test]
        public void BuildPlanner_SettingsOverrideBeatsCatalog()
        {
            PortalCatalog.TryGet("poki", out var poki);
            Assert.AreEqual(WebBuildCompression.Disabled, BuildPlanner.Required(poki, null));
            Assert.AreEqual(WebBuildCompression.Brotli, BuildPlanner.Required(poki, new PortalSettings { compression = CompressionRequirement.Brotli }));
            PortalCatalog.TryGet("none", out var none);
            Assert.IsNull(BuildPlanner.Required(none, null));
        }

        [Test]
        public void IndexHtml_InjectsConfigSdkTagCoreAdapter_AndEscapesGameId()
        {
            PortalCatalog.TryGet("poki", out var poki);
            var html = IndexHtmlGenerator.Generate("<head><!--PSDK:HEAD--></head><body></body>", poki, new PortalSettings { id = "poki" }, ScriptableObject.CreateInstance<PlatformSdkSettings>());
            StringAssert.Contains("\"portal\":\"poki\"", html);
            StringAssert.Contains("<script src=\"https://game-cdn.poki.com/scripts/v2/poki-sdk.js\" async></script>", html);
            StringAssert.Contains("psdk-core.js", html);
            StringAssert.Contains("adapter-poki.js", html);
            StringAssert.DoesNotContain(IndexHtmlGenerator.HeadMarker, html);

            PortalCatalog.TryGet("gamedistribution", out var gd);
            // A hostile id is now refused outright (it is not id-shaped); the escaping stays as a second line of defence.
            Assert.Throws<System.InvalidOperationException>(() => IndexHtmlGenerator.Generate("<!--PSDK:HEAD-->", gd, new PortalSettings { id = "gamedistribution", gameId = "</script><b>" }, ScriptableObject.CreateInstance<PlatformSdkSettings>()));
            var ok = IndexHtmlGenerator.Generate("<!--PSDK:HEAD-->", gd, new PortalSettings { id = "gamedistribution", gameId = "abc123" }, ScriptableObject.CreateInstance<PlatformSdkSettings>());
            StringAssert.Contains("\"gameId\":\"abc123\"", ok);
            StringAssert.DoesNotContain("gamedistribution/main.min.js\"></script>", ok); // sdkTag false: adapter loads it
        }

        [Test]
        public void IndexHtml_MissingMarker_AndMissingGameId_Throw()
        {
            PortalCatalog.TryGet("gamemonetize", out var gm);
            var settings = ScriptableObject.CreateInstance<PlatformSdkSettings>();
            Assert.Throws<System.InvalidOperationException>(() => IndexHtmlGenerator.Generate("<head></head>", gm, new PortalSettings { gameId = "x" }, settings));
            Assert.Throws<System.InvalidOperationException>(() => IndexHtmlGenerator.Generate("<!--PSDK:HEAD-->", gm, new PortalSettings(), settings));
        }

        [Test]
        public void Template_ContainsTheMarkerAndNoImages()
        {
            var html = File.ReadAllText(PackagePaths.TemplateFile);
            StringAssert.Contains(IndexHtmlGenerator.HeadMarker, html);
            StringAssert.DoesNotContain("<img", html);
            StringAssert.DoesNotContain(".png", html);
        }

        [Test]
        public void Packager_WritesPortalFolderWithJs_AndZipHasForwardSlashEntries()
        {
            var build = Path.Combine(_tmp, "build");
            Directory.CreateDirectory(Path.Combine(build, "Build"));
            File.WriteAllText(Path.Combine(build, "index.html"), "<head><!--PSDK:HEAD--></head>");
            File.WriteAllBytes(Path.Combine(build, "Build", "a.wasm"), new byte[1000]);
            PortalCatalog.TryGet("playgama", out var profile);
            var result = PlatformPackager.Package(build, Path.Combine(_tmp, "dist"), "My Game", "1.2.3", profile, null, ScriptableObject.CreateInstance<PlatformSdkSettings>());

            Assert.IsTrue(File.Exists(Path.Combine(result.PortalDir, "psdk-core.js")));
            Assert.IsTrue(File.Exists(Path.Combine(result.PortalDir, "adapter-playgama.js")));
            Assert.IsTrue(File.Exists(Path.Combine(result.PortalDir, "playgama-bridge-config.json")));
            StringAssert.EndsWith("My-Game-playgama-1.2.3.zip", result.ZipPath);
            using var zip = ZipFile.OpenRead(result.ZipPath);
            var names = zip.Entries.Select(e => e.FullName).ToList();
            CollectionAssert.Contains(names, "Build/a.wasm");
            CollectionAssert.Contains(names, "index.html");
            Assert.IsFalse(names.Any(n => n.Contains("\\")));
        }

        [Test]
        public void Packager_NoBuild_ThrowsActionableError()
        {
            PortalCatalog.TryGet("none", out var profile);
            var ex = Assert.Throws<FileNotFoundException>(() => PlatformPackager.Package(Path.Combine(_tmp, "nope"), _tmp, "g", "1", profile, null, ScriptableObject.CreateInstance<PlatformSdkSettings>()));
            StringAssert.Contains("Build & Package All", ex.Message);
        }

        [Test]
        public void SizeReport_UsesBrotliEstimateForUncompressed_AndFileSizeForPrecompressed()
        {
            var dir = Path.Combine(_tmp, "Build");
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, "game.wasm"), new byte[200_000]);
            File.WriteAllBytes(Path.Combine(dir, "game.data.br"), new byte[1234]);
            var sizes = SizeReport.Measure(dir).ToDictionary(s => s.Name);
            Assert.AreEqual(200_000, sizes["game.wasm"].Raw);
            Assert.Less(sizes["game.wasm"].Brotli, 2_000, "zeros compress to almost nothing");
            Assert.Greater(sizes["game.wasm"].Gzip, 0);
            Assert.AreEqual(1234, sizes["game.data.br"].Transfer);
            Assert.AreEqual(sizes["game.wasm"].Brotli + 1234, SizeReport.InitialBytes(sizes.Values));
        }

        [Test]
        public void SizeReport_EffectiveBudget_SmallestPositiveCapWins()
        {
            Assert.AreEqual(20 * SizeReport.Mb, SizeReport.EffectiveBudgetBytes(50, 20));
            Assert.AreEqual(30 * SizeReport.Mb, SizeReport.EffectiveBudgetBytes(30, 50));
            Assert.AreEqual(50 * SizeReport.Mb, SizeReport.EffectiveBudgetBytes(0, 50));
            Assert.AreEqual(0, SizeReport.EffectiveBudgetBytes(0, 0));
        }

        [Test]
        public void BuildRequest_ParsesArgs_AndRejectsMissingValues()
        {
            Assert.IsTrue(BuildRequest.TryParse(new[] { "Unity.exe", "-quit", "-portals", "none,poki", "-out", "dist", "-packageOnly" }, out var req, out _));
            CollectionAssert.AreEqual(new[] { "none", "poki" }, req.Portals);
            Assert.AreEqual("dist", req.OutDir);
            Assert.IsTrue(req.PackageOnly);
            Assert.IsFalse(req.ApplyPreset);
            Assert.IsFalse(BuildRequest.TryParse(new[] { "-portals" }, out _, out var error));
            StringAssert.Contains("-portals needs a value", error);
            Assert.IsFalse(BuildRequest.TryParse(new[] { "-out", "-portals" }, out _, out _));
        }

        [Test]
        public void Run_UnknownPortal_ReturnsExitCode6_WithoutBuilding()
        {
            UnityEngine.TestTools.LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Unknown portal id"));
            var request = new BuildRequest();
            request.Portals.Add("nope");
            Assert.AreEqual(PlatformExitCode.UnknownPortal, PlatformBuild.Run(request));
            Assert.AreEqual(6, (int)PlatformExitCode.UnknownPortal);
        }
    }
}
