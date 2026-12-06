using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace VanhTran.PlatformSdk.Tests
{
    public sealed class PlatformTests
    {
        FakeProvider _fake;
        float _timeScale;
        bool _audioPause;
        PlatformSdkSettings _settings;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _audioPause = AudioListener.pause;
            _settings = ScriptableObject.CreateInstance<PlatformSdkSettings>();
            PlatformSdkSettings.OverrideForTests(_settings);
            _fake = new FakeProvider();
            Platform.UseProvider(_fake);
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = _timeScale;
            AudioListener.pause = _audioPause;
            Platform.ResetState();
            PlatformSdkSettings.OverrideForTests(null);
            Object.DestroyImmediate(_settings);
        }

        [Test]
        public void InitAsync_FillsInfo_AndIsIdempotent()
        {
            Platform.InitAsync().Done();
            Platform.InitAsync().Done();
            Assert.IsTrue(Platform.Info.IsInitialized);
            Assert.AreEqual("fake", Platform.Info.Id);
            Assert.IsTrue(Platform.Supports(PlatformFeature.Rewarded));
            Assert.IsFalse(Platform.Supports(PlatformFeature.Purchase));
        }

        [Test]
        public void InitAsync_FailedProvider_LogsErrorAndContinuesWithoutFeatures()
        {
            _fake.ThrowOnInit = true;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("Init failed"));
            Platform.InitAsync().Done();
            Assert.IsTrue(Platform.Info.IsInitialized);
            Assert.AreEqual(PlatformFeature.None, Platform.Info.Features);
            Assert.IsFalse(Platform.ShowInterstitialAsync().Done());
        }

        [Test]
        public void CallsBeforeInit_AreRejectedWithAnError()
        {
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("before InitAsync"));
            Platform.GameplayStart();
            Assert.IsEmpty(_fake.Calls);
        }

        [Test]
        public void Gameplay_StartStopAreIdempotentPairs()
        {
            Platform.InitAsync().Done();
            Platform.GameplayStart();
            Platform.GameplayStart();
            Platform.GameplayStop();
            Platform.GameplayStop();
            Assert.AreEqual(new[] { "gameplayStart", "gameplayStop" }, _fake.Calls);
        }

        [Test]
        public void Interstitial_PausesAudioAndTime_ThenRestoresPreviousValues()
        {
            Time.timeScale = 0.5f;
            AudioListener.pause = false;
            Platform.InitAsync().Done();
            Assert.IsTrue(Platform.ShowInterstitialAsync("level_end").Done());
            Assert.AreEqual(0f, _fake.TimeScaleDuringAd);
            Assert.IsTrue(_fake.AudioPausedDuringAd);
            Assert.AreEqual(0.5f, Time.timeScale);
            Assert.IsFalse(AudioListener.pause);
            Assert.Contains("ad:Interstitial:level_end", _fake.Calls);
        }

        [Test]
        public void Ad_WrapsActiveGameplayInStopAndStart()
        {
            Platform.InitAsync().Done();
            Platform.GameplayStart();
            Platform.ShowRewardedAsync().Done();
            Assert.AreEqual(new[] { "gameplayStart", "gameplayStop", "ad:Rewarded:", "gameplayStart" }, _fake.Calls);
        }

        [Test]
        public void Ad_WithoutActiveGameplay_DoesNotTouchGameplay()
        {
            Platform.InitAsync().Done();
            Platform.ShowInterstitialAsync().Done();
            Assert.AreEqual(new[] { "ad:Interstitial:" }, _fake.Calls);
        }

        [Test]
        public void Ad_PauseToggleOff_LeavesTimeAlone()
        {
            _settings.pauseDuringAds = false;
            Platform.InitAsync().Done();
            Platform.ShowInterstitialAsync().Done();
            Assert.AreEqual(_timeScale, _fake.TimeScaleDuringAd);
        }

        [Test]
        public void Rewarded_ReturnsProviderResult()
        {
            Platform.InitAsync().Done();
            _fake.AdResult = false;
            Assert.IsFalse(Platform.ShowRewardedAsync().Done());
            _fake.AdResult = true;
            Assert.IsTrue(Platform.ShowRewardedAsync().Done());
        }

        [Test]
        public void LastAdOutcome_ExposesTriState_AndUndeterminedMapsToFalse()
        {
            Platform.InitAsync().Done();
            Assert.AreEqual(AdOutcome.None, Platform.LastAdOutcome);
            Assert.IsTrue(Platform.ShowRewardedAsync().Done());
            Assert.AreEqual(AdOutcome.Shown, Platform.LastAdOutcome);
            _fake.OutcomeOverride = AdOutcome.Undetermined;
            _fake.ReasonOverride = "noImpressionSignal";
            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex("Undetermined \\(noImpressionSignal\\)"));
            Assert.IsFalse(Platform.ShowInterstitialAsync().Done());
            Assert.AreEqual(AdOutcome.Undetermined, Platform.LastAdOutcome);
            Assert.AreEqual("noImpressionSignal", Platform.LastAdReason);
        }

        [Test]
        public void Ad_UnsupportedFeature_ReturnsFalseWithoutCallingProvider()
        {
            _fake.Features = PlatformFeature.Interstitial;
            Platform.InitAsync().Done();
            Assert.IsFalse(Platform.ShowRewardedAsync().Done());
            Assert.IsEmpty(_fake.Calls);
        }

        [Test]
        public void Ad_ProviderThrows_LogsErrorReturnsFalseAndRestoresState()
        {
            Platform.InitAsync().Done();
            Time.timeScale = 1f;
            _fake.ThrowOnAd = true;
            LogAssert.Expect(LogType.Error, new System.Text.RegularExpressions.Regex("failed"));
            Assert.IsFalse(Platform.ShowInterstitialAsync().Done());
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void PauseAndMuteEvents_FireAroundAdAndFromProvider()
        {
            Platform.InitAsync().Done();
            var pause = new System.Collections.Generic.List<bool>();
            var mute = new System.Collections.Generic.List<bool>();
            Platform.PauseChanged += pause.Add;
            Platform.MuteChanged += mute.Add;
            Platform.ShowInterstitialAsync().Done();
            Assert.AreEqual(new[] { true, false }, pause);
            Assert.AreEqual(new[] { true, false }, mute);
            _fake.RaisePause(true);
            _fake.RaiseMute(true);
            Assert.AreEqual(new[] { true, false, true }, pause);
            Assert.AreEqual(new[] { true, false, true }, mute);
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

        [Test]
        public void HappyTime_IsClampedAndGatedByFeature()
        {
            Platform.InitAsync().Done();
            Platform.HappyTime(5f);
            Assert.Contains("happy:1", _fake.Calls);
            Platform.ResetState();
            _fake = new FakeProvider { Features = PlatformFeature.None };
            Platform.UseProvider(_fake);
            Platform.InitAsync().Done();
            Platform.HappyTime();
            Assert.IsEmpty(_fake.Calls);
        }
    }
}
