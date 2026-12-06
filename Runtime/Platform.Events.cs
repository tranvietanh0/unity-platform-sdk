using System;

namespace VanhTran.PlatformSdk
{
    public static partial class Platform
    {
        static Action<bool> s_pauseChanged;
        static Action<bool> s_muteChanged;
        static readonly SourceMix s_pause = new SourceMix { Changed = OnPauseMixChanged };
        static readonly SourceMix s_mute = new SourceMix { Changed = v => s_muteChanged?.Invoke(v) };

        static void OnPauseMixChanged(bool paused)
        {
            s_pauseChanged?.Invoke(paused);
            if (!paused)
            {
                s_deferredAdPause.End();
                s_deferredAdPause = default;
            }
        }

        /// <summary>
        /// Raised on the main thread when the game should pause (ad running, tab hidden, portal pause). Ref-counted:
        /// false only when every source is clear. A new subscriber is told at once if a pause is already active.
        /// </summary>
        public static event Action<bool> PauseChanged
        {
            add
            {
                s_pauseChanged += value;
                if (s_pause.Value)
                {
                    value(true);
                }
            }
            remove => s_pauseChanged -= value;
        }

        /// <summary>Raised on the main thread when audio should be muted. Same ref-counting and replay as <see cref="PauseChanged"/>.</summary>
        public static event Action<bool> MuteChanged
        {
            add
            {
                s_muteChanged += value;
                if (s_mute.Value)
                {
                    value(true);
                }
            }
            remove => s_muteChanged -= value;
        }

        public static bool IsPaused => s_pause.Value;

        public static bool IsMuted => s_mute.Value;
    }
}
