using UnityEngine;

namespace VanhTran.PlatformSdk
{
    /// <summary>
    /// Pauses audio and game time while an ad runs, then gives back what it took. A value the game already changed
    /// itself (a PauseChanged handler restoring timeScale) is left alone: End only undoes a pause that is still in force.
    /// </summary>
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

            if (AudioListener.pause)
            {
                AudioListener.pause = _prevAudioPaused;
            }

            if (Mathf.Approximately(Time.timeScale, 0f))
            {
                Time.timeScale = _prevTimeScale;
            }

            _active = false;
        }
    }
}
