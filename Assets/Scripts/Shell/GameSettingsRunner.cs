using UnityEngine;

namespace WashYourHands.Shell
{
    /// <summary>Hidden persistent object that ticks <see cref="GameSettings"/> every frame (Update runs at timeScale 0).</summary>
    [AddComponentMenu("")]
    internal sealed class GameSettingsRunner : MonoBehaviour
    {
        private static GameSettingsRunner _instance;

        internal static void Ensure()
        {
            if (_instance != null) return;
            var go = new GameObject("[GameSettings]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameSettingsRunner>();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        private void Update() => GameSettings.Tick();
    }
}
