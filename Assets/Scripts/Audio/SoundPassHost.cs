using UnityEngine;
using UnityEngine.SceneManagement;
using WashYourHands.World;

namespace WashYourHands.Audio
{
    /// <summary>
    /// Hidden runtime host of the sound pass (sfx-spec §6 T1, T3, T6): routes every scene
    /// AudioSource to its bus when a scene loads (and every few seconds, for sources made later),
    /// spawns <see cref="AmbienceBeds"/> in shop scenes (the ones with a <see cref="RollingDoor"/>),
    /// and drives <see cref="DialogueVoice"/>. No scene edits: it boots itself.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class SoundPassHost : MonoBehaviour
    {
        private const float RescanSeconds = 2f;

        private static SoundPassHost _instance;
        private float _nextScan;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (_instance != null) return;
            var go = new GameObject("[SoundPass]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SoundPassHost>();
        }

        private void Awake()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (_instance == this) _instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (mode == LoadSceneMode.Single) DialogueVoice.Clear();
            GameSfx.RouteUnrouted();
            _nextScan = Time.unscaledTime + 0.5f;
            if (!scene.IsValid() || FindFirstObjectByType<RollingDoor>() == null || FindFirstObjectByType<AmbienceBeds>() != null) return;
            var beds = new GameObject("[AmbienceBeds]");
            SceneManager.MoveGameObjectToScene(beds, scene);
            beds.AddComponent<AmbienceBeds>();
        }

        private void Update()
        {
            DialogueVoice.Tick();
            if (Time.unscaledTime < _nextScan) return;
            _nextScan = Time.unscaledTime + RescanSeconds;
            GameSfx.RouteUnrouted();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;
    }
}
