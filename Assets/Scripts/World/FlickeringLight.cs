using UnityEngine;
using WashYourHands.Shell;

namespace WashYourHands.World
{
    /// <summary>
    /// A tired light that stays on most of the time and now and then stutters for a moment
    /// (the storeroom light, lighting option A). The flicker is short and mild; the concept
    /// document already lists a flashing-effects content warning.
    /// </summary>
    public sealed class FlickeringLight : MonoBehaviour
    {
        [SerializeField] private Light _light;
        [SerializeField, Tooltip("Optional emissive tube or bulb that dims with the light.")]
        private Renderer _emitter;
        [SerializeField, Tooltip("Seconds of steady light between stutters (random in range).")]
        private Vector2 _steadySeconds = new Vector2(5f, 14f);
        [SerializeField, Tooltip("Length of one stutter, seconds (random in range).")]
        private Vector2 _stutterSeconds = new Vector2(0.25f, 0.9f);
        [SerializeField, Min(0.02f), Tooltip("Seconds between on/off changes during a stutter.")]
        private float _stepSeconds = 0.07f;
        [SerializeField, Range(0f, 1f), Tooltip("Brightness during the off part of a stutter.")]
        private float _dimFactor = 0.15f;

        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        private float _baseIntensity;
        private Color _baseEmission;
        private MaterialPropertyBlock _block;
        private float _timer;
        private float _stepTimer;
        private bool _stuttering;

        private void Awake()
        {
            if (_light != null)
            {
                _baseIntensity = _light.intensity;
            }

            if (_emitter != null)
            {
                _block = new MaterialPropertyBlock();
                _baseEmission = _emitter.sharedMaterial.GetColor(EmissionColorId);
            }

            _timer = Random.Range(_steadySeconds.x, _steadySeconds.y);
        }

        private void Update()
        {
            // Settings (front-end shell, 26 Nov): Reduce VHS and flashing holds the light steady (a
            // stutter steps every 0.07 s, about 14 Hz, over the 3 Hz flash limit).
            if (GameSettings.ReduceFlashing)
            {
                if (_stuttering) { _stuttering = false; SetBrightness(1f); }
                return;
            }

            _timer -= Time.deltaTime;

            if (!_stuttering)
            {
                if (_timer <= 0f)
                {
                    _stuttering = true;
                    _timer = Random.Range(_stutterSeconds.x, _stutterSeconds.y);
                    _stepTimer = 0f;
                }

                return;
            }

            _stepTimer -= Time.deltaTime;
            if (_stepTimer <= 0f)
            {
                _stepTimer = _stepSeconds;
                SetBrightness(Random.value < 0.5f ? _dimFactor : 1f);
            }

            if (_timer <= 0f)
            {
                _stuttering = false;
                SetBrightness(1f);
                _timer = Random.Range(_steadySeconds.x, _steadySeconds.y);
            }
        }

        private void SetBrightness(float factor)
        {
            if (_light != null)
            {
                _light.intensity = _baseIntensity * factor;
            }

            if (_emitter != null)
            {
                _block.SetColor(EmissionColorId, _baseEmission * factor);
                _emitter.SetPropertyBlock(_block);
            }
        }
    }
}
