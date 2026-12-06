using NUnit.Framework;
using UnityEngine;

namespace VanhTran.PlatformSdk.Tests
{
    public sealed class AdPauseAndParsingTests
    {
        [Test]
        public void AdPause_DisabledDoesNothing()
        {
            var before = Time.timeScale;
            var pause = AdPause.Begin(false);
            Assert.AreEqual(before, Time.timeScale);
            pause.End();
            Assert.AreEqual(before, Time.timeScale);
        }

        [Test]
        public void AdPause_EndIsIdempotent()
        {
            var before = Time.timeScale;
            var pause = AdPause.Begin(true);
            Assert.AreEqual(0f, Time.timeScale);
            pause.End();
            Time.timeScale = 3f;
            pause.End();
            Assert.AreEqual(3f, Time.timeScale);
            Time.timeScale = before;
        }

        [Test]
        public void ParseFeatures_MapsKnownNamesAndWarnsOnUnknown()
        {
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Unknown feature 'teleport'"));
            var features = PlatformParsing.ParseFeatures(new[] { "interstitial", "REWARDED", "happyTime", "cloudSave", "teleport" });
            Assert.AreEqual(PlatformFeature.Interstitial | PlatformFeature.Rewarded | PlatformFeature.HappyTime | PlatformFeature.CloudSave, features);
            Assert.AreEqual(PlatformFeature.None, PlatformParsing.ParseFeatures(null));
        }

        [Test]
        public void InfoDto_ParsesTheJsPayload()
        {
            var json = "{\"id\":\"poki\",\"features\":[\"interstitial\"],\"language\":\"vi\",\"mobile\":true,\"degraded\":false,\"error\":\"\"}";
            var info = PlatformParsing.ToInfo(JsonUtility.FromJson<InfoDto>(json));
            Assert.AreEqual("poki", info.Id);
            Assert.AreEqual("vi", info.Language);
            Assert.IsTrue(info.IsMobile);
            Assert.AreEqual(PlatformFeature.Interstitial, info.Features);
        }

        [Test]
        public void AdResultDto_ParsesTheJsVerdict()
        {
            var result = JsonUtility.FromJson<AdResultDto>("{\"shown\":false,\"outcome\":\"undetermined\",\"reason\":\"noImpressionSignal\"}").ToResult();
            Assert.AreEqual(AdOutcome.Undetermined, result.Outcome);
            Assert.AreEqual("noImpressionSignal", result.Reason);
            Assert.IsFalse(result.Shown);
            Assert.AreEqual(AdOutcome.NotShown, JsonUtility.FromJson<AdResultDto>("{\"outcome\":\"garbage\"}").ToResult().Outcome);
            Assert.IsTrue(JsonUtility.FromJson<AdResultDto>("{\"shown\":true,\"outcome\":\"shown\"}").ToResult().Shown);
        }

        [Test]
        public void EditorProvider_StorageRoundtripUsesPlayerPrefsNamespace()
        {
            var provider = new EditorProvider(ScriptableObject.CreateInstance<PlatformSdkSettings>());
            const string key = "unit_test_key";
            provider.SetString(key, "hello");
            Assert.AreEqual("hello", provider.GetString(key, "x"));
            Assert.AreEqual("hello", PlayerPrefs.GetString("psdk:" + key));
            provider.DeleteKey(key);
            Assert.AreEqual("x", provider.GetString(key, "x"));
        }
    }
}
