using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>PR #1 review M3/M5/M2: ref-counted pause sources, replay, late features, C# ad ceiling.</summary>
    public sealed class PlatformStateTests
    {
        FakeProvider _fake;
        float _timeScale;
        bool _audio;
        PlatformSdkSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _audio = AudioListener.pause;
            _settings = ScriptableObject.CreateInstance<PlatformSdkSettings>();
            PlatformSdkSettings.OverrideForTests(_settings);
            _fake = new FakeProvider();
            Platform.UseProvider(_fake);
            Platform.InitAsync().Done();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            AudioListener.pause = _audio;
            Platform.ResetState();
            PlatformSdkSettings.OverrideForTests(null);
            Object.DestroyImmediate(_settings);
        }

        [Test]
        public void PauseState_IsReplayedToALateSubscriber()
        {
            _fake.RaisePause(true);
            _fake.RaiseMute(true);
            var pause = new List<bool>();
            var mute = new List<bool>();
            Platform.PauseChanged += pause.Add;
            Platform.MuteChanged += mute.Add;
            Assert.AreEqual(new[] { true }, pause);
            Assert.AreEqual(new[] { true }, mute);
            Assert.IsTrue(Platform.IsPaused);
            Assert.IsTrue(Platform.IsMuted);
        }

        [Test]
        public void TabVisible_CannotUnpauseWhileAnAdRuns()
        {
            var pause = new List<bool>();
            Platform.PauseChanged += pause.Add;
            _fake.AdOverride = async () =>
            {
                _fake.RaisePause(true);
                _fake.RaisePause(false);
                Assert.IsTrue(Platform.IsPaused, "ad still holds the pause");
                return true;
            };
            Platform.ShowInterstitialAsync().Done();
            Assert.AreEqual(new[] { true, false }, pause, "exactly one pause and one resume, none mid-ad");
        }

        [Test]
        public void PortalPause_OutlivesTheAd()
        {
            var pause = new List<bool>();
            Platform.PauseChanged += pause.Add;
            _fake.AdOverride = async () =>
            {
                _fake.RaisePause(true);
                return true;
            };
            Platform.ShowInterstitialAsync().Done();
            Assert.IsTrue(Platform.IsPaused, "portal pause is still active after the ad");
            _fake.RaisePause(false);
            Assert.AreEqual(new[] { true, false }, pause);
        }

        [Test]
        public void LateFeatures_UpdateSupports()
        {
            Assert.IsFalse(Platform.Supports(PlatformFeature.CloudSave));
            _fake.RaiseFeatures(PlatformFeature.CloudSave | PlatformFeature.Rewarded);
            Assert.IsTrue(Platform.Supports(PlatformFeature.CloudSave));
            Assert.AreEqual("fake", Platform.Info.Id);
            Assert.IsTrue(Platform.Info.IsInitialized);
        }

        [Test]
        public void AdCeiling_ReleasesTimeAudioAndPauseWhenTheProviderNeverAnswers()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            var never = new AwaitableCompletionSource<bool>();
            _fake.AdOverride = () => never.Awaitable;
            AwaitableCompletionSource frame = null;
            Platform.NextFrame = () =>
            {
                frame = new AwaitableCompletionSource();
                return frame.Awaitable;
            };
            Platform.FrameDelta = () => 40f;
            var pause = new List<bool>();
            Platform.PauseChanged += pause.Add;

            var pending = Platform.ShowInterstitialAsync().GetAwaiter();
            Assert.IsFalse(pending.IsCompleted);
            Assert.AreEqual(0f, Time.timeScale, "paused while the ad runs");
            frame.SetResult();
            frame.SetResult();
            frame.SetResult();
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("no answer"));
            Assert.IsTrue(pending.IsCompleted, "ceiling elapsed (3 x 40 s > 90 s)");
            Assert.IsFalse(pending.GetResult());
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(AudioListener.pause);
            Assert.AreEqual(AdOutcome.Undetermined, Platform.LastAdOutcome);
            Assert.AreEqual("timeout", Platform.LastAdReason);
            Assert.AreEqual(new[] { true, false }, pause);
        }

        [Test]
        public void AdCeiling_Values_AreAboveTheJsHolds()
        {
            Assert.Greater(Platform.AdCeilingInterstitialSeconds, 75f);
            Assert.Greater(Platform.AdCeilingRewardedSeconds, 180f);
        }

        [Test]
        public void Storage_RoundtripDeleteAndEmptyKeyRejected()
        {
            Platform.InitAsync().Done();
            Assert.AreEqual("d", Platform.GetString("k", "d"));
            Platform.SetString("k", "v");
            Assert.AreEqual("v", Platform.GetString("k"));
            Platform.DeleteKey("k");
            Assert.IsNull(Platform.GetString("k"));
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("key must not be empty"));
            Platform.SetString("", "x");
            Assert.IsEmpty(_fake.Store);
        }
    }
}
