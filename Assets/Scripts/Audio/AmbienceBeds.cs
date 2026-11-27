using UnityEngine;
using WashYourHands.Night;
using WashYourHands.Shell;
using WashYourHands.UI;
using WashYourHands.World;

namespace WashYourHands.Audio
{
    /// <summary>
    /// The shop's ambience beds (sfx-spec §2.8 amb_shop_tone, amb_street_night, amb_trace_layer;
    /// T6), spawned at runtime by <see cref="SoundPassHost"/> in scenes with a <see cref="RollingDoor"/>.
    /// A2: the street is low-passed and lowered by the shutters' height (open none, half 2.5 kHz
    /// -4 dB, closed 600 Hz -12 dB, log interpolation). A1: the trace layer grows with the ledger's
    /// trace count after the trace hum. D1: shop tone -6 dB and street -4 dB under cutscenes.
    /// Not yet: the Night 2 home and Day 2 presets (A5).
    /// </summary>
    [AddComponentMenu("")]
    public sealed class AmbienceBeds : MonoBehaviour
    {
        private RollingDoor _door;
        private NightLedger _ledger;
        private CutsceneAmbience _cutscene;
        private AudioBusMember _tone;
        private AudioBusMember _street;
        private AudioBusMember _trace;
        private AudioLowPassFilter _streetFilter;
        private AudioLowPassFilter _traceFilter;
        private float _duck;
        private int _traceCount = -1;
        private float _glideStart;
        private float _fromVolume;
        private float _toVolume;
        private float _fromHz = 300f;
        private float _toHz = 300f;
        private float _traceVolume;
        private float _traceHz = 300f;

        /// <summary>
        /// A2 for one shutter height: <paramref name="openFraction"/> 1 = open, 0 = closed;
        /// <paramref name="halfFraction"/> is where the half stop sits on that scale.
        /// </summary>
        public static void ShutterFilter(float openFraction, float halfFraction, AudioCatalog.AmbienceSettings a,
            out float cutoffHz, out float gainDb)
        {
            float half = Mathf.Clamp(halfFraction, 0.01f, 0.99f);
            float h = Mathf.Clamp01(openFraction);
            float fromHz, toHz, fromDb, toDb, t;
            if (h >= half)
            {
                t = (h - half) / (1f - half);
                fromHz = a.HalfCutoffHz;
                toHz = a.OpenCutoffHz;
                fromDb = a.HalfGainDb;
                toDb = 0f;
            }
            else
            {
                t = h / half;
                fromHz = a.ClosedCutoffHz;
                toHz = a.HalfCutoffHz;
                fromDb = a.ClosedGainDb;
                toDb = a.HalfGainDb;
            }

            cutoffHz = Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(10f, fromHz)), Mathf.Log(Mathf.Max(10f, toHz)), t));
            gainDb = Mathf.Lerp(fromDb, toDb, t);
        }

        private void Start()
        {
            _door = FindFirstObjectByType<RollingDoor>();
            _ledger = FindFirstObjectByType<NightLedger>();
            _cutscene = FindFirstObjectByType<CutsceneAmbience>();
            _tone = Bed("amb_shop_tone", false, out _);
            _street = Bed("amb_street_night", true, out _streetFilter);
            _trace = Bed("amb_trace_layer", true, out _traceFilter);
            Update();
        }

        private AudioBusMember Bed(string id, bool filtered, out AudioLowPassFilter filter)
        {
            filter = null;
            var go = new GameObject(id);
            go.transform.SetParent(transform, false);
            AudioBusMember m = GameSfx.CreateSource(id, go);
            if (m == null) return null;
            if (filtered)
            {
                filter = go.GetComponent<AudioLowPassFilter>();
                if (filter == null) filter = go.AddComponent<AudioLowPassFilter>();
                filter.cutoffFrequency = 22000f;
            }

            m.Source.loop = true;
            m.SetAuthoredVolume(0f);
            if (m.Source.clip != null) m.Source.Play();
            return m;
        }

        private void Update()
        {
            AudioCatalog c = AudioCatalog.Instance;
            if (c == null) return;
            AudioCatalog.AmbienceSettings a = c.Ambience;
            bool cutscene = _cutscene != null && _cutscene.InCutscene;
            _duck = Mathf.MoveTowards(_duck, cutscene ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, a.CutsceneFadeSeconds));
            float toneDuck = GameSfx.DbToLinear(_duck * a.CutsceneShopToneDb);

            if (_tone != null) _tone.SetAuthoredVolume(EntryVolume("amb_shop_tone") * toneDuck);
            if (_street != null)
            {
                float open = _door != null ? _door.OpenFraction : 1f;
                float half = _door != null ? _door.HalfFraction : 0.5f;
                ShutterFilter(open, half, a, out float cutoff, out float gainDb);
                if (_streetFilter != null) _streetFilter.cutoffFrequency = cutoff;
                _street.SetAuthoredVolume(EntryVolume("amb_street_night") * GameSfx.DbToLinear(gainDb + _duck * a.CutsceneStreetDb));
            }

            UpdateTrace(a, toneDuck);
        }

        private void UpdateTrace(AudioCatalog.AmbienceSettings a, float duck)
        {
            if (_trace == null) return;
            int n = _ledger != null ? _ledger.Traces.Count : 0;
            if (n != _traceCount)
            {
                // A1: the change waits for the trace hum, then glides; the first (restored) count applies at once.
                bool first = _traceCount < 0;
                _traceCount = n;
                int k = Mathf.Min(n, Mathf.Max(1, a.TraceMaxCount));
                AudioCatalog.Entry e = GameSfx.Find("amb_trace_layer");
                _fromVolume = _traceVolume;
                _fromHz = _traceHz;
                _toVolume = k <= 0 ? 0f : GameSfx.DbToLinear((e != null ? e.VolumeDb : -24f) + a.TraceStepDb * (k - 1));
                _toHz = a.TraceBaseCutoffHz + a.TraceStepCutoffHz * Mathf.Max(0, k - 1);
                _glideStart = first ? float.NegativeInfinity : Time.time + a.TraceDelaySeconds;
            }

            float t = Mathf.Clamp01((Time.time - _glideStart) / Mathf.Max(0.01f, a.TraceGlideSeconds));
            _traceVolume = Mathf.Lerp(_fromVolume, _toVolume, t);
            _traceHz = Mathf.Lerp(_fromHz, _toHz, t);
            if (_traceFilter != null) _traceFilter.cutoffFrequency = Mathf.Max(10f, _traceHz);
            _trace.SetAuthoredVolume(_traceVolume * duck);
        }

        private static float EntryVolume(string id)
        {
            AudioCatalog.Entry e = GameSfx.Find(id);
            return e != null ? e.Volume : 0f;
        }
    }
}
