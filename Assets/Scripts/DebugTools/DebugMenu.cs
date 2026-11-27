#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using WashYourHands.Prototype;

namespace WashYourHands.DebugTools
{
    /// <summary>
    /// Khelda's testing menu (25 Nov 2026, design/quick-specs/debug-mode-2026-11-25.md): FPS and
    /// frame stats, jumps to every part and cutscene, cutscene tools (skip, restart, fast-forward,
    /// rewind, speed, pause, frame step), story state, free camera, teleport, HUD hide, screenshot.
    /// Exists only in the Editor and development builds: the whole file compiles out of a
    /// release build. It boots itself after the first scene loads, so no scene holds it, and
    /// survives scene reloads. Keys and values come from <see cref="DebugMenuSettings"/>
    /// (Resources/DebugMenuSettings); the backquote key opens it.
    /// </summary>
    public sealed class DebugMenu : MonoBehaviour
    {
        private enum StatsMode { Off, Compact, Full }
        private enum Tab { Jumps, Cutscene, Story, Tools }
        private enum Night1Start { FromTop, Intro, FirstTask }

        private static readonly string[] TabNames = { "Lompat", "Cutscene", "Cerita", "Alat" };
        private static readonly string[] LevelNames = { "rendah", "sedang", "tinggi", "tidak percaya lagi" };
        private const string StatsPref = "WashYourHands.Debug.Stats";
        private const float StatsRefreshSeconds = 0.25f;
        private const float ToastSeconds = 2.5f;

        /// <summary>The running menu (one per play session).</summary>
        public static DebugMenu Instance { get; private set; }

        private readonly DebugGameHooks _game = new DebugGameHooks();
        private readonly CutsceneTracker _tracker = new CutsceneTracker();
        private DebugMenuSettings _s;
        private FrameStats _frames;
        private DebugFreeCamera _freeCam;

        private bool _open;
        private bool _enteredUiMode;
        private Tab _tab;
        private Vector2 _scroll;
        private StatsMode _stats;
        private string _statsText = string.Empty;
        private float _statsRefreshAt;

        private float _speed = 1f;
        private bool _paused;
        private bool _stepping;
        private bool _pausedAudio;
        private Coroutine _busy;
        private string _busyLabel;

        private DebugScene _rewindScene;
        private float _rewindTo = -1f;  // seconds into _rewindScene to fast-forward to after a rewind's restart; < 0 = none
        private float _rewindUntil;     // real time a pending rewind gives up

        private bool _hideHud;
        private bool _autoQte;
        private float _nextAutoQte;
        private bool _muted;
        private int _frameCap;          // 0 = the project's default, otherwise a value of FrameRateCaps
        private int _defaultFrameRate;
        private int _defaultVSync;

        private string _toast;
        private float _toastUntil;
        private int _hiddenUntilFrame = -1;

        private ProfilerRecorder _drawCalls;
        private ProfilerRecorder _batches;
        private ProfilerRecorder _setPass;
        private ProfilerRecorder _triangles;

        private GUIStyle _panelStyle, _label, _small, _heading, _button, _buttonOn, _tabStyle, _toggle, _overlay, _toastStyle;
        private Texture2D _panelTexture;

        /// <summary>True while the menu is open.</summary>
        public bool IsOpen => _open;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("[Debug Menu]");
            DontDestroyOnLoad(go);
            go.AddComponent<DebugMenu>();
        }

        // ================================================================== lifecycle

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            _s = Resources.Load<DebugMenuSettings>(DebugMenuSettings.ResourcePath);
            if (_s == null) _s = ScriptableObject.CreateInstance<DebugMenuSettings>();
            _frames = new FrameStats(_s.StatsWindowSeconds);
            _stats = (StatsMode)Mathf.Clamp(PlayerPrefs.GetInt(StatsPref, (int)StatsMode.Compact), 0, 2);
            _defaultFrameRate = Application.targetFrameRate;
            _defaultVSync = QualitySettings.vSyncCount;

