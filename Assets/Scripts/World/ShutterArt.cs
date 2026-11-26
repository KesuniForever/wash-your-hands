using UnityEngine;

namespace WashYourHands.World
{
    /// <summary>
    /// Art for a rolling-shutter sheet (entity #17/#20). The sheet mesh is a child of the greybox
    /// box that <see cref="RollingDoor"/> scales in height, so it stretches with it; this keeps the
    /// galvanised slat texture at its real size (one tile = 4 slats) instead of stretching, and keeps
    /// the bottom bar on the sheet's bottom edge. Runs in the editor too, so the scene shows the look.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(Renderer))]
    public sealed class ShutterArt : MonoBehaviour
    {
        [SerializeField, Min(0.01f), Tooltip("Height of one texture tile in metres (4 slats of 8 cm).")]
        private float _tileHeight = 0.32f;

        [SerializeField, Tooltip("Shifts the dirt streaks sideways so neighbouring shutters differ.")]
        private float _uOffset;

        [SerializeField, Tooltip("Optional bottom rail kept on the sheet's bottom edge.")]
        private Transform _bottomBar;

        private Renderer _renderer;
        private MaterialPropertyBlock _block;
        private float _lastHeight = -1f;
        private static readonly int BaseMapSt = Shader.PropertyToID("_BaseMap_ST");

        private void OnEnable()
        {
            _renderer = GetComponent<Renderer>();
            _block ??= new MaterialPropertyBlock();
            _lastHeight = -1f;
            Sync();
        }

        private void LateUpdate()
        {
            Sync();
        }

        private void Sync()
        {
            if (_renderer == null)
            {
                return;
            }
            var bounds = _renderer.bounds;
            var height = bounds.size.y;
            if (!Mathf.Approximately(height, _lastHeight))
            {
                _lastHeight = height;
                _renderer.GetPropertyBlock(_block);
                // v = 0 at the bottom edge, so the slats travel with it as the shutter rolls down
                _block.SetVector(BaseMapSt, new Vector4(1f, Mathf.Max(0.01f, height / _tileHeight), _uOffset, 0f));
                _renderer.SetPropertyBlock(_block);
            }
            if (_bottomBar != null && Mathf.Abs(_bottomBar.position.y - bounds.min.y) > 0.0005f)
            {
                var p = _bottomBar.position;
                _bottomBar.position = new Vector3(p.x, bounds.min.y, p.z);
            }
        }
    }
}
