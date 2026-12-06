using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>Portal checklist, build manifest, result rows and the rule that the window itself holds no logic.</summary>
    public sealed class BuildWindowServiceTests
    {
        string tmp;
        PlatformSdkSettings settings;

        sealed class CancelAfter : IBuildProgress
        {
            readonly int allowed;
            int seen;
            public CancelAfter(int allowed) => this.allowed = allowed;
            public void Begin(int totalSteps) { }
            public bool Step(string message) => ++seen > allowed;
        }

        [SetUp]
        public void SetUp()
        {
            tmp = Path.Combine(Path.GetTempPath(), "psdk-win-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            settings = ScriptableObject.CreateInstance<PlatformSdkSettings>();
            SettingsAsset.SyncPortals(settings);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(tmp, true);
            UnityEngine.Object.DestroyImmediate(settings);
        }

        // ---- portal checklist ----

        [Test]
        public void Rows_CoverEveryCatalogPortal_AndWarnForAMissingOrPlaceholderGameId()
        {
            var rows = PortalChecklist.Rows(settings);
            CollectionAssert.AreEqual(PortalCatalog.All.Select(p => p.id).ToArray(), rows.Select(r => r.Id).ToArray());
            var needs = rows.First(r => r.NeedsGameId);
            Assert.IsNotNull(needs.Warning, "a portal that needs a gameId and has none warns inline");
            PortalChecklist.SetGameId(settings, needs.Id, "REPLACE_WITH_ID");
            StringAssert.Contains("placeholder", PortalChecklist.Row(settings, needs.Id).Warning);
            PortalChecklist.SetGameId(settings, needs.Id, "abc123");
            Assert.IsNull(PortalChecklist.Row(settings, needs.Id).Warning);
        }

        [Test]
        public void Setters_EditTheSettingsAsset_AndBlockingProblemsFollow()
        {
            foreach (var p in settings.portals)
            {
                PortalChecklist.SetEnabled(settings, p.id, false);
            }

            CollectionAssert.AreEqual(new[] { "No portal is enabled. Tick at least one." }, PortalChecklist.BlockingProblems(settings).ToArray());
            var needs = PortalChecklist.Rows(settings).First(r => r.NeedsGameId);
            PortalChecklist.SetEnabled(settings, needs.Id, true);
            Assert.AreEqual(1, PortalChecklist.BlockingProblems(settings).Count, "enabled but no gameId");
            PortalChecklist.SetGameId(settings, needs.Id, "abc123");
            PortalChecklist.SetCompression(settings, needs.Id, CompressionRequirement.Brotli);
            Assert.IsEmpty(PortalChecklist.BlockingProblems(settings));
            Assert.AreEqual("Brotli", PortalChecklist.Row(settings, needs.Id).Compression);
        }

        // ---- manifest + results ----

        static PortalResult Result(string id, bool passed, string zip = "") => new PortalResult { portal = id, compression = "Disabled", initialBytes = 10, totalBytes = 20, zipBytes = 5, budgetBytes = 100, passed = passed, message = "", zip = zip };

        [Test]
        public void Manifest_CarriesEveryDocumentedField_AndRoundTripsThroughJson()
        {
            var manifest = BuildManifest.Create("Game", "1.2.3", "0.2.0", "6000.3.10f1", "abc", new DateTime(2026, 12, 7, 8, 9, 10, DateTimeKind.Utc), "C:/out", PlatformExitCode.Ok, new[] { Result("poki", true, "g-poki-1.2.3.zip") });
            manifest.Write(tmp);
            var read = JsonUtility.FromJson<BuildManifest>(File.ReadAllText(Path.Combine(tmp, "build-manifest.json")));
            Assert.AreEqual(1, read.schemaVersion);
            Assert.AreEqual("Game", read.game);
            Assert.AreEqual("1.2.3", read.version);
            Assert.AreEqual("0.2.0", read.sdkVersion);
            Assert.AreEqual("6000.3.10f1", read.unityVersion);
            Assert.AreEqual("abc", read.commit);
            Assert.AreEqual("2026-12-07T08:09:10Z", read.timestampUtc);
            Assert.AreEqual("Ok", read.result);
            Assert.IsTrue(read.passed);
            Assert.AreEqual("g-poki-1.2.3.zip", read.portals[0].zip);
            Assert.AreEqual(5, read.portals[0].zipBytes);
            Assert.AreEqual("Disabled", read.portals[0].compression);
        }

        [Test]
        public void Manifest_PassedIsFalse_ForAFailedPortal_ANonOkExit_OrNoPortals()
        {
            bool Passed(PlatformExitCode code, params PortalResult[] rows) => BuildManifest.Create("g", "1", "s", "u", null, DateTime.UtcNow, tmp, code, rows).passed;
            Assert.IsTrue(Passed(PlatformExitCode.Ok, Result("a", true)));
            Assert.IsFalse(Passed(PlatformExitCode.Ok, Result("a", true), Result("b", false)));
            Assert.IsFalse(Passed(PlatformExitCode.OverBudget, Result("a", true)));
            Assert.IsFalse(Passed(PlatformExitCode.Ok));
        }

        [Test]
        public void FromReport_MakesZipRelativeToTheOutDir_AndReadsTheZipSizeThroughTheSeam()
        {
            var report = new SizeReportFile();
            report.Add("poki", new List<ArtifactSize>(), 40, 100, null, Path.Combine(tmp, "g-poki.zip"), "Brotli");
            report.Add("yandex", new List<ArtifactSize>(), 40, 100, "too big", null, "Disabled");
            var rows = BuildResults.FromReport(report, tmp, p => 1234);
            Assert.AreEqual("g-poki.zip", rows[0].zip);
            Assert.AreEqual(1234, rows[0].zipBytes);
            Assert.AreEqual("Brotli", rows[0].compression);
            Assert.AreEqual(0, rows[1].zipBytes);
            Assert.IsFalse(rows[1].passed);
            Assert.AreEqual("", rows[1].zip);
        }

        void MakeBuild()
        {
            var build = Path.Combine(tmp, "_build", "disabled");
            Directory.CreateDirectory(Path.Combine(build, "Build"));
            File.WriteAllText(Path.Combine(build, "index.html"), "<head><!--PSDK:HEAD--></head><body></body>");
            File.WriteAllBytes(Path.Combine(build, "Build", "x.data"), new byte[2048]);
        }

        static Dictionary<WebBuildCompression, List<string>> Plan(params string[] ids) => new Dictionary<WebBuildCompression, List<string>> { [WebBuildCompression.Disabled] = ids.ToList() };

        [Test]
        public void PackageAll_WritesTheManifest_WithTheCompressionOfTheBuildThatPackagedEachPortal()
        {
            MakeBuild();
            LogAssert.Expect(LogType.Log, new Regex("Size report"));
            var code = PlatformBuild.PackageAll(Plan("none"), new List<string> { "none" }, tmp, settings, "g", "1.0");
            Assert.AreEqual(PlatformExitCode.Ok, code);
            var manifest = JsonUtility.FromJson<BuildManifest>(File.ReadAllText(Path.Combine(tmp, "build-manifest.json")));
            Assert.AreEqual("g", manifest.game);
            Assert.AreEqual("Ok", manifest.result);
            Assert.IsTrue(manifest.passed);
            Assert.AreEqual("Disabled", manifest.portals[0].compression);
            Assert.IsTrue(File.Exists(Path.Combine(tmp, manifest.portals[0].zip)));
            Assert.Greater(manifest.portals[0].zipBytes, 0);
            Assert.That(manifest.commit == "" || Regex.IsMatch(manifest.commit, "^[0-9a-f]{40}$"));
        }

        [Test]
        public void PackageAll_CancelledBeforeAPortal_ReturnsCancelled_WritesNoZipForIt_AndSaysSoInTheManifest()
        {
            MakeBuild();
            var code = PlatformBuild.PackageAll(Plan("none"), new List<string> { "none" }, tmp, settings, "g", "1.0", new CancelAfter(0));
            Assert.AreEqual(PlatformExitCode.Cancelled, code);
            Assert.AreEqual(0, Directory.GetFiles(tmp, "*.zip").Length);
            var manifest = JsonUtility.FromJson<BuildManifest>(File.ReadAllText(Path.Combine(tmp, "build-manifest.json")));
            Assert.AreEqual("Cancelled", manifest.result);
            Assert.IsFalse(manifest.passed);
        }

        [Test]
        public void Stamp_NamesWhenTheSizeReportWasWritten_AndIsEmptyWithoutOne()
        {
            Assert.AreEqual(string.Empty, BuildResults.Stamp(tmp));
            File.WriteAllText(Path.Combine(tmp, SizeReportFile.FileName), "{}");
            File.SetLastWriteTimeUtc(Path.Combine(tmp, SizeReportFile.FileName), new DateTime(2026, 12, 7, 1, 2, 3, DateTimeKind.Utc));
            Assert.AreEqual("2026-12-07 01:02:03 UTC", BuildResults.Stamp(tmp));
        }

        [Test]
        public void ReportIsFresh_OnlyForRunsThatReachedPackaging()
        {
            Assert.IsTrue(BuildOutcome.ReportIsFresh(PlatformExitCode.OverBudget));
            Assert.IsFalse(BuildOutcome.ReportIsFresh(PlatformExitCode.BuildFailed));
            Assert.IsFalse(BuildOutcome.ReportIsFresh(PlatformExitCode.InvalidSettings));
        }
    }
}
