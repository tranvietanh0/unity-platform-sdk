using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>v0.1.1: portal ids are validated before a package is built, "-portals all" and "-listPortals" read the settings asset.</summary>
    public sealed class PortalSelectionTests
    {
        PlatformSdkSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _settings = ScriptableObject.CreateInstance<PlatformSdkSettings>();
            _settings.portals.Add(new PortalSettings { id = "none", enabled = true });
            _settings.portals.Add(new PortalSettings { id = "poki", enabled = false });
            _settings.portals.Add(new PortalSettings { id = "gamedistribution", enabled = true, gameId = "REPLACE_WITH_GAMEDISTRIBUTION_GAME_ID" });
            _settings.portals.Add(new PortalSettings { id = "gamemonetize", enabled = true, gameId = "abc123" });
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_settings);

        static PortalProfile Profile(string id)
        {
            Assert.IsTrue(PortalCatalog.TryGet(id, out var profile));
            return profile;
        }

        [TestCase("REPLACE_WITH_GAMEDISTRIBUTION_GAME_ID")]
        [TestCase("replace_with_x")]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        [TestCase("has space")]
        [TestCase("x<y")]
        public void GameId_MissingBlankOrPlaceholder_IsRejected_NamingPortalAndField(string gameId)
        {
            var error = PortalSelection.Validate(Profile("gamedistribution"), new PortalSettings { id = "gamedistribution", gameId = gameId });
            Assert.IsNotNull(error);
            StringAssert.Contains("gamedistribution", error);
            StringAssert.Contains("PlatformSdkSettings.portals['gamedistribution'].gameId", error);
        }

        [Test]
        public void GameId_RealIdIsAccepted_BlankIsFineWhereNoIdIsNeeded_ButAPlaceholderStillIsNot()
        {
            Assert.IsNull(PortalSelection.Validate(Profile("gamedistribution"), new PortalSettings { gameId = "a1b2-C3_d4.e5" }));
            Assert.IsNull(PortalSelection.Validate(Profile("poki"), new PortalSettings { gameId = string.Empty }));
            Assert.IsNotNull(PortalSelection.Validate(Profile("poki"), new PortalSettings { gameId = "REPLACE_WITH_ME" }));
        }

        [Test]
        public void IndexHtml_PlaceholderGameId_Throws()
        {
            Assert.Throws<System.InvalidOperationException>(() => IndexHtmlGenerator.Generate("<!--PSDK:HEAD-->", Profile("gamedistribution"),
                new PortalSettings { gameId = "REPLACE_WITH_GAMEDISTRIBUTION_GAME_ID" }, _settings));
        }

        [Test]
        public void ValidateIds_ReportsOnlyTheBadPortals_AndExitCodeIs7()
        {
            var errors = PortalSelection.Validate(new[] { "none", "gamedistribution", "gamemonetize" }, _settings);
            Assert.AreEqual(1, errors.Count);
            StringAssert.Contains("gamedistribution", errors[0]);
            Assert.AreEqual(7, (int)PlatformExitCode.InvalidSettings);
        }

        [Test]
        public void All_And_NoPortalsFlag_MeanEveryPortalEnabledInTheSettings()
        {
            var enabled = new[] { "none", "gamedistribution", "gamemonetize" };
            CollectionAssert.AreEqual(enabled, PortalSelection.Resolve(new[] { "all" }, _settings));
            CollectionAssert.AreEqual(enabled, PortalSelection.Resolve(new string[0], _settings));
            CollectionAssert.AreEqual(new[] { "poki", "none" }, PortalSelection.Resolve(new[] { "poki", "none" }, _settings));
        }

        [Test]
        public void ListJson_HasEveryCatalogPortal_WithEnabledCompressionAndConfigured()
        {
            var json = PortalSelection.ListJson(_settings);
            StringAssert.StartsWith("[{", json);
            Assert.AreEqual(PortalCatalog.All.Count, json.Split(new[] { "\"id\":" }, System.StringSplitOptions.None).Length - 1);
            StringAssert.Contains("{\"id\":\"poki\",\"enabled\":false,\"compression\":\"disabled\",\"configured\":true}", json);
            StringAssert.Contains("{\"id\":\"gamedistribution\",\"enabled\":true,\"compression\":\"disabled\",\"configured\":false}", json);
            StringAssert.Contains("{\"id\":\"gamemonetize\",\"enabled\":true,\"compression\":\"disabled\",\"configured\":true}", json);
        }

        [Test]
        public void SizeReportFile_WritesJsonWithThePerPortalNumbers()
        {
            var tmp = Path.Combine(Path.GetTempPath(), "psdk-size-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                var report = new SizeReportFile();
                var files = new[] { new ArtifactSize("a.wasm", 100, 50, 40, false), new ArtifactSize("b.data.br", 30, 30, 30, true) };
                report.Add("poki", files, 1000, 2 * SizeReport.Mb, null, "poki.zip");
                report.Add("none", files, 1000, 10, "over budget", null);
                UnityEngine.TestTools.LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex("PSDK_SIZE_REPORT"));
                report.Write(tmp);
                var read = JsonUtility.FromJson<SizeReportFile>(File.ReadAllText(Path.Combine(tmp, "size-report.json")));
                Assert.AreEqual(2, read.portals.Count);
                Assert.AreEqual(70, read.portals[0].initialBytes);
                Assert.IsTrue(read.portals[0].passed);
                Assert.IsFalse(read.portals[1].passed);
                Assert.AreEqual("a.wasm", read.portals[0].files.First().name);
            }
            finally
            {
                if (Directory.Exists(tmp))
                {
                    Directory.Delete(tmp, true);
                }
            }
        }

        [Test]
        public void FirstInterstitialDelay_DefaultsToUnsetInTheCatalog_AndReachesThePageConfig()
        {
            Assert.IsTrue(PortalCatalog.All.All(p => p.firstInterstitialDelayMs == -1));
            var html = IndexHtmlGenerator.Generate("<!--PSDK:HEAD-->", Profile("gamemonetize"), new PortalSettings { gameId = "abc123" }, _settings);
            StringAssert.Contains("\"firstInterstitialDelayMs\":-1", html);
        }
    }
}
