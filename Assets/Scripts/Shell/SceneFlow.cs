using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using WashYourHands.UI;

namespace WashYourHands.Shell
{
    /// <summary>
    /// Moves the player between the front end and a run (UX spec design/ux/main-menu-settings.md,
    /// §3.1 and §4): a black fade of 200 ms, then the scene load, with "Loading…" only when the
    /// load takes longer than 1 s. Every scene change of the shell goes through here, so a new
    /// run always starts from a clean scene load (there is no save system).
    /// </summary>
    public static class SceneFlow
    {
        /// <summary>Scene that holds the boot warning, main menu, settings and credits.</summary>
        public const string MenuScene = "MainMenu";

        /// <summary>Scene that holds the whole game (disclaimer, intro, nights, endings).</summary>
        public const string GameScene = "Greybox_Apotek";

        private const float FadeSeconds = 0.2f;
        private const float LoadingAfterSeconds = 1f;

        /// <summary>True from the moment a change starts until the new scene is loaded. Hosts ignore input meanwhile.</summary>
        public static bool IsTransitioning { get; private set; }

        /// <summary>True once the boot warning was acknowledged in this launch (it shows once per launch).</summary>
        public static bool BootAcknowledged { get; set; }

        /// <summary>True when the menu was reached from a run (pause → Main menu), so it skips the boot warning.</summary>
        public static bool ReturnedFromRun { get; private set; }

        /// <summary>Play: fade to black and load the game scene.</summary>
        public static void StartRun() => Go(GameScene, fromRun: false);

        /// <summary>Restart from Night 1: reload the game scene, skipping the menu.</summary>
        public static void RestartRun() => Go(GameScene, fromRun: true);

        /// <summary>Main menu (confirmed in pause): the run is discarded and the menu scene loads.</summary>
        public static void ReturnToMenu() => Go(MenuScene, fromRun: true);

        /// <summary>Quit the game. Stops Play mode in the editor; does nothing on WebGL.</summary>
        public static void Quit()
        {
#if UNITY_EDITOR
            UnfreezeWorld();
            UnityEditor.EditorApplication.isPlaying = false;
#elif !UNITY_WEBGL
            Application.Quit();
#endif
        }

        /// <summary>True when the menu scene is in the build, so the game can offer "Main menu".</summary>
        public static bool MenuSceneInBuild => SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/" + MenuScene + ".unity") >= 0;

        private static void Go(string scene, bool fromRun)
        {
            if (IsTransitioning) return;
            IsTransitioning = true;
            ReturnedFromRun = fromRun && scene == MenuScene;
            SceneFlowRunner.Ensure().StartCoroutine(Run(scene));
        }

        private static IEnumerator Run(string scene)
        {
            SceneFlowRunner runner = SceneFlowRunner.Ensure();
            float start = Time.unscaledTime;
            while (Time.unscaledTime - start < FadeSeconds)
            {
                runner.Black = Mathf.Clamp01((Time.unscaledTime - start) / FadeSeconds);
                yield return null;
            }

            runner.Black = 1f;
            // A run left paused must not carry its frozen time or muted audio into the next scene.
            UnfreezeWorld();
            float loadStart = Time.unscaledTime;
            AsyncOperation op = SceneManager.LoadSceneAsync(scene);
            while (op != null && !op.isDone)
            {
                runner.ShowLoading = Time.unscaledTime - loadStart > LoadingAfterSeconds;
                yield return null;
            }

            runner.ShowLoading = false;
            runner.Black = 0f;
            IsTransitioning = false;
        }

        private static void UnfreezeWorld()
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            IsTransitioning = false;
            BootAcknowledged = false;
            ReturnedFromRun = false;
        }
    }

    /// <summary>Persistent object that runs <see cref="SceneFlow"/>'s coroutine and draws its black fade above every other IMGUI layer.</summary>
    [AddComponentMenu("")]
    internal sealed class SceneFlowRunner : MonoBehaviour
    {
        private static SceneFlowRunner _instance;
        private GUIStyle _loadingStyle;

        /// <summary>Opacity of the black cover, 0–1.</summary>
        internal float Black;

        /// <summary>Show the static "Loading…" line.</summary>
        internal bool ShowLoading;

        internal static SceneFlowRunner Ensure()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("[SceneFlow]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SceneFlowRunner>();
            return _instance;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => _instance = null;

        private void OnGUI()
        {
            if (Black <= 0f) return;
            GUI.depth = -10000;
            GUI.color = UiColor.Fix(new Color(0f, 0f, 0f, Black));
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (!ShowLoading) return;
            float scale = Screen.height / 1080f;
            _loadingStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.LowerRight };
            _loadingStyle.font = ShellGui.Theme.Font;
            _loadingStyle.fontSize = Mathf.RoundToInt(28f * scale);
            _loadingStyle.normal.textColor = UiColor.Fix(new Color(0.639f, 0.631f, 0.616f));
            float pad = 96f * scale;
            GUI.Label(new Rect(0f, 0f, Screen.width - pad, Screen.height - 54f * scale), ShellText.Get("boot.loading"), _loadingStyle);
        }
    }
}
