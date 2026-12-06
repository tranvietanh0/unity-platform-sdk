using NUnit.Framework;
using UnityEngine;

namespace VanhTran.PlatformSdk.Tests
{
    /// <summary>Round-2 review N4: the SDK's own ad pause must cooperate with games that handle PauseChanged themselves.</summary>
    public sealed class AdPauseOrderTests
    {
        FakeProvider _fake;
        PlatformSdkSettings _settings;
        float _timeScale;
        bool _audioPause;
        float _saved;

        [SetUp]
        public void SetUp()
        {
            _timeScale = Time.timeScale;
            _audioPause = AudioListener.pause;
            Time.timeScale = 1f;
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
            AudioListener.pause = _audioPause;
            Platform.ResetState();
            PlatformSdkSettings.OverrideForTests(null);
            Object.DestroyImmediate(_settings);
        }

        void GameHandler(bool paused)
        {
            if (paused)
            {
                _saved = Time.timeScale;
                Time.timeScale = 0f;
            }
            else
            {
                Time.timeScale = _saved;
            }
        }

        [Test]
        public void Ad_WithGameOwnedTimeScaleHandler_ResumesAfterTheAd()
        {
            Platform.PauseChanged += GameHandler;
            Assert.IsTrue(Platform.ShowInterstitialAsync().Done());
            Assert.AreEqual(1f, Time.timeScale, "a handler that saved 0 must not leave the game frozen");
            Assert.IsFalse(Platform.IsPaused);
        }

        [Test]
        public void Ad_WhilePortalPauseIsActive_KeepsTimeStoppedUntilThePortalReleases()
        {
            _fake.RaisePause(true);
            Assert.IsTrue(Platform.ShowInterstitialAsync().Done());
            Assert.IsTrue(Platform.IsPaused);
            Assert.AreEqual(0f, Time.timeScale, "time must not run while PauseChanged last said true");
            _fake.RaisePause(false);
            Assert.AreEqual(1f, Time.timeScale, "the timeScale saved at Begin comes back once nothing holds the pause");
        }

        [Test]
        public void InfoDto_ParsesStorageBackend()
        {
            var portal = PlatformParsing.ToInfo(JsonUtility.FromJson<InfoDto>("{\"id\":\"yandex\",\"storageBackend\":\"portal\"}"));
            var local = PlatformParsing.ToInfo(JsonUtility.FromJson<InfoDto>("{\"id\":\"yandex\",\"storageBackend\":\"local\"}"));
            Assert.AreEqual(StorageBackend.Portal, portal.StorageBackend);
            Assert.AreEqual(StorageBackend.Local, local.StorageBackend);
        }
    }
}