            var cameraObject = new GameObject("Debug Free Camera");
            cameraObject.transform.SetParent(transform, false);
            _freeCam = cameraObject.AddComponent<DebugFreeCamera>();
        }

        private void OnEnable()
        {
            SceneManager.sceneLoaded += OnSceneLoaded;
            _drawCalls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            _batches = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count");
            _setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            _triangles = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        }

        private void OnDisable()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            _drawCalls.Dispose();
            _batches.Dispose();
            _setPass.Dispose();
            _triangles.Dispose();
            if (_pausedAudio) AudioListener.pause = false;
            // Settings (front-end shell, 26 Nov): restore the player's master volume, not 1.
            WashYourHands.Shell.GameAudio.ApplyMaster();
            Time.timeScale = 1f;
            Application.targetFrameRate = _defaultFrameRate;
            QualitySettings.vSyncCount = _defaultVSync;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_panelTexture != null) Destroy(_panelTexture);
        }

        private void Start() => _game.Find();

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _game.Find();
            _frames.Clear();
            if (_freeCam.Active) _freeCam.End();
        }

        private void Update()
        {
            _frames.Add(Time.unscaledDeltaTime);
            HandleKeys();
            _tracker.Observe(_game.DetectScene(), Time.time);
            ResumeRewind();
            KeepTimeInSync();

            if (_game.Ui != null) _game.Ui.DebugHideHud = _hideHud;
            _freeCam.AcceptInput = !_open;
            if (_open) KeepCursorFree();
            AutoQte();

            if (_stats != StatsMode.Off && Time.unscaledTime >= _statsRefreshAt)
            {
                _statsRefreshAt = Time.unscaledTime + StatsRefreshSeconds;
                _statsText = StatsText(_stats == StatsMode.Full);
            }
        }

        // ================================================================== keys

        private void HandleKeys()
        {
            Keyboard k = Keyboard.current;
            if (k == null) return;
            if (Pressed(k, _s.MenuKey)) SetOpen(!_open);
            if (Pressed(k, _s.StatsKey)) SetStats(NextStats());
            if (Pressed(k, _s.FreeCameraKey)) ToggleFreeCamera();
            if (Pressed(k, _s.ScreenshotKey)) TakeScreenshot();
            if (Pressed(k, _s.PauseKey)) SetPaused(!_paused);
            if (Pressed(k, _s.StepKey)) StepFrame();
            if (Pressed(k, _s.SlowerKey)) SetSpeed(TimeScaleSteps.Slower(_speed, _s.TimeScales));
            if (Pressed(k, _s.FasterKey)) SetSpeed(TimeScaleSteps.Faster(_speed, _s.TimeScales));
            if (Pressed(k, _s.NormalSpeedKey)) SetSpeed(1f);
            if (Pressed(k, _s.SkipCutsceneKey)) SkipCutscene();
            if (Pressed(k, _s.RestartCutsceneKey)) RestartCutscene();
            if (Pressed(k, _s.SeekKey)) Seek(_s.SeekSeconds);
            if (Pressed(k, _s.RewindKey)) Rewind(_s.SeekSeconds);
        }

        private static bool Pressed(Keyboard k, Key key) => key != Key.None && k[key].wasPressedThisFrame;

        private StatsMode NextStats() => _stats == StatsMode.Compact ? StatsMode.Full : _stats == StatsMode.Full ? StatsMode.Off : StatsMode.Compact;

        // ================================================================== menu, stats, toast

        private void SetOpen(bool open)
        {
            if (_open == open) return;
            _open = open;
            var player = _game.Player;
            if (open)
            {
                _enteredUiMode = player != null && !player.InUiMode;
                if (_enteredUiMode) player.EnterUiMode();
                KeepCursorFree();
            }
            else
            {
                bool gamePanel = _game.Ui != null && (_game.Ui.PanelOpen || _game.Ui.DebugOverlayOpen);
                if (_enteredUiMode && player != null && player.InUiMode && !gamePanel) player.ExitUiMode();
                _enteredUiMode = false;
            }
        }

        private static void KeepCursorFree()
        {
            if (Cursor.lockState == CursorLockMode.None && Cursor.visible) return;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        private void SetStats(StatsMode mode)
        {
            _stats = mode;
            _statsRefreshAt = 0f;
            PlayerPrefs.SetInt(StatsPref, (int)mode);
        }

        private void Toast(string text)
        {
            _toast = text;
            _toastUntil = Time.unscaledTime + ToastSeconds;
        }

        // ================================================================== time

        private void SetSpeed(float speed)
        {
            _speed = Mathf.Clamp(speed, 0.01f, 100f);
            if (!_paused && _busy == null && !Frozen) Time.timeScale = _speed;
            Toast("Kecepatan " + _speed.ToString("0.##") + "×");
        }

        private void SetPaused(bool paused)
        {
            if (paused == _paused) return;
            if (paused) StopBusy();
            _paused = paused;
            if (paused)
            {
                Time.timeScale = 0f;
                if (!AudioListener.pause)
                {
                    AudioListener.pause = true;
                    _pausedAudio = true;
                }
            }
            else
            {
                Time.timeScale = _speed;
                if (_pausedAudio) AudioListener.pause = false;
                _pausedAudio = false;
            }

            Toast(paused ? "Pause (P lagi untuk lanjut, . = maju 1 frame)" : "Lanjut");
        }

        private void StepFrame()
        {
            if (!_paused) SetPaused(true);
            StartCoroutine(OneFrame());
        }

        private IEnumerator OneFrame()
        {
            _stepping = true;
            Time.timeScale = _speed;
            yield return null;
            if (_paused) Time.timeScale = 0f;
            _stepping = false;
        }

        /// <summary>True while the Esc log or menu froze the game itself.</summary>
        private bool Frozen => _game.Ui != null && _game.Ui.DebugOverlayOpen;

        /// <summary>Picks up a resume done by someone else (closing the Esc menu restores its own saved speed).</summary>
        private void KeepTimeInSync()
        {
            if (_paused && !_stepping && Time.timeScale > 0f && _busy == null && !Frozen)
            {
                _paused = false;
                if (_pausedAudio) AudioListener.pause = false;
                _pausedAudio = false;
            }
        }

        private void StartBusy(IEnumerator routine, string label)
        {
            StopBusy();
            if (_paused) SetPaused(false);
            _busyLabel = label;
            _busy = StartCoroutine(RunBusy(routine));
        }

        private IEnumerator RunBusy(IEnumerator routine)
        {
            yield return routine;
            _busy = null;
            _busyLabel = null;
            if (!Frozen) Time.timeScale = _paused ? 0f : _speed;
        }

        private void StopBusy()
        {
            if (_busy == null) return;
            StopCoroutine(_busy);
            _busy = null;
            _busyLabel = null;
            if (!Frozen) Time.timeScale = _paused ? 0f : _speed;
        }

        /// <summary>Runs the game at the fast-forward speed until <paramref name="done"/>, or for <paramref name="maxGameSeconds"/>.</summary>
        private IEnumerator FastForward(Func<bool> done, float maxGameSeconds)
        {
            float start = Time.time;
            float realStart = Time.unscaledTime;
            while (!done() && Time.time - start < maxGameSeconds && Time.unscaledTime - realStart < _s.FastForwardMaxRealSeconds)
            {
                if (!Frozen) Time.timeScale = _s.FastForwardScale;
                yield return null;
            }
        }

        // ================================================================== cutscenes

        private void SkipCutscene()
        {
            CancelRewind();
            DebugScene scene = _tracker.Running;
            if (_game.TrySkip(scene))
            {
                Toast("Skip: " + SceneName(scene == DebugScene.None ? _tracker.Current : scene));
                return;
            }

            if (scene == DebugScene.None)
            {
                Toast("Tidak ada cutscene yang jalan");
                return;
            }

            // No skip of its own (lines, the family, the owner): fast until it ends or the player must act.
            StartBusy(FastForward(() => _game.DetectScene() != scene || _game.PlayerMustAct, 600f), "Mempercepat " + SceneName(scene));
        }

        private void RestartCutscene()
        {
            DebugScene scene = _tracker.Current;
            if (scene == DebugScene.None)
            {
                Toast("Belum ada cutscene untuk diulang");
                return;
            }

            PlayScene(scene);
        }

        private void Seek(float seconds)
        {
            CancelRewind();
            StartBusy(FastForward(() => false, seconds), "Maju " + seconds.ToString("0") + " dtk");
        }

        /// <summary>
        /// Goes <paramref name="seconds"/> back in the current cutscene. Coroutine cutscenes cannot play
        /// backwards, so it restarts the scene (as Home does) and, once the scene runs again, fast-forwards
        /// to that many seconds before where it was. Presses in a row go further back.
        /// </summary>
        private void Rewind(float seconds)
        {
            DebugScene scene = _tracker.Current;
            if (scene == DebugScene.None)
            {
                Toast("Belum ada cutscene untuk dimundurkan");
                return;
            }

            // A press while the last rewind is still on its way counts from where that one lands.
            float elapsed = _rewindTo >= 0f && _rewindScene == scene ? _rewindTo : _tracker.Elapsed(Time.time);
            float target = CutsceneTracker.RewindTarget(elapsed, seconds);
            PlayScene(scene);
            if (target <= 0f)
            {
                Toast("Mundur ke awal: " + SceneName(scene));
                return;
            }

            _rewindScene = scene;
            _rewindTo = target;
            _rewindUntil = Time.unscaledTime + _s.FastForwardMaxRealSeconds;
            Toast("Mundur ke detik " + target.ToString("0") + ": " + SceneName(scene));
        }

        /// <summary>
        /// After a rewind's restart: once the scene runs again and the jump's own fast-forward is over,
        /// fast-forward to where the rewind lands (or until the scene ends or the player must act).
        /// </summary>
        private void ResumeRewind()
        {
            if (_rewindTo < 0f) return;
            if (Time.unscaledTime > _rewindUntil)
            {
                CancelRewind();
                return;
            }

            if (_busy != null || _tracker.Running != _rewindScene) return;
            DebugScene scene = _rewindScene;
            float target = _rewindTo;
            CancelRewind();
            StartBusy(FastForward(() => _tracker.Elapsed(Time.time) >= target || _game.DetectScene() != scene || _game.PlayerMustAct,
                                  target + 1f), "Mundur: maju cepat ke detik " + target.ToString("0"));
        }

        private void CancelRewind() => _rewindTo = -1f;

        /// <summary>Starts <paramref name="scene"/> from its beginning (a jump or a restart).</summary>
        private void PlayScene(DebugScene scene)
        {
            switch (scene)
            {
                case DebugScene.Intro: StartNight1(Night1Start.Intro); break;
                case DebugScene.Day2Cutscene: Jumped(PrepareJump() && _game.JumpDay2Cutscene(), scene); break;
                case DebugScene.Family: Jumped(PrepareJump() && _game.JumpLastNight(LastNightDirector.DebugStart.Family), scene); break;
                case DebugScene.OwnerVisit: OwnerArrives(false); break;
                case DebugScene.EndingConfront: OwnerArrives(true); break;
                case DebugScene.EndingCaught: Jumped(PrepareJump() && _game.JumpEnding(LastNightDirector.DebugEnding.Caught), scene); break;
                case DebugScene.EndingEscaped: Jumped(PrepareJump() && _game.JumpEnding(LastNightDirector.DebugEnding.Escaped), scene); break;
                case DebugScene.EndingConfessed: Jumped(PrepareJump() && _game.JumpEnding(LastNightDirector.DebugEnding.Confessed), scene); break;
            }
        }

        /// <summary>The owner's visit: the last night at the chain, his WhatsApp at once, his trip fast-forwarded.</summary>
        private void OwnerArrives(bool confront)
        {
            if (!PrepareJump() || _game.LastNight == null) { Jumped(false, DebugScene.None); return; }
            // He believes nothing at the limit, so he confronts her and calls the police.
            if (confront) _game.SetSuspicion(_game.LastNight.DebugSuspicionLimit, _s.DebugReasonKey);
            bool ok = _game.JumpLastNight(LastNightDirector.DebugStart.OwnerVisit);
            Jumped(ok, confront ? DebugScene.EndingConfront : DebugScene.OwnerVisit);
            if (ok) StartBusy(FastForward(() => _game.LastNight.Beat == SceneDetector.OwnerHereBeat, 120f), "Owner dalam perjalanan (dipercepat)");
        }

        private void StartNight1(Night1Start start)
        {
            if (!PrepareJump()) return;
            if (start == Night1Start.Intro) _tracker.Started(DebugScene.Intro, Time.time);
            StartBusy(Night1Flow(start), start == Night1Start.FirstTask ? "Malam 1: lewati pembuka" : "Muat ulang Malam 1");
            AfterJump();
        }

        private IEnumerator Night1Flow(Night1Start start)
        {
            yield return ReloadScene();
            if (start == Night1Start.FromTop) yield break;
            if (start == Night1Start.Intro)
            {
                // Fast through the disclaimer only; her first line (click on) and the intro play at normal speed.
                _tracker.Started(DebugScene.Intro, Time.time);
                yield return FastForward(() => _game.MonologueActive || (_game.Intro != null && _game.Intro.Running), 30f);
                yield break;
            }

            yield return FastForward(() =>
            {
                if (_game.Intro != null && _game.Intro.Running) _game.Intro.DebugSkip();
                if (_game.MonologueActive) _game.Ui.AdvanceMonologue();
                return _game.Night1 != null && _game.Night1.DebugBeat == SceneDetector.Night1FirstTaskBeat;
            }, 600f);
        }

        /// <summary>Reloads the active scene (as F5 does) and finds the new scene's game.</summary>
        private IEnumerator ReloadScene()
        {
            Scene scene = SceneManager.GetActiveScene();
            AsyncOperation load = scene.buildIndex >= 0 ? SceneManager.LoadSceneAsync(scene.buildIndex) : null;
#if UNITY_EDITOR
            if (load == null)
            {
                load = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                    scene.path, new LoadSceneParameters(LoadSceneMode.Single));
            }
#endif
            if (load == null) yield break;
            while (!load.isDone) yield return null;
            yield return null;   // the new scene's Start() calls
            _game.Find();
        }

        /// <summary>Clears what would get in a jump's way. False when the scene has no game to jump in.</summary>
        private bool PrepareJump()
        {
            CancelRewind();
            StopBusy();
            if (_paused) SetPaused(false);
            if (_freeCam.Active) _freeCam.End();
            if (_game.HasGame) return true;
            Toast("Scene ini tidak punya Night1Director: lompat tidak bisa");
            return false;
        }

        private void Jumped(bool ok, DebugScene scene)
        {
            if (!ok)
            {
                Toast("Tidak bisa lompat ke sana di scene ini");
                return;
            }

            if (scene != DebugScene.None) _tracker.Started(scene, Time.time);
            AfterJump();
        }

        private void AfterJump()
        {
            if (_s.CloseMenuAfterJump) SetOpen(false);
        }

        private static string SceneName(DebugScene scene)
        {
            switch (scene)
            {
                case DebugScene.Intro: return "Intro (Bauica datang, Kate pulang)";
                case DebugScene.Day2Cutscene: return "Siang 2: perempuan cari shift malam";
                case DebugScene.Family: return "Malam terakhir: keluarga datang (QTE)";
                case DebugScene.OwnerVisit: return "Malam terakhir: owner datang";
                case DebugScene.EndingCaught: return "Ending Terbongkar (pagi, polisi)";
                case DebugScene.EndingConfront: return "Ending Terbongkar (ketahuan owner malam itu)";
                case DebugScene.EndingEscaped: return "Ending Lolos (Kate disalahkan)";
                case DebugScene.EndingConfessed: return "Ending Mengaku";
                default: return "tidak ada";
            }
        }

        // ================================================================== tools

        private void ToggleFreeCamera()
        {
            if (_freeCam.Active)
            {
                _freeCam.End();
                Toast("Kamera bebas mati");
                return;
            }

            _freeCam.Begin(_s, _game.Player);
            Toast("Kamera bebas: WASD, Q/E turun/naik, Shift cepat, roda mouse = kecepatan");
        }

        private void TakeScreenshot()
        {
            string root = Application.isEditor ? Directory.GetParent(Application.dataPath).FullName : Application.persistentDataPath;
            string folder = Path.Combine(root, _s.ScreenshotFolder);
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "debug-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png");
            // The captured frame draws without the menu, the stats and the toast. Two frames, so it
            // holds whether this runs inside a frame (a key) or between two (a tool, the Editor).
            _hiddenUntilFrame = Time.frameCount + 1;
            ScreenCapture.CaptureScreenshot(path);
            Toast("Screenshot: " + path);
        }

        private void Teleport(DebugMenuSettings.TeleportSpot spot)
        {
            if (_game.Player == null) { Toast("Bauica tidak ada di scene ini"); return; }
            if (_freeCam.Active) _freeCam.End();
            _game.Player.PlaceAt(spot.Position, spot.Yaw);
            Toast("Bauica di: " + spot.Label);
        }

        private void SetFrameCap(int cap)
        {
            _frameCap = cap;
            if (cap <= 0)
            {
                Application.targetFrameRate = _defaultFrameRate;
                QualitySettings.vSyncCount = _defaultVSync;
            }
            else
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = cap;
            }
        }

        private void AutoQte()
        {
            if (!_autoQte || _game.Ui == null || !_game.Ui.QteRunning || Time.time < _nextAutoQte) return;
            Key key = _game.Ui.QteExpected;
            if (key == Key.None) return;
            _game.Ui.QteInput(key);
            _nextAutoQte = Time.time + _s.AutoQteKeySeconds;
        }

        private string StatsText(bool full)
        {
            string color = _frames.AverageFps >= _s.GoodFps ? "#5ee08a" : _frames.AverageFps >= _s.OkFps ? "#f2c94c" : "#ff6b6b";
            var sb = new StringBuilder();
            sb.Append("<color=").Append(color).Append("><b>FPS ").Append(_frames.AverageFps.ToString("0")).Append("</b></color>  ")
              .Append(_frames.AverageMs.ToString("0.0")).Append(" ms");
            if (_paused) sb.Append("  <color=#f2c94c>PAUSE</color>");
            else if (!Mathf.Approximately(Time.timeScale, 1f)) sb.Append("  <color=#14b8a6>").Append(Time.timeScale.ToString("0.##")).Append("×</color>");
            if (!full) return sb.ToString();

            sb.AppendLine();
            sb.Append("Frame terburuk ").Append(_frames.WorstMs.ToString("0.0")).Append(" ms · terbaik ").Append(_frames.BestMs.ToString("0.0"))
              .Append(" ms (").Append(_s.StatsWindowSeconds.ToString("0.##")).AppendLine(" dtk terakhir)");
            sb.Append("Draw calls ").Append(Recorded(_drawCalls)).Append(" · batches ").Append(Recorded(_batches))
              .Append(" · SetPass ").Append(Recorded(_setPass)).Append(" · segitiga ").Append(Recorded(_triangles)).AppendLine();
            sb.Append("Memori: dipakai ").Append(Mb(Profiler.GetTotalAllocatedMemoryLong())).Append(" · dicadangkan ")
              .Append(Mb(Profiler.GetTotalReservedMemoryLong())).Append(" · GC ").Append(Mb(GC.GetTotalMemory(false))).AppendLine();
            sb.Append("Layar ").Append(Screen.width).Append('×').Append(Screen.height).Append(" · kualitas ")
              .Append(QualitySettings.names[QualitySettings.GetQualityLevel()]).Append(" · vSync ").Append(QualitySettings.vSyncCount)
              .Append(" · target ").Append(Application.targetFrameRate).AppendLine();
            sb.Append("Scene ").Append(SceneManager.GetActiveScene().name).Append(" · kamera: ").Append(ShownCameraName()).AppendLine();
            DebugScene running = _tracker.Running;
            if (running != DebugScene.None)
                sb.Append("Cutscene: ").Append(SceneName(running)).Append(" · ").Append((Time.time - _tracker.StartedAt).ToString("0.0")).AppendLine(" dtk");
            sb.Append(_game.StoryLines());
            return sb.ToString();
        }

        private static string Recorded(ProfilerRecorder recorder) => recorder.Valid ? recorder.LastValue.ToString("N0") : "-";

        private static string Mb(long bytes) => (bytes / 1048576f).ToString("0") + " MB";

        private string ShownCameraName()
        {
            if (_freeCam.Active) return "bebas (debug)";
            Camera best = null;
            foreach (Camera c in Camera.allCameras)
            {
                if (c.targetTexture != null) continue;
                if (best == null || c.depth > best.depth) best = c;
            }

            return best != null ? best.name : "-";
        }

        private string ReportText()
        {
            var sb = new StringBuilder();
            sb.Append("[Wash Your Hands debug] ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"))
              .Append(" · Unity ").Append(Application.unityVersion).AppendLine();
            sb.AppendLine(StatsText(true).Replace("<b>", string.Empty).Replace("</b>", string.Empty)
                .Replace("</color>", string.Empty).Replace("<color=#5ee08a>", string.Empty).Replace("<color=#f2c94c>", string.Empty)
                .Replace("<color=#ff6b6b>", string.Empty).Replace("<color=#14b8a6>", string.Empty));
            return sb.ToString();
        }

        // ================================================================== drawing

        private void OnGUI()
        {
            if (Time.frameCount <= _hiddenUntilFrame) return;
            BuildStyles();
            GUI.depth = -1000;
            float w = Screen.width;

            if (Event.current.type == EventType.Repaint)
            {
                if (_stats != StatsMode.Off && !string.IsNullOrEmpty(_statsText))
                {
                    var content = new GUIContent(_statsText);
                    float width = _stats == StatsMode.Full ? Mathf.Min(520f, w - 20f) : 210f;
                    float height = _overlay.CalcHeight(content, width);
                    GUI.Box(new Rect(w - width - 4f, 2f, width, height), content, _overlay);
                }

                string top = _busyLabel != null ? ">> " + _busyLabel + "…" : null;
                if (Time.unscaledTime < _toastUntil && !string.IsNullOrEmpty(_toast)) top = top == null ? _toast : top + "\n" + _toast;
                if (top != null)
                {
                    var content = new GUIContent(top);
                    float width = Mathf.Min(640f, w - 40f);
                    GUI.Box(new Rect((w - width) * 0.5f, Screen.height - 150f, width, _toastStyle.CalcHeight(content, width)), content, _toastStyle);
                }
            }

            if (_open) DrawMenu();
        }

        private void DrawMenu()
        {
            var rect = new Rect(10f, 10f, Mathf.Min(480f, Screen.width - 20f), Mathf.Min(Screen.height - 20f, 780f));
            GUI.Box(rect, GUIContent.none, _panelStyle);
            GUILayout.BeginArea(new Rect(rect.x + 10f, rect.y + 8f, rect.width - 20f, rect.height - 16f));
            GUILayout.Label("<b>DEBUG</b>  <color=#9aa3ab>` tutup · F3 statistik · F4 kamera bebas · F9 screenshot</color>", _label);

            GUILayout.BeginHorizontal();
            for (int i = 0; i < TabNames.Length; i++)
            {
                if (GUILayout.Toggle(_tab == (Tab)i, TabNames[i], _tabStyle) && _tab != (Tab)i) _tab = (Tab)i;
            }
            GUILayout.EndHorizontal();

            string speed = _paused ? "PAUSE" : _speed.ToString("0.##") + "×";
            DebugScene running = _tracker.Running;
            GUILayout.Label("Kecepatan " + speed + " · Cutscene: " + SceneName(running) +
                            (running != DebugScene.None ? " (" + (Time.time - _tracker.StartedAt).ToString("0") + " dtk)" : string.Empty), _small);
            if (!_game.HasGame) GUILayout.Label("<color=#f2c94c>Scene ini tidak punya director game: hanya statistik dan alat yang jalan.</color>", _small);

            _scroll = GUILayout.BeginScrollView(_scroll);
            switch (_tab)
            {
                case Tab.Jumps: DrawJumps(); break;
                case Tab.Cutscene: DrawCutscene(); break;
                case Tab.Story: DrawStory(); break;
                default: DrawTools(); break;
            }
            GUILayout.EndScrollView();
            GUILayout.EndArea();

            // Clicks on the menu never reach the game's panels underneath (they close on an outside click).
            Event e = Event.current;
            if ((e.isMouse || e.type == EventType.ScrollWheel) && rect.Contains(e.mousePosition)) e.Use();
        }

        private void DrawJumps()
        {
            Section("Bagian game");
            if (Button("Malam 1 dari awal  (= F5)")) StartNight1(Night1Start.FromTop);
            if (Button("Malam 1, lewati pembuka → langsung tugas pertama")) StartNight1(Night1Start.FirstTask);
            if (Button("Siang 2  (= F6)")) Jumped(PrepareJump() && _game.JumpDay2(), DebugScene.None);
            if (Button("Malam 2  (= F7)")) Jumped(PrepareJump() && _game.JumpNight2(), DebugScene.None);
            if (Button("Malam terakhir  (= F8)")) Jumped(PrepareJump() && _game.JumpLastNight(), DebugScene.None);
            if (Button("Malam terakhir: rolling door sudah tutup (rantai)"))
                Jumped(PrepareJump() && _game.JumpLastNight(LastNightDirector.DebugStart.Chain), DebugScene.None);
            if (Button("Malam terakhir: siap tulis buku serah terima (semua langkah beres)"))
                Jumped(PrepareJump() && _game.JumpLastNight(LastNightDirector.DebugStart.Handover), DebugScene.None);

            Section("Cutscene");
            foreach (DebugScene scene in new[]
                     {
                         DebugScene.Intro, DebugScene.Day2Cutscene, DebugScene.Family, DebugScene.OwnerVisit,
                         DebugScene.EndingCaught, DebugScene.EndingConfront, DebugScene.EndingEscaped, DebugScene.EndingConfessed,
                     })
            {
                if (Button(SceneName(scene))) PlayScene(scene);
            }

            GUILayout.Label("Lompat menghentikan bagian yang sedang jalan, sama seperti F6/F7/F8. Status cerita (kecurigaan, dll.) " +
                            "tetap; atur di tab Cerita sebelum lompat.", _small);
        }

        private void DrawCutscene()
        {
            Section("Sekarang");
            GUILayout.Label("Jalan: " + SceneName(_tracker.Running), _label);
            GUILayout.Label("Untuk diulang: " + SceneName(_tracker.Current), _label);

            GUILayout.BeginHorizontal();
            if (Button("Skip  (End)")) SkipCutscene();
            if (Button("Ulang dari awal  (Home)")) RestartCutscene();
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (Button("Mundur " + _s.SeekSeconds.ToString("0") + " dtk  (PageUp)")) Rewind(_s.SeekSeconds);
            if (Button("Maju " + _s.SeekSeconds.ToString("0") + " dtk  (PageDown)")) Seek(_s.SeekSeconds);
            if (Button("Maju " + (_s.SeekSeconds * 3f).ToString("0") + " dtk")) Seek(_s.SeekSeconds * 3f);
            GUILayout.EndHorizontal();

            Section("Kecepatan  ( [ lebih lambat · ] lebih cepat · \\ normal )");
            GUILayout.BeginHorizontal();
            foreach (float step in _s.TimeScales)
            {
                bool on = !_paused && Mathf.Approximately(step, _speed);
                if (GUILayout.Button(step.ToString("0.##") + "×", on ? _buttonOn : _button)) SetSpeed(step);
            }
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(_paused ? "Lanjut  (P)" : "Pause  (P)", _paused ? _buttonOn : _button)) SetPaused(!_paused);
            if (Button("Maju 1 frame  (.)")) StepFrame();
            GUILayout.EndHorizontal();

            GUILayout.Label("Cutscene di game ini dibuat dengan kode (coroutine), bukan Timeline, jadi tidak bisa diputar mundur. " +
                            "Mundur = ulang dari awal lalu maju cepat ke " + _s.SeekSeconds.ToString("0") + " dtk sebelumnya; " +
                            "waktu menunggu klik ikut terhitung, jadi bisa meleset sedikit. Skip = sama dengan tahan klik kiri " +
                            "1 detik; untuk adegan yang tidak punya skip (keluarga, owner, dialog), Skip mempercepat sampai " +
                            "pemain harus bertindak.", _small);
        }

        private void DrawStory()
        {
            if (_game.Ledger == null)
            {
                GUILayout.Label("Tidak ada NightLedger di scene ini.", _label);
                return;
            }

            var ledger = _game.Ledger;
            Section("Kecurigaan owner");
            int level = _game.LastNight != null ? Mathf.Clamp(_game.LastNight.DebugLevel, 0, 3) : 0;
            GUILayout.BeginHorizontal();
            GUILayout.Label(ledger.OwnerSuspicion + "  → level " + level + " (" + LevelNames[level] + ")", _label, GUILayout.Width(250f));
            if (Button("−1")) _game.SetSuspicion(ledger.OwnerSuspicion - 1, _s.DebugReasonKey);
            if (Button("+1")) _game.SetSuspicion(ledger.OwnerSuspicion + 1, _s.DebugReasonKey);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            foreach (int preset in _s.SuspicionPresets)
            {
                if (GUILayout.Button(preset.ToString(), ledger.OwnerSuspicion == preset ? _buttonOn : _button)) _game.SetSuspicion(preset, _s.DebugReasonKey);
            }
            GUILayout.EndHorizontal();
            if (ledger.SuspicionReasons.Count > 0)
            {
                var reasons = new StringBuilder();
                foreach (string r in ledger.SuspicionReasons) reasons.Append("· ").Append(r).Append('\n');
                GUILayout.Label(reasons.ToString().TrimEnd(), _small);
            }

            Section("Jejak dari bagian sebelumnya");
            bool markup = GUILayout.Toggle(ledger.MarkupCharged, " Jual racikan 5× (Siang 2 komplain, Malam 2 ditanya)", _toggle);
            if (markup != ledger.MarkupCharged) _game.SetMarkup(markup);
            bool mismatch = GUILayout.Toggle(ledger.Stock.MismatchOpen, " Stok morfin selisih (dokumen tidak dipalsukan)", _toggle);
            if (mismatch != ledger.Stock.MismatchOpen) _game.SetMismatch(mismatch, _s.MismatchUnits);
            Counter("Noda bohong", ledger.LieStains, _game.AddLieStains);
            Counter("Rekaman CAM 01 (Bauica di tasnya)", ledger.Cam01Recordings, _game.AddCam01);
            GUILayout.Label("Jejak (trace): " + ledger.Traces.Count, _label);
            if (Button("Reset semua status cerita")) { _game.ResetStory(); Toast("Status cerita direset"); }

            Section("Malam terakhir (saat rantai berjalan)");
            bool chain = _game.LastNight != null && _game.LastNight.DebugInChain;
            GUI.enabled = chain;
            if (Button("Selesaikan semua langkah rantai")) { _game.LastNight.DebugFinishChain(); Toast("Langkah 2–4 beres, owner dianggap sudah pulang"); }
            if (Button("Panggil owner sekarang"))
            {
                if (_game.LastNight.DebugCallOwner())
                {
                    _tracker.Started(DebugScene.OwnerVisit, Time.time);
                    StartBusy(FastForward(() => _game.LastNight.Beat == SceneDetector.OwnerHereBeat, 120f), "Owner dalam perjalanan (dipercepat)");
                }
                else Toast("Owner sudah datang atau sedang di jalan");
            }
            GUI.enabled = true;
            if (!chain) GUILayout.Label("Aktif setelah rolling door ditutup di malam terakhir.", _small);
        }

        private void Counter(string label, int value, Action<int> add)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(label + ": " + value, _label, GUILayout.Width(300f));
            if (Button("−")) add(-1);
            if (Button("+")) add(1);
            GUILayout.EndHorizontal();
        }

        private void DrawTools()
        {
            Section("Statistik  (F3)");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Mati", _stats == StatsMode.Off ? _buttonOn : _button)) SetStats(StatsMode.Off);
            if (GUILayout.Button("FPS", _stats == StatsMode.Compact ? _buttonOn : _button)) SetStats(StatsMode.Compact);
            if (GUILayout.Button("Lengkap", _stats == StatsMode.Full ? _buttonOn : _button)) SetStats(StatsMode.Full);
            GUILayout.EndHorizontal();

            Section("Layar");
            _hideHud = GUILayout.Toggle(_hideHud, " Sembunyikan HUD & subtitle (screenshot bersih)", _toggle);
            if (Button("Screenshot  (F9)")) TakeScreenshot();
            bool camera = GUILayout.Toggle(_freeCam.Active, " Kamera bebas  (F4)", _toggle);
            if (camera != _freeCam.Active) ToggleFreeCamera();
            if (_freeCam.Active)
            {
                GUILayout.Label("Tutup menu untuk terbang. Kecepatan " + _freeCam.Speed.ToString("0.0") + " m/dtk.", _small);
                if (Button("Pindahkan Bauica ke bawah kamera"))
                {
                    if (_freeCam.PlacePlayerBelow()) Toast("Bauica dipindah"); else Toast("Tidak ada lantai di bawah kamera");
                }
            }

            Section("Teleport Bauica");
            foreach (DebugMenuSettings.TeleportSpot spot in _s.TeleportSpots)
            {
                if (Button(spot.Label)) Teleport(spot);
            }

            Section("Lain-lain");
            if (_game.Ui != null && _game.Ui.DebugLocalizer != null)
            {
                string language = _game.Ui.DebugLocalizer.Language;
                if (Button("Bahasa: " + language.ToUpperInvariant() + " → " + (language == "id" ? "EN" : "ID") + "  (= F12)"))
                    _game.Ui.DebugLocalizer.ToggleLanguage();
            }

            _autoQte = GUILayout.Toggle(_autoQte, " QTE selalu berhasil", _toggle);
            bool muted = GUILayout.Toggle(_muted, " Bisukan suara", _toggle);
            if (muted != _muted)
            {
                _muted = muted;
                // Settings (front-end shell, 26 Nov): unmuting restores the player's master volume, not 1.
                if (muted) AudioListener.volume = 0f;
                else WashYourHands.Shell.GameAudio.ApplyMaster();
            }

            GUILayout.BeginHorizontal();
            GUILayout.Label("Batas FPS:", _label, GUILayout.Width(90f));
            if (GUILayout.Button("Bawaan", _frameCap <= 0 ? _buttonOn : _button)) SetFrameCap(0);
            foreach (int cap in _s.FrameRateCaps)
            {
                if (GUILayout.Button(cap.ToString(), _frameCap == cap ? _buttonOn : _button)) SetFrameCap(cap);
            }
            GUILayout.EndHorizontal();

            if (Button("Salin info untuk laporan bug"))
            {
                GUIUtility.systemCopyBuffer = ReportText();
                Toast("Info disalin ke clipboard");
            }

            Section("Semua tombol");
            GUILayout.Label("` menu · F3 statistik · F4 kamera bebas · F9 screenshot · P pause · . maju 1 frame · [ ] lambat/cepat · " +
                            "\\ normal · Home ulang cutscene · End skip · PageDown maju 5 dtk · F5 ulang Malam 1 · F6 Siang 2 · " +
                            "F7 Malam 2 · F8 malam terakhir · F11 overlay cerita · F12 bahasa · Esc log & menu", _small);
        }

        private void Section(string title)
        {
            GUILayout.Space(6f);
            GUILayout.Label(title, _heading);
        }

        private bool Button(string label) => GUILayout.Button(label, _button);

        private void BuildStyles()
        {
            if (_label != null) return;
            _panelTexture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            _panelTexture.SetPixel(0, 0, new Color(0.067f, 0.075f, 0.082f, 0.94f));
            _panelTexture.Apply();

            _panelStyle = new GUIStyle(GUI.skin.box);
            _panelStyle.normal.background = _panelTexture;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true, richText = true };
            _label.normal.textColor = new Color(0.95f, 0.94f, 0.91f);
            _small = new GUIStyle(_label) { fontSize = 12 };
            _small.normal.textColor = new Color(0.66f, 0.7f, 0.73f);
            _heading = new GUIStyle(_label) { fontSize = 15, fontStyle = FontStyle.Bold };
            _heading.normal.textColor = new Color(0.08f, 0.72f, 0.65f);   // Path Teal
            _button = new GUIStyle(GUI.skin.button) { fontSize = 14, alignment = TextAnchor.MiddleLeft, wordWrap = true, padding = new RectOffset(10, 10, 6, 6) };
            _buttonOn = new GUIStyle(_button) { fontStyle = FontStyle.Bold };
            _buttonOn.normal.textColor = _buttonOn.hover.textColor = new Color(0.08f, 0.72f, 0.65f);
            _tabStyle = new GUIStyle(GUI.skin.button) { fontSize = 14, padding = new RectOffset(8, 8, 6, 6) };
            _tabStyle.onNormal.textColor = _tabStyle.onHover.textColor = new Color(0.08f, 0.72f, 0.65f);
            _toggle = new GUIStyle(GUI.skin.toggle) { fontSize = 14, wordWrap = true };
            _toggle.normal.textColor = _toggle.onNormal.textColor = _label.normal.textColor;
            _overlay = new GUIStyle(GUI.skin.box) { fontSize = 14, richText = true, wordWrap = true, alignment = TextAnchor.UpperLeft, padding = new RectOffset(8, 8, 4, 4) };
            _overlay.normal.background = _panelTexture;
            _overlay.normal.textColor = _label.normal.textColor;
            _toastStyle = new GUIStyle(_overlay) { alignment = TextAnchor.MiddleCenter, fontSize = 15 };

            foreach (GUIStyle s in new[] { _label, _small, _heading })
            {
                s.hover.textColor = s.normal.textColor;
            }
        }
    }
}
#endif
