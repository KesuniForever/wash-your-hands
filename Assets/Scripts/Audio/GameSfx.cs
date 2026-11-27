using UnityEngine;
using WashYourHands.Shell;

namespace WashYourHands.Audio
{
    /// <summary>
    /// Plays sound-pass events by id (production/audio/sound-pass/sfx-spec.md §2) from
    /// <see cref="AudioCatalog"/>. One-shots use a pooled set of sources routed through
    /// <see cref="GameAudio"/>; loops are configured onto a source the caller owns with
    /// <see cref="Configure"/> or <see cref="CreateSource"/>. No clip, level or pitch lives in
    /// gameplay code.
    /// </summary>
    public static class GameSfx
    {
        private const int PoolSize = 16;

        private static AudioSource[] _pool;
        private static AudioBusMember[] _members;
        private static AudioLowPassFilter[] _filters;
        private static int _next;

        /// <summary>dB to linear gain; -80 dB and below is silence.</summary>
        public static float DbToLinear(float db) => db <= -79.9f ? 0f : Mathf.Pow(10f, db / 20f);

        /// <summary>The catalog entry for <paramref name="id"/>, or null.</summary>
        public static AudioCatalog.Entry Find(string id)
        {
            AudioCatalog c = AudioCatalog.Instance;
            return c != null ? c.Find(id) : null;
        }

        /// <summary>
        /// Plays a one-shot. <paramref name="at"/> null = 2D; a position = 3D when the entry has a
        /// spatial blend. <paramref name="variant"/> -1 picks at random without repeats.
        /// <paramref name="bus"/> overrides the entry's bus (the settings slider ticks).
        /// </summary>
        /// <returns>The source playing it, or null when the event or its clip is missing.</returns>
        public static AudioSource Play(string id, Vector3? at = null, float pitchScale = 1f, float gainDb = 0f,
            int variant = -1, AudioBus? bus = null)
        {
            AudioCatalog.Entry e = Find(id);
            AudioClip clip = Pick(e, variant);
            if (clip == null) return null;

            EnsurePool();
            int i = FreeVoice();
            AudioSource s = _pool[i];
            s.Stop();
            s.transform.position = at ?? Vector3.zero;
            bool spatial = at.HasValue && e.SpatialBlend > 0f;
            s.spatialBlend = spatial ? e.SpatialBlend : 0f;
            s.minDistance = Mathf.Max(0.01f, e.MinDistance);
            s.maxDistance = Mathf.Max(s.minDistance + 0.01f, e.MaxDistance);
            s.rolloffMode = e.Rolloff;
            s.clip = clip;
            s.loop = false;
            s.pitch = e.Pitch * pitchScale * (1f + Random.Range(-e.PitchJitter, e.PitchJitter));
            s.ignoreListenerPause = e.IgnoreListenerPause;
            _filters[i].enabled = e.LowPassHz > 0f;
            if (e.LowPassHz > 0f) _filters[i].cutoffFrequency = e.LowPassHz;
            _members[i].SetBus(bus ?? e.Bus);
            _members[i].SetAuthoredVolume(e.Volume * DbToLinear(gainDb));
            s.Play();
            return s;
        }

        /// <summary>
        /// Puts event <paramref name="id"/> on a source the caller owns (clip, loop, pitch, space,
        /// bus and authored volume). Without a catalog entry the source is only routed to SFX.
        /// Fade it through the returned member's <see cref="AudioBusMember.SetAuthoredVolume"/>.
        /// </summary>
        public static AudioBusMember Configure(AudioSource source, string id)
        {
            if (source == null) return null;
            AudioCatalog.Entry e = Find(id);
            if (e == null) return GameAudio.Route(source, AudioBus.Sfx);

            AudioClip clip = Pick(e);
            if (clip != null) source.clip = clip;
            source.playOnAwake = false;
            source.loop = e.Loop;
            source.pitch = e.Pitch;
            source.ignoreListenerPause = e.IgnoreListenerPause;
            source.spatialBlend = e.SpatialBlend;
            if (e.SpatialBlend > 0f)
            {
                source.minDistance = Mathf.Max(0.01f, e.MinDistance);
                source.maxDistance = Mathf.Max(source.minDistance + 0.01f, e.MaxDistance);
                source.rolloffMode = e.Rolloff;
            }

            if (e.LowPassHz > 0f)
            {
                AudioLowPassFilter f = source.GetComponent<AudioLowPassFilter>();
                if (f == null) f = source.gameObject.AddComponent<AudioLowPassFilter>();
                f.cutoffFrequency = e.LowPassHz;
            }

            AudioBusMember m = GameAudio.Route(source, e.Bus);
            m.SetAuthoredVolume(e.Volume);
            return m;
        }

