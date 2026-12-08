using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using DG.Tweening;
using FishNet;
using EdenFarm.Audio;
using SiloSystem.UI;

namespace EdenFarm.UI
{
    /// <summary>
    /// Controller UI pop-up pengaturan volume audio (Master, BGM, SFX, Mute) + tombol keluar kontekstual per scene.
    /// Mengikuti pola Always-Active Controller & Editor-First UI:
    /// - Menggunakan Prefab AudioSettingsCanvas yang terlihat & mudah diedit di Unity Editor Hierarchy.
    /// - Komponen ini menempel pada root Canvas yang selalu aktif, sementara hanya child modal (panelRoot) yang di-toggle SetActive(true/false).
    /// - Di Gameplay.unity: menampilkan tombol Exit to Lobby, mendukung toggle Escape, dan mengunci pergerakan pemain lokal saat terbuka.
    /// - Di Lobby.unity: menampilkan tombol Exit Game dan mendukung toggle Escape.
    /// - Di MainMenu.unity: hanya kontrol audio (dibuka lewat Setting_Button).
    /// </summary>
    [DisallowMultipleComponent]
    public class AudioSettingsUI : MonoBehaviour
    {
        public static AudioSettingsUI Instance { get; private set; }

        [Header("Referensi Panel Modal")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private RectTransform cardRect;

        [Header("Tombol Pembuka (MainMenu Setting_Button / HUD Gear Button)")]
        [SerializeField] private Button settingButton;

        [Header("Kontrol Slider Volume")]
        [SerializeField] private Slider masterSlider;
        [SerializeField] private TextMeshProUGUI masterValueText;

        [SerializeField] private Slider bgmSlider;
        [SerializeField] private TextMeshProUGUI bgmValueText;

        [SerializeField] private Slider sfxSlider;
        [SerializeField] private TextMeshProUGUI sfxValueText;

        [Header("Tombol Aksi & Navigasi Keluar")]
        [SerializeField] private Button muteButton;
        [SerializeField] private TextMeshProUGUI muteButtonText;
        [SerializeField] private Image muteButtonImage;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button headerCloseButton;
        [SerializeField] private Button exitLobbyButton;
        [SerializeField] private Button exitGameButton;

        [Header("Konfigurasi Per-Scene")]
        [SerializeField] private bool showExitLobbyButton = false;
        [SerializeField] private bool showExitGameButton = false;
        [SerializeField] private bool enableEscapeToggle = false;
        [SerializeField] private bool lockPlayerMovementWhileOpen = false;
        [SerializeField] private string lobbySceneName = "Lobby";

        private Tween _popTween;
        private bool _isExiting;
        private PlayerController _lockedPlayerController;

        public bool IsOpen => panelRoot != null && panelRoot.activeSelf;

        private static readonly Color MuteOffBtnColor = new Color(0.28f, 0.25f, 0.22f, 1f);
        private static readonly Color MuteOnBtnColor = new Color(0.66f, 0.24f, 0.22f, 1f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;

            RegisterControlCallbacks();
            ApplyContextualButtonVisibility();

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
            else
            {
                Debug.LogWarning("[AudioSettingsUI] panelRoot belum di-assign di Inspector!", this);
            }
        }

        private void Start()
        {
            SyncUIFromAudioManager();
        }

        private void Update()
        {
            if (!Input.GetKeyDown(KeyCode.Escape)) return;

            if (IsOpen)
            {
                CloseUI();
                return;
            }

            if (enableEscapeToggle)
            {
                // Jangan buka jika modal lain (mis. SiloUI) sedang terbuka dan menangani Escape
                if (SiloUI.Instance != null && SiloUI.Instance.IsOpen) return;

                OpenUI();
            }
        }

        private void OnDestroy()
        {
            _popTween?.Kill();
            UnlockPlayerMovementIfNeeded();
            UnregisterControlCallbacks();

            if (Instance == this)
            {
                Instance = null;
            }
        }

        #region Public API (Inspector / Button / Code)

        public void OpenUI()
        {
            if (panelRoot == null) return;

            ApplyContextualButtonVisibility();
            SyncUIFromAudioManager();
            panelRoot.SetActive(true);
            LockLocalPlayerMovementIfNeeded();

            if (cardRect != null)
            {
                _popTween?.Kill();
                cardRect.localScale = new Vector3(0.9f, 0.9f, 1f);
                _popTween = cardRect.DOScale(Vector3.one, 0.18f).SetEase(Ease.OutBack).SetUpdate(true);
            }
        }

        public void CloseUI()
        {
            if (panelRoot == null) return;

            if (panelRoot.activeSelf)
            {
                AudioManager.Instance?.PlayUIClick();
            }

            _popTween?.Kill();
            panelRoot.SetActive(false);
            UnlockPlayerMovementIfNeeded();
        }

        public void ToggleUI()
        {
            if (IsOpen)
            {
                CloseUI();
            }
            else
            {
                OpenUI();
            }
        }

        #endregion

        #region AudioManager Sync & Control Handlers

        private void ApplyContextualButtonVisibility()
        {
            if (exitLobbyButton != null)
            {
                exitLobbyButton.gameObject.SetActive(showExitLobbyButton);
            }

            if (exitGameButton != null)
            {
                exitGameButton.gameObject.SetActive(showExitGameButton);
            }
        }

        private void RegisterControlCallbacks()
        {
            if (settingButton == null)
            {
                Button[] allButtons = FindObjectsOfType<Button>(true);
                for (int i = 0; i < allButtons.Length; i++)
                {
                    Button b = allButtons[i];
                    if (b == null) continue;
                    string n = b.gameObject.name;
                    if (n.Equals("Setting_Button", StringComparison.OrdinalIgnoreCase) ||
                        n.Equals("Settings_Button", StringComparison.OrdinalIgnoreCase) ||
                        n.Equals("SettingsTriggerButton", StringComparison.OrdinalIgnoreCase))
                    {
                        settingButton = b;
                        break;
                    }
                }
            }

            if (settingButton != null && !HasPersistentAudioSettingsListener(settingButton))
            {
                settingButton.onClick.RemoveListener(OpenUI);
                settingButton.onClick.AddListener(OpenUI);
            }

            if (masterSlider != null)
            {
                masterSlider.onValueChanged.RemoveListener(HandleMasterSliderChanged);
                masterSlider.onValueChanged.AddListener(HandleMasterSliderChanged);
            }

            if (bgmSlider != null)
            {
                bgmSlider.onValueChanged.RemoveListener(HandleBgmSliderChanged);
                bgmSlider.onValueChanged.AddListener(HandleBgmSliderChanged);
            }

            if (sfxSlider != null)
            {
                sfxSlider.onValueChanged.RemoveListener(HandleSfxSliderChanged);
                sfxSlider.onValueChanged.AddListener(HandleSfxSliderChanged);
            }

            if (muteButton != null)
            {
                muteButton.onClick.RemoveListener(HandleMuteClicked);
                muteButton.onClick.AddListener(HandleMuteClicked);
            }

            if (closeButton != null)
            {
                closeButton.onClick.RemoveListener(CloseUI);
                closeButton.onClick.AddListener(CloseUI);
            }

            if (headerCloseButton != null)
            {
                headerCloseButton.onClick.RemoveListener(CloseUI);
                headerCloseButton.onClick.AddListener(CloseUI);
            }

            if (exitLobbyButton != null)
            {
                exitLobbyButton.onClick.RemoveListener(HandleExitLobbyClicked);
                exitLobbyButton.onClick.AddListener(HandleExitLobbyClicked);
            }

            if (exitGameButton != null)
            {
                exitGameButton.onClick.RemoveListener(HandleExitGameClicked);
                exitGameButton.onClick.AddListener(HandleExitGameClicked);
            }
        }

        private void UnregisterControlCallbacks()
        {
            if (settingButton != null) settingButton.onClick.RemoveListener(OpenUI);
            if (masterSlider != null) masterSlider.onValueChanged.RemoveListener(HandleMasterSliderChanged);
            if (bgmSlider != null) bgmSlider.onValueChanged.RemoveListener(HandleBgmSliderChanged);
            if (sfxSlider != null) sfxSlider.onValueChanged.RemoveListener(HandleSfxSliderChanged);
            if (muteButton != null) muteButton.onClick.RemoveListener(HandleMuteClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(CloseUI);
            if (headerCloseButton != null) headerCloseButton.onClick.RemoveListener(CloseUI);
            if (exitLobbyButton != null) exitLobbyButton.onClick.RemoveListener(HandleExitLobbyClicked);
            if (exitGameButton != null) exitGameButton.onClick.RemoveListener(HandleExitGameClicked);
        }

        private static bool HasPersistentAudioSettingsListener(Button button)
        {
            int count = button.onClick.GetPersistentEventCount();
            for (int i = 0; i < count; i++)
            {
                if (button.onClick.GetPersistentTarget(i) is AudioSettingsUI)
                {
                    return true;
                }
            }
            return false;
        }

        private void SyncUIFromAudioManager()
        {
            AudioManager audio = AudioManager.Instance;
            float master = audio != null ? audio.MasterVolume : 1f;
            float bgm = audio != null ? audio.BGMVolume : 0.5f;
            float sfx = audio != null ? audio.SFXVolume : 0.8f;
            bool muted = audio != null && audio.IsMuted;

            if (masterSlider != null) masterSlider.SetValueWithoutNotify(master);
            if (bgmSlider != null) bgmSlider.SetValueWithoutNotify(bgm);
            if (sfxSlider != null) sfxSlider.SetValueWithoutNotify(sfx);

            UpdatePercentageText(masterValueText, master);
            UpdatePercentageText(bgmValueText, bgm);
            UpdatePercentageText(sfxValueText, sfx);
            UpdateMuteVisual(muted);
        }

        private void HandleMasterSliderChanged(float value)
        {
            AudioManager.Instance?.SetMasterVolume(value);
            UpdatePercentageText(masterValueText, value);
        }

        private void HandleBgmSliderChanged(float value)
        {
            AudioManager.Instance?.SetBGMVolume(value);
            UpdatePercentageText(bgmValueText, value);
        }

        private void HandleSfxSliderChanged(float value)
        {
            AudioManager.Instance?.SetSFXVolume(value);
            UpdatePercentageText(sfxValueText, value);
        }

        private void HandleMuteClicked()
        {
            AudioManager audio = AudioManager.Instance;
            if (audio == null) return;

            audio.ToggleMute();
            UpdateMuteVisual(audio.IsMuted);
            if (!audio.IsMuted)
            {
                audio.PlayUIClick();
            }
        }

        private async void HandleExitLobbyClicked()
        {
            if (_isExiting) return;
            _isExiting = true;

            if (exitLobbyButton != null)
            {
                exitLobbyButton.interactable = false;
            }

            AudioManager.Instance?.PlayUIClick();
            UnlockPlayerMovementIfNeeded();

            try
            {
                if (lobby.Instance != null)
                {
                    await lobby.Instance.LeaveLobby();
                }

                if (InstanceFinder.NetworkManager != null)
                {
                    if (InstanceFinder.IsServerStarted)
                    {
                        InstanceFinder.ServerManager.StopConnection(true);
                    }
                    else if (InstanceFinder.IsClientStarted)
                    {
                        InstanceFinder.ClientManager.StopConnection();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AudioSettingsUI] Peringatan saat keluar ke Lobby: {ex.Message}");
            }
            finally
            {
                string targetLobby = string.IsNullOrEmpty(lobbySceneName) ? "Lobby" : lobbySceneName;
                if (!SceneManager.GetActiveScene().name.Equals(targetLobby, StringComparison.OrdinalIgnoreCase))
                {
                    SceneManager.LoadScene(targetLobby);
                }
                _isExiting = false;
            }
        }

        private async void HandleExitGameClicked()
        {
            if (_isExiting) return;
            _isExiting = true;

            if (exitGameButton != null)
            {
                exitGameButton.interactable = false;
            }

            AudioManager.Instance?.PlayUIClick();

            try
            {
                if (lobby.Instance != null)
                {
                    await lobby.Instance.LeaveLobby();
                }

                if (InstanceFinder.NetworkManager != null)
                {
                    if (InstanceFinder.IsServerStarted)
                    {
                        InstanceFinder.ServerManager.StopConnection(true);
                    }
                    else if (InstanceFinder.IsClientStarted)
                    {
                        InstanceFinder.ClientManager.StopConnection();
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[AudioSettingsUI] Peringatan saat keluar game: {ex.Message}");
            }

            Debug.Log("[AudioSettingsUI] Keluar dari game.");
            Application.Quit();

#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private void LockLocalPlayerMovementIfNeeded()
        {
            if (!lockPlayerMovementWhileOpen) return;

            PlayerController[] controllers = FindObjectsOfType<PlayerController>();
            for (int i = 0; i < controllers.Length; i++)
            {
                if (controllers[i] != null && controllers[i].IsOwner)
                {
                    _lockedPlayerController = controllers[i];
                    _lockedPlayerController.SetMovementLocked(true);
                    break;
                }
            }
        }

        private void UnlockPlayerMovementIfNeeded()
        {
            if (_lockedPlayerController != null)
            {
                _lockedPlayerController.SetMovementLocked(false);
                _lockedPlayerController = null;
            }
        }

        private static void UpdatePercentageText(TextMeshProUGUI label, float normalizedValue)
        {
            if (label != null)
            {
                label.text = $"{Mathf.RoundToInt(Mathf.Clamp01(normalizedValue) * 100f)}%";
            }
        }

        private void UpdateMuteVisual(bool isMuted)
        {
            if (muteButtonText != null)
            {
                muteButtonText.text = isMuted ? "Unmute Audio" : "Mute All";
            }

            if (muteButtonImage != null)
            {
                muteButtonImage.color = isMuted ? MuteOnBtnColor : MuteOffBtnColor;
            }
        }

        #endregion
    }
}
