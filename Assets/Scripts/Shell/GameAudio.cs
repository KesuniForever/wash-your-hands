using System;
using UnityEngine;

namespace WashYourHands.Shell
{
    /// <summary>Volume buses (no AudioMixer; see the decision log). <see cref="Ui"/> follows <see cref="Sfx"/>.</summary>
    public enum AudioBus
    {
        /// <summary>Music.</summary>
        Music = 0,
        /// <summary>Gameplay feedback: counter bell, heartbeat, phone buzz, trace hum and sting.</summary>
        Sfx = 1,
        /// <summary>Dialogue breaths, "hm" and per-letter typewriter ticks.</summary>
        Voice = 2,
        /// <summary>Fan hum, car idle, room tone.</summary>
        Ambience = 3,
        /// <summary>Shell sounds; follows the Sound effects volume.</summary>
        Ui = 4,
    }

    /// <summary>
    /// Script-driven volume buses. Master goes through <c>AudioListener.volume</c>; each bus
    /// scales the sources routed to it through <see cref="AudioBusMember"/>. Volumes are set by
    /// <see cref="GameSettings"/>; game code only calls <see cref="Route"/>.
    /// </summary>
    public static class GameAudio
    {
        private static float _master = 1f;
        private static float _music = 1f;
        private static float _sfx = 1f;
        private static float _voice = 1f;
        private static float _ambience = 1f;
        private static AudioSource _shellSource;

        /// <summary>Raised after any bus or the master volume changes.</summary>
        public static event Action VolumesChanged;

        /// <summary>Linear master volume (0..1), applied to <c>AudioListener.volume</c>.</summary>
        public static float MasterVolume => _master;

        /// <summary>Linear volume of <paramref name="bus"/> (0..1). The master is not included.</summary>
        public static float BusVolume(AudioBus bus)
        {
            switch (bus)
            {
                case AudioBus.Music: return _music;
                case AudioBus.Sfx:
                case AudioBus.Ui: return _sfx;
                case AudioBus.Voice: return _voice;
                case AudioBus.Ambience: return _ambience;
                default: return 1f;
            }
        }

        /// <summary>
        /// Puts <paramref name="source"/> on <paramref name="bus"/>. The first call remembers the
        /// source's current volume as its authored volume; after that the source plays at
        /// authored × bus. Calling again only changes the bus. To fade or duck a routed source,
        /// call <see cref="AudioBusMember.SetAuthoredVolume"/> instead of writing <c>source.volume</c>.
        /// </summary>
        /// <returns>The member component, or null when <paramref name="source"/> is null.</returns>
        public static AudioBusMember Route(AudioSource source, AudioBus bus)
        {
            if (source == null) return null;
            foreach (AudioBusMember existing in source.GetComponents<AudioBusMember>())
            {
                if (existing.Source == source)
                {
                    existing.SetBus(bus);
                    return existing;
                }
            }

            AudioBusMember member = source.gameObject.AddComponent<AudioBusMember>();
            member.Bind(source, bus);
            return member;
        }

        /// <summary>
        /// Plays a 2D one-shot that ignores <c>AudioListener.pause</c>, so it is heard while the
        /// game is paused (shell sounds, the Sound effects preview).
        /// </summary>
        public static void PlayShellOneShot(AudioClip clip, AudioBus bus = AudioBus.Ui, float volumeScale = 1f)
        {
            if (clip == null) return;
            if (_shellSource == null)
            {
                var go = new GameObject("[ShellAudio]");
                UnityEngine.Object.DontDestroyOnLoad(go);
                _shellSource = go.AddComponent<AudioSource>();
                _shellSource.playOnAwake = false;
                _shellSource.spatialBlend = 0f;
                _shellSource.ignoreListenerPause = true;
            }

            _shellSource.PlayOneShot(clip, Mathf.Clamp01(volumeScale) * BusVolume(bus));
        }

        /// <summary>Writes the master volume to <c>AudioListener.volume</c> again (for example after a debug mute).</summary>
        public static void ApplyMaster() => AudioListener.volume = _master;

        /// <summary>Sets every level at once (linear 0..1). Called by <see cref="GameSettings"/>.</summary>
        internal static void SetLevels(float master, float music, float sfx, float voice, float ambience)
        {
            _master = Mathf.Clamp01(master);
            _music = Mathf.Clamp01(music);
            _sfx = Mathf.Clamp01(sfx);
            _voice = Mathf.Clamp01(voice);
            _ambience = Mathf.Clamp01(ambience);
            ApplyMaster();
            VolumesChanged?.Invoke();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _master = _music = _sfx = _voice = _ambience = 1f;
            _shellSource = null;
            VolumesChanged = null;
        }
    }
}