        /// <summary>Adds a source for event <paramref name="id"/> to <paramref name="host"/>; null when the event is unknown.</summary>
        public static AudioBusMember CreateSource(string id, GameObject host)
        {
            if (host == null || Find(id) == null) return null;
            AudioSource s = host.AddComponent<AudioSource>();
            s.playOnAwake = false;
            return Configure(s, id);
        }

        /// <summary>A clip of <paramref name="e"/>: <paramref name="variant"/>, or random without an immediate repeat.</summary>
        public static AudioClip Pick(AudioCatalog.Entry e, int variant = -1)
        {
            if (e == null || e.Clips == null || e.Clips.Length == 0) return null;
            int n = e.Clips.Length;
            int i;
            if (variant >= 0) i = Mathf.Min(variant, n - 1);
            else if (n == 1) i = 0;
            else if (e.LastPick < 0 || e.LastPick >= n) i = Random.Range(0, n);
            else
            {
                i = Random.Range(0, n - 1);
                if (i >= e.LastPick) i++;
            }

            e.LastPick = i;
            return e.Clips[i];
        }

        /// <summary>
        /// Routes every loaded AudioSource that has no bus yet: by its clip's catalog entry
        /// (fans, car idle → Ambience), else SFX (bell, heartbeat, phone, trace sting, doors).
        /// </summary>
        /// <returns>How many sources were routed.</returns>
        public static int RouteUnrouted()
        {
            AudioCatalog c = AudioCatalog.Instance;
            int routed = 0;
            foreach (AudioSource s in Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (s == null || s.gameObject.name == "[ShellAudio]" || IsRouted(s)) continue;
                AudioCatalog.Entry e = c != null ? c.FindByClip(s.clip) : null;
                GameAudio.Route(s, e != null ? e.Bus : AudioBus.Sfx);
                routed++;
            }

            return routed;
        }

        private static bool IsRouted(AudioSource s)
        {
            foreach (AudioBusMember m in s.GetComponents<AudioBusMember>())
            {
                if (m.Source == s) return true;
            }

            return false;
        }

        private static int FreeVoice()
        {
            for (int k = 0; k < PoolSize; k++)
            {
                int i = (_next + k) % PoolSize;
                if (_pool[i].isPlaying) continue;
                _next = (i + 1) % PoolSize;
                return i;
            }

            int steal = _next;
            _next = (_next + 1) % PoolSize;
            return steal;
        }

        private static void EnsurePool()
        {
            if (_pool != null && _pool[0] != null) return;
            var root = new GameObject("[GameSfx]");
            Object.DontDestroyOnLoad(root);
            _pool = new AudioSource[PoolSize];
            _members = new AudioBusMember[PoolSize];
            _filters = new AudioLowPassFilter[PoolSize];
            for (int i = 0; i < PoolSize; i++)
            {
                var go = new GameObject("Voice" + i);
                go.transform.SetParent(root.transform, false);
                AudioSource s = go.AddComponent<AudioSource>();
                s.playOnAwake = false;
                _filters[i] = go.AddComponent<AudioLowPassFilter>();
                _filters[i].enabled = false;
                _pool[i] = s;
                _members[i] = GameAudio.Route(s, AudioBus.Sfx);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _pool = null;
            _members = null;
            _filters = null;
            _next = 0;
        }
    }
}
