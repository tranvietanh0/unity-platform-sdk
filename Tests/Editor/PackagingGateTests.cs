using System.IO;
using System.IO.Compression;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>PR #1 review M1-M8 and minors on the editor pipeline.</summary>
    public sealed class PackagingGateTests
    {
        string _tmp;
        PlatformSdkSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _tmp = Path.Combine(Path.GetTempPath(), "psdk-gate-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tmp);
            _settings = ScriptableObject.CreateInstance<PlatformSdkSettings>();
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(_tmp, true);
            Object.DestroyImmediate(_settings);
        }

        static PortalProfile Get(string id)
        {
            Assert.IsTrue(PortalCatalog.TryGet(id, out var profile));
            return profile;
        }

        string MakeBuild(string root, string dataName, int randomBytes)
        {
            var build = Path.Combine(root, "_build", "disabled");
            Directory.CreateDirectory(Path.Combine(build, "Build"));
            File.WriteAllText(Path.Combine(build, "index.html"), "<head><!--PSDK:HEAD--></head><body></body>");
            var data = new byte[randomBytes];
            new System.Random(7).NextBytes(data);
            File.WriteAllBytes(Path.Combine(build, "Build", dataName), data);
            return build;
        }

        static System.Collections.Generic.Dictionary<WebBuildCompression, System.Collections.Generic.List<string>> PlanOf(params string[] ids) =>
            new System.Collections.Generic.Dictionary<WebBuildCompression, System.Collections.Generic.List<string>> { [WebBuildCompression.Disabled] = ids.ToList() };

        [Test]
        public void M8_OversizeBuild_ExitsOverBudget_AndNoZipIsWritten()
        {
            MakeBuild(_tmp, "x.data", 3 * 1024 * 1024);
            _settings.maxInitialMB = 1;
            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex("Size report"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("exceeds budget"));
            var code = PlatformBuild.PackageAll(PlanOf("none"), new System.Collections.Generic.List<string> { "none" }, _tmp, _settings, "g", "1.0");
            Assert.AreEqual(PlatformExitCode.OverBudget, code);
            Assert.AreEqual(0, Directory.GetFiles(_tmp, "*.zip").Length, "a rejected archive must not exist");
        }

        [Test]
        public void M8_WithinBudget_ExitsOk_AndWritesTheZip()
        {
            MakeBuild(_tmp, "x.data", 3 * 1024 * 1024);
            _settings.maxInitialMB = 50;
            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex("Size report"));
            var code = PlatformBuild.PackageAll(PlanOf("none"), new System.Collections.Generic.List<string> { "none" }, _tmp, _settings, "g", "1.0");
            Assert.AreEqual(PlatformExitCode.Ok, code);
            Assert.AreEqual(1, Directory.GetFiles(_tmp, "*.zip").Length);
        }

        [Test]
        public void M7_Poki_RejectsNonHashedFileNames_AndAcceptsHashedOnes()
        {
            var bad = MakeBuild(Path.Combine(_tmp, "a"), "disabled.data", 100);
            var ex = Assert.Throws<System.InvalidOperationException>(() =>
                PlatformPackager.Package(bad, Path.Combine(_tmp, "o1"), "g", "1", Get("poki"), null, _settings));
            StringAssert.Contains("Name Files As Hashes", ex.Message);
            var good = MakeBuild(Path.Combine(_tmp, "b"), new string('a', 32) + ".data", 100);
            Assert.DoesNotThrow(() => PlatformPackager.Package(good, Path.Combine(_tmp, "o2"), "g", "1", Get("poki"), null, _settings));
        }

        [Test]
        public void M7_BuildForcesHashedNames_OnlyWhenAPortalOfTheGroupRequiresThem()
        {
            Assert.IsTrue(PlatformBuild.NeedsHashedNames(new[] { "none", "poki" }));
            Assert.IsFalse(PlatformBuild.NeedsHashedNames(new[] { "none", "crazygames" }));
        }

        [Test]
        public void M6_PortalSdkTagsAreAsync_ExceptWhereTheVendorRequiresOrder()
        {
            string Html(string id) => IndexHtmlGenerator.Generate("<head><!--PSDK:HEAD--></head><body></body>", Get(id),
                new PortalSettings { id = id, gameId = "x" }, _settings);
            StringAssert.Contains("poki-sdk.js\" async></script>", Html("poki"));
            StringAssert.Contains("crazygames-sdk-v3.js\" async></script>", Html("crazygames"));
            StringAssert.Contains("playgama-bridge.js\"></script>", Html("playgama"));
            StringAssert.Contains("gamepix.sdk.js\"></script>", Html("gamepix"));
            StringAssert.DoesNotContain("gamepix.sdk.js\" async", Html("gamepix"));
            var html = Html("poki");
            Assert.Less(html.IndexOf("psdk-storage.js"), html.IndexOf("psdk-core.js"), "storage module loads before the core");
        }

        [Test]
        public void M6_Template_StartsTheUnityLoaderFromTheHead()
        {
            var html = File.ReadAllText(PackagePaths.TemplateFile);
            var head = html.Substring(0, html.IndexOf("</head>"));
            StringAssert.Contains("LOADER_FILENAME", head);
            StringAssert.DoesNotContain("preserveDrawingBuffer", html);
        }

        [Test]
        public void Zip_UsesTheCheapestLevelForPrecompressedFiles_AndSanitisesTheVersion()
        {
            var build = MakeBuild(Path.Combine(_tmp, "z"), "x.data", 10);
            File.WriteAllBytes(Path.Combine(build, "Build", "a.wasm.br"), new byte[100_000]);
            File.WriteAllBytes(Path.Combine(build, "Build", "b.wasm"), new byte[100_000]);
            var result = PlatformPackager.Package(build, Path.Combine(_tmp, "zo"), "g", "1.0/../x", Get("none"), null, _settings);
            StringAssert.DoesNotContain("/", Path.GetFileName(result.ZipPath).Replace("\\", "/"));
            Assert.AreEqual(System.IO.Compression.CompressionLevel.Fastest, ZipWriter.LevelFor("a.wasm.br"));
            Assert.AreEqual(System.IO.Compression.CompressionLevel.Fastest, ZipWriter.LevelFor("a.data.gz"));
            Assert.AreEqual(System.IO.Compression.CompressionLevel.Fastest, ZipWriter.LevelFor("a.unityweb"));
            Assert.AreEqual(System.IO.Compression.CompressionLevel.Optimal, ZipWriter.LevelFor("a.wasm"));
            using var zip = ZipFile.OpenRead(result.ZipPath);
            Assert.IsNotNull(zip.GetEntry("Build/a.wasm.br"));
            Assert.Less(zip.GetEntry("Build/b.wasm").CompressedLength, 1000, "plain zeros deflate to almost nothing");
        }

        [Test]
        public void M10_TemplateInstaller_KeepsLocalEdits_UnlessForced()
        {
            var folder = Path.Combine(_tmp, "tpl");
            var source = Path.Combine(_tmp, "src.html");
            File.WriteAllText(source, "v1");
            Assert.AreEqual(TemplateInstallResult.Installed, WebTemplateInstaller.Install(folder, source, false));
            Assert.AreEqual(TemplateInstallResult.Unchanged, WebTemplateInstaller.Install(folder, source, false));
            File.WriteAllText(source, "v2");
            Assert.AreEqual(TemplateInstallResult.Updated, WebTemplateInstaller.Install(folder, source, false), "untouched copy is updated");
            File.WriteAllText(Path.Combine(folder, "index.html"), "my edit");
            File.WriteAllText(source, "v3");
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("local edits"));
            Assert.AreEqual(TemplateInstallResult.KeptLocalEdits, WebTemplateInstaller.Install(folder, source, false));
            Assert.AreEqual("my edit", File.ReadAllText(Path.Combine(folder, "index.html")));
            Assert.AreEqual(TemplateInstallResult.Overwritten, WebTemplateInstaller.Install(folder, source, true));
            Assert.AreEqual("v3", File.ReadAllText(Path.Combine(folder, "index.html")));
        }
    }
}
