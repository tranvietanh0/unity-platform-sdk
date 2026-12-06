using UnityEngine;

namespace VanhTran.PlatformSdk
{
    /// <summary>Pauses audio and game time while an ad runs, then restores the values found before the ad.</summary>
    internal struct AdPause
    {
        bool _active;
        bool _prevAudioPaused;
        float _prevTimeScale;

        public static AdPause Begin(bool enabled)
        {
            var pause = new AdPause();
            if (!enabled)
            {
                return pause;
            }

            pause._active = true;
            pause._prevAudioPaused = AudioListener.pause;
            pause._prevTimeScale = Time.timeScale;
            AudioListener.pause = true;
            Time.timeScale = 0f;
            return pause;
        }

        public void End()
        {
            if (!_active)
            {
                return;
            }

            AudioListener.pause = _prevAudioPaused;
            Time.timeScale = _prevTimeScale;
            _active = false;
        }
    }
}
