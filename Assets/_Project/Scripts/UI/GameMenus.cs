using SundownCounty.Cinematics;
using SundownCounty.Player;
using SundownCounty.SaveSystem;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace SundownCounty.UI
{
    public enum MenuState { Title, Playing, Paused, Settings }

    /// <summary>
    /// Title screen (New Game / Continue / Quit), pause menu (Resume / Save / Load / Settings / Quit to title) and settings
    /// (graphics quality, master volume, mouse sensitivity — saved in PlayerPrefs). Pauses time and gameplay input.
    /// </summary>
    public class GameMenus : MonoBehaviour
    {
        public GameObject titlePanel, pausePanel, settingsPanel;
        public Text settingsText, titleStatusText;
        public bool showTitleOnStart = true;

        public MenuState State { get; private set; } = MenuState.Playing;
        public static GameMenus Instance { get; private set; }
        MenuState settingsReturn = MenuState.Paused;

        void OnEnable() => Instance = this;
        void OnDisable() { if (Instance == this) Instance = null; }

        void Awake()
        {
            Wire(titlePanel, "NewGame", NewGame); Wire(titlePanel, "Continue", Continue); Wire(titlePanel, "Quit", Quit);
            Wire(pausePanel, "Resume", Resume); Wire(pausePanel, "Save", SaveGame); Wire(pausePanel, "Load", LoadGame);
            Wire(pausePanel, "Settings", () => OpenSettings(MenuState.Paused)); Wire(pausePanel, "QuitTitle", QuitToTitle);
            Wire(settingsPanel, "Quality", CycleQuality); Wire(settingsPanel, "VolDown", () => Volume(-0.1f)); Wire(settingsPanel, "VolUp", () => Volume(0.1f));
            Wire(settingsPanel, "SensDown", () => Sensitivity(-0.02f)); Wire(settingsPanel, "SensUp", () => Sensitivity(0.02f));
            Wire(settingsPanel, "Back", CloseSettings);
            ApplySavedSettings();
        }

        void Start()
        {
            bool skip = PlayerPrefs.GetInt("Sundown.SkipTitle", 0) == 1;   // automated tests start straight in-game
            PlayerPrefs.DeleteKey("Sundown.SkipTitle");
            if (showTitleOnStart && !skip) ShowTitle(); else SetState(MenuState.Playing);
        }

        static void Wire(GameObject panel, string button, UnityEngine.Events.UnityAction a)
        {
            if (!panel) return;
            var t = panel.transform.Find(button);
            var b = t ? t.GetComponent<Button>() : null;
            if (b) b.onClick.AddListener(a);
        }

        void SetState(MenuState s)
        {
            State = s;
            if (titlePanel) titlePanel.SetActive(s == MenuState.Title);
            if (pausePanel) pausePanel.SetActive(s == MenuState.Paused);
            if (settingsPanel) settingsPanel.SetActive(s == MenuState.Settings);
            bool playing = s == MenuState.Playing;
            Time.timeScale = playing ? 1f : 0f;
            AudioListener.pause = !playing;
            PlayerInputReader.InputEnabled = playing;
            Cursor.lockState = playing ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !playing;
            if (s == MenuState.Settings) RefreshSettings();
        }

        void ShowTitle()
        {
            if (titleStatusText) titleStatusText.text = SaveManager.Instance && SaveManager.Instance.HasSave ? "Save found — Continue where you left off." : "";
            var cont = titlePanel ? titlePanel.transform.Find("Continue") : null;
            if (cont) cont.GetComponent<Button>().interactable = SaveManager.Instance && SaveManager.Instance.HasSave;
            SetState(MenuState.Title);
        }

        void Update()
        {
            var kb = Keyboard.current;
            if (kb == null || !kb.escapeKey.wasPressedThisFrame) return;
            var cs = FindAnyObjectByType<CutsceneDirector>();
            var shop = FindAnyObjectByType<SundownCounty.Economy.GunShop>();
            if ((cs && cs.IsPlaying) || (shop && shop.IsOpen)) return;
            if (State == MenuState.Playing) SetState(MenuState.Paused);
            else if (State == MenuState.Paused) Resume();
            else if (State == MenuState.Settings) CloseSettings();
        }

        // ---------------------------------------------------------------- actions
        public void NewGame() => SetState(MenuState.Playing);
        public void Continue() { SetState(MenuState.Playing); SaveManager.Instance?.Load(); }
        public void Resume() => SetState(MenuState.Playing);
        public void SaveGame()
        {
            bool ok = SaveManager.Instance && SaveManager.Instance.Save();
            FindAnyObjectByType<HUDController>()?.Notify(ok ? "Game saved." : "Save failed!", 2.5f);
            Resume();
        }
        public void LoadGame()
        {
            Resume();
            bool ok = SaveManager.Instance && SaveManager.Instance.Load();
            FindAnyObjectByType<HUDController>()?.Notify(ok ? "Game loaded." : "No save found.", 2.5f);
        }
        public void QuitToTitle() => ShowTitle();
        public void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // ---------------------------------------------------------------- settings
        void OpenSettings(MenuState back) { settingsReturn = back; SetState(MenuState.Settings); }
        void CloseSettings() { PlayerPrefs.Save(); SetState(settingsReturn); }

        void CycleQuality()
        {
            int q = (QualitySettings.GetQualityLevel() + 1) % QualitySettings.names.Length;
            QualitySettings.SetQualityLevel(q, true);
            PlayerPrefs.SetInt("Sundown.Quality", q);
            RefreshSettings();
        }

        void Volume(float d)
        {
            AudioListener.volume = Mathf.Clamp01(Mathf.Round((AudioListener.volume + d) * 10f) / 10f);
            PlayerPrefs.SetFloat("Sundown.Volume", AudioListener.volume);
            RefreshSettings();
        }

        void Sensitivity(float d)
        {
            var input = FindAnyObjectByType<PlayerInputReader>();
            if (!input) return;
            input.mouseSensitivity = Mathf.Clamp(input.mouseSensitivity + d, 0.02f, 0.5f);
            PlayerPrefs.SetFloat("Sundown.Sensitivity", input.mouseSensitivity);
            RefreshSettings();
        }

        void ApplySavedSettings()
        {
            if (PlayerPrefs.HasKey("Sundown.Quality")) QualitySettings.SetQualityLevel(PlayerPrefs.GetInt("Sundown.Quality"), true);
            if (PlayerPrefs.HasKey("Sundown.Volume")) AudioListener.volume = PlayerPrefs.GetFloat("Sundown.Volume");
            var input = FindAnyObjectByType<PlayerInputReader>();
            if (input && PlayerPrefs.HasKey("Sundown.Sensitivity")) input.mouseSensitivity = PlayerPrefs.GetFloat("Sundown.Sensitivity");
        }

        void RefreshSettings()
        {
            if (!settingsText) return;
            var input = FindAnyObjectByType<PlayerInputReader>();
            settingsText.text = $"Graphics quality:  <b>{QualitySettings.names[QualitySettings.GetQualityLevel()]}</b>\n" +
                                $"Master volume:  <b>{Mathf.RoundToInt(AudioListener.volume * 100)}%</b>\n" +
                                $"Mouse sensitivity:  <b>{(input ? input.mouseSensitivity : 0):0.00}</b>";
        }
    }
}
