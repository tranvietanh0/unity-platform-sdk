using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using VanhTran.PlatformSdk.Editor;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>build-manifest.json is the only thing the studio reads: every run that is not a -listPortals call must replace it, however early it stops.</summary>
    public sealed class ManifestAlwaysWrittenTests
    {
        string tmp;
        PlatformSdkSettings settings;

        sealed class CancelNow : IBuildProgress
        {
            public void Begin(int totalSteps) { }
            public bool Step(string message) => true;
        }

        [SetUp]
        public void SetUp()
        {
            tmp = Path.Combine(Path.GetTempPath(), "psdk-man-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmp);
            File.WriteAllText(Path.Combine(tmp, BuildManifest.FileName), "{\"result\":\"Ok\",\"passed\":true,\"exitCode\":0}");
            File.WriteAllText(Path.Combine(tmp, SizeReportFile.FileName), "{\"portals\":[{\"portal\":\"stale\",\"passed\":true}]}");
            settings = ScriptableObject.CreateInstance<PlatformSdkSettings>();
            SettingsAsset.SyncPortals(settings);
        }

        [TearDown]
        public void TearDown()
        {
            Directory.Delete(tmp, true);
            UnityEngine.Object.DestroyImmediate(settings);
        }

        BuildManifest Manifest() => JsonUtility.FromJson<BuildManifest>(File.ReadAllText(Path.Combine(tmp, BuildManifest.FileName)));

        BuildRequest Request(params string[] portals)
        {
            var request = new BuildRequest { OutDir = tmp };
            request.Portals.AddRange(portals);
            return request;
        }

        void AssertFreshFailure(PlatformExitCode expected)
        {
            var manifest = Manifest();
            Assert.AreEqual(expected.ToString(), manifest.result, "a stale passed:true manifest must not survive a failed run");
            Assert.AreEqual((int)expected, manifest.exitCode);
            Assert.IsFalse(manifest.passed);
            Assert.IsEmpty(manifest.portals);
            var report = Path.Combine(tmp, SizeReportFile.FileName);
            Assert.IsFalse(File.Exists(report) && File.ReadAllText(report).Contains("stale"), "a stale size report must not survive either");
        }

        [Test]
        public void UnknownPortal_ReplacesTheStaleManifest()
        {
            LogAssert.Expect(LogType.Error, new Regex("Unknown portal"));
            Assert.AreEqual(PlatformExitCode.UnknownPortal, PlatformBuild.Run(Request("nope"), settings));
            AssertFreshFailure(PlatformExitCode.UnknownPortal);
        }

        [Test]
        public void InvalidSettings_ReplacesTheStaleManifest()
        {
            var needsId = PortalCatalog.All.First(p => p.needsGameId).id;
            LogAssert.Expect(LogType.Error, new Regex("gameId"));
            Assert.AreEqual(PlatformExitCode.InvalidSettings, PlatformBuild.Run(Request(needsId), settings));
            AssertFreshFailure(PlatformExitCode.InvalidSettings);
        }

        [Test]
        public void CancelBeforeTheFirstBuild_ReplacesTheStaleManifest()
        {
            var request = Request("none");
            request.Progress = new CancelNow();
            Assert.AreEqual(PlatformExitCode.Cancelled, PlatformBuild.Run(request, settings));
            AssertFreshFailure(PlatformExitCode.Cancelled);
        }

        [Test]
        public void BuildFailed_ReplacesTheStaleManifest()
        {
            var scenes = EditorBuildSettings.scenes;
            try
            {
                EditorBuildSettings.scenes = new EditorBuildSettingsScene[0];
                LogAssert.Expect(LogType.Error, new Regex("No enabled scenes"));
                Assert.AreEqual(PlatformExitCode.BuildFailed, PlatformBuild.Run(Request("none"), settings));
                AssertFreshFailure(PlatformExitCode.BuildFailed);
            }
            finally
            {
                EditorBuildSettings.scenes = scenes;
            }
        }

        [Test]
        public void ListPortals_IsNotABuild_AndLeavesTheManifestAlone()
        {
            var request = Request();
            request.ListPortals = true;
            LogAssert.Expect(LogType.Log, new Regex("PSDK_PORTALS"));
            Assert.AreEqual(PlatformExitCode.Ok, PlatformBuild.Run(request, settings));
            Assert.AreEqual("Ok", Manifest().result);
            Assert.IsTrue(Manifest().passed, "listing portals is not a run");
        }
    }
}
