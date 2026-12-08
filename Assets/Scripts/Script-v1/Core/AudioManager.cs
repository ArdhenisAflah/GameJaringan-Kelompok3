using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace EdenFarm.Audio
{
    public enum SfxType : byte
    {
        UIHover = 0,
        UIClick = 1,
        OpenSilo = 2,
        TakeSeed = 3,
        Interact = 4,
        Plant = 5,
        Hoe = 6,
        Scythe = 7,
        Step = 8,
        Water = 9
    }

    /// <summary>
    /// Pengelola audio persisten lintas-scene (Singleton + DontDestroyOnLoad).
    /// Mendukung:
    /// 1. BGM persisten & seamless dengan equal-power crossfade antar scene.
    /// 2. UI SFX (Hover & Click) otomatis via EventSystem maupun panggilan manual / UISfxTrigger.
    /// 3. Gameplay & Interaksi SFX (Open Silo, Take Seed, Interact, Plant, Hoe, Scythe, Step, Water)
    ///    dengan audio spasial 2D berbasis jarak XY dan pooled AudioSource.
    /// </summary>
    [DisallowMultipleComponent]
    public class AudioManager : MonoBehaviour
    {
        [Serializable]
        public class SceneBgmMapping
        {
            [Tooltip("Nama scene target (tidak case-sensitive, mis. MainMenu, Auth, Lobby, Gameplay).")]
            public string sceneName;

            [Tooltip("Klip BGM yang diputar saat memasuki scene ini.")]
            public AudioClip bgmClip;

            [Tooltip("Jika true, BGM akan di-fade out hingga berhenti saat memasuki scene ini.")]
            public bool stopBgmOnEnter = false;
        }

        public static AudioManager Instance { get; private set; }

        private const string ResourcesPrefabPath = "AudioManager";
        private const string MenuBgmAssetPath = "Assets/Asset/Audio Eden Farm/BGM/sonatina_letsadventure_4IslandScenery.mp3";
        private const string GameplayBgmAssetPath = "Assets/Asset/Audio Eden Farm/BGM/sonatina_letsadventure_6Flying.mp3";
        private const string AlternateBgmAssetPath = "Assets/Asset/Audio Eden Farm/BGM/sonatina_letsadventure_9MechanicalDancer.mp3";

        private const string UiHoverSfxAssetPath = "Assets/Asset/Audio Eden Farm/Hover.mp3";
        private const string UiClickSfxAssetPath = "Assets/Asset/Audio Eden Farm/Klik.mp3";
        private const string InteractSfxAssetPath = "Assets/Asset/Audio Eden Farm/Interect.mp3";
        private const string PlantSfxAssetPath = "Assets/Asset/Audio Eden Farm/Menanam.mp3";
        private const string HoeSfxAssetPath = "Assets/Asset/Audio Eden Farm/Mencangkul.mp3";
        private const string WaterSfxAssetPath = "Assets/Asset/Audio Eden Farm/Menyiram.mp3";
        private const string ScytheSfxAssetPath = "Assets/Asset/Audio Eden Farm/Sabit.mp3";
        private const string StepSfxAssetPath = "Assets/Asset/Audio Eden Farm/Step.mp3";

        [Header("Pengaturan Volume Master")]
        [Range(0f, 1f)]
        [SerializeField] private float masterVolume = 1.0f;

        [Range(0f, 1f)]
        [SerializeField] private float bgmVolume = 0.5f;

        [Range(0f, 1f)]
        [SerializeField] private float sfxVolume = 0.8f;

        [Range(0f, 1f)]
        [SerializeField] private float uiSfxVolume = 0.75f;

        [SerializeField] private bool isMuted = false;

        private const string PrefKeyMasterVolume = "EdenFarm_Audio_MasterVolume";
        private const string PrefKeyBgmVolume = "EdenFarm_Audio_BgmVolume";
        private const string PrefKeySfxVolume = "EdenFarm_Audio_SfxVolume";
        private const string PrefKeyMuted = "EdenFarm_Audio_Muted";

        [Header("Durasi Transisi BGM (Detik)")]
        [Tooltip("Durasi fade-in saat BGM pertama kali mulai diputar.")]
        [SerializeField] private float fadeInDuration = 1.2f;

        [Tooltip("Durasi crossfade halus saat berganti dari satu BGM ke BGM lainnya.")]
        [SerializeField] private float crossfadeDuration = 1.5f;

        [Tooltip("Durasi fade-out saat BGM dihentikan.")]
        [SerializeField] private float fadeOutDuration = 1.0f;

        [Header("Klip BGM Default (Audio Eden Farm)")]
        [Tooltip("BGM untuk Main Menu, Auth, dan Lobby (Island Scenery).")]
        [SerializeField] private AudioClip menuBgmClip;

        [Tooltip("BGM untuk Gameplay (Flying).")]
        [SerializeField] private AudioClip gameplayBgmClip;

        [Tooltip("BGM tambahan opsional (Mechanical Dancer).")]
        [SerializeField] private AudioClip alternateBgmClip;

        [Header("Pemetaan BGM per Scene")]
        [Tooltip("Jika true, scene yang tidak terdaftar di daftar tetap melanjutkan BGM sebelumnya tanpa terputus.")]
        [SerializeField] private bool keepCurrentBgmIfUnmapped = true;

        [Tooltip("Putar BGM secara otomatis saat scene aktif pertama kali dimuat.")]
        [SerializeField] private bool playOnStart = true;

        [SerializeField] private List<SceneBgmMapping> sceneBgmMappings = new List<SceneBgmMapping>();

        [Header("Klip SFX UI")]
        [SerializeField] private AudioClip uiHoverSfxClip;
        [SerializeField] private AudioClip uiClickSfxClip;

        [Header("Klip SFX Gameplay & Interaksi")]
        [SerializeField] private AudioClip openSiloSfxClip;
        [SerializeField] private AudioClip takeSeedSfxClip;
        [SerializeField] private AudioClip interactSfxClip;
        [SerializeField] private AudioClip plantSfxClip;
        [SerializeField] private AudioClip hoeSfxClip;
        [SerializeField] private AudioClip scytheSfxClip;
        [SerializeField] private AudioClip stepSfxClip;
        [SerializeField] private AudioClip waterSfxClip;

        [Header("Pengaturan SFX Pool & Spatial 2D")]
        [Tooltip("Deteksi otomatis hover dan klik pada elemen UI interaktif via EventSystem.")]
        [SerializeField] private bool autoDetectUiSfx = true;

        [Tooltip("Jumlah AudioSource awal di pool untuk memutar SFX bersamaan.")]
        [SerializeField] private int initialSfxPoolSize = 12;

        [Tooltip("Batas maksimal AudioSource SFX aktif bersamaan.")]
        [SerializeField] private int maxSfxPoolSize = 24;

        [Tooltip("Jarak XY minimum sebelum suara aksi dunia mulai melemah.")]
        [SerializeField] private float minHearingDistance = 2.5f;

        [Tooltip("Jarak XY maksimum di mana suara aksi pemain lain masih terdengar.")]
        [SerializeField] private float maxHearingDistance = 16f;

        [Tooltip("Jarak horizontal XY untuk efek stereo panning kiri/kanan penuh.")]
        [SerializeField] private float stereoPanSpread = 10f;

        [Tooltip("Rentang variasi pitch acak untuk SFX aksi dunia (mis. step, hoe, scythe) agar terdengar natural.")]
        [SerializeField] private Vector2 worldSfxPitchRange = new Vector2(0.95f, 1.05f);

        private AudioSource _bgmSourceA;
        private AudioSource _bgmSourceB;
        private AudioSource _activeSource;
        private AudioSource _inactiveSource;
        private Coroutine _fadeCoroutine;
        private AudioClip _targetClip;
        private bool _isInitialized;

        private readonly List<AudioSource> _sfxPool = new List<AudioSource>();
        private Transform _sfxPoolRoot;
        private readonly Dictionary<int, AudioSource> _loopingWorldSfxSources = new Dictionary<int, AudioSource>();
        private Transform _loopingSfxRoot;
        private AudioListener _cachedAudioListener;

        // UI auto-detect state
        private readonly List<RaycastResult> _uiRaycastResults = new List<RaycastResult>();
        private PointerEventData _pointerEventData;
        private GameObject _lastHoveredUiObject;
        private GameObject _lastSelectedUiObject;
        private Vector3 _lastMousePosition;
        private int _lastHoverPlayedFrame = -1;
        private int _lastClickPlayedFrame = -1;
        private float _lastHoverPlayedTime = -10f;

        public AudioClip CurrentClip => _activeSource != null ? _activeSource.clip : null;
        public bool IsPlaying => _activeSource != null && _activeSource.isPlaying;
        public float MasterVolume => masterVolume;
        public float BGMVolume => bgmVolume;
        public float SFXVolume => sfxVolume;
        public float UISfxVolume => uiSfxVolume;
        public bool IsMuted => isMuted;
        public AudioClip MenuBgmClip => menuBgmClip;
        public AudioClip GameplayBgmClip => gameplayBgmClip;
        public AudioClip AlternateBgmClip => alternateBgmClip;

        public event Action<AudioClip> OnBgmChanged;
        public event Action<float> OnMasterVolumeChanged;
        public event Action<float> OnBgmVolumeChanged;
        public event Action<float> OnSfxVolumeChanged;
        public event Action<SfxType, Vector3?> OnSfxPlayed;

        #region Auto-Bootstrap & Singleton Lifecycle

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void BootstrapOnLoad()
        {
            if (Instance != null) return;

            AudioManager existing = FindObjectOfType<AudioManager>();
            if (existing != null)
            {
                existing.InitializeSingletonIfNeeded();
                return;
            }

            AudioManager prefab = Resources.Load<AudioManager>(ResourcesPrefabPath);
            if (prefab != null)
            {
                Instantiate(prefab);
                return;
            }

            GameObject audioObj = new GameObject("AudioManager");
            audioObj.AddComponent<AudioManager>();
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            InitializeSingletonIfNeeded();
        }

        private void InitializeSingletonIfNeeded()
        {
            if (_isInitialized && Instance == this) return;

            Instance = this;
            if (transform.parent != null)
            {
                transform.SetParent(null);
            }
            DontDestroyOnLoad(gameObject);

            LoadSavedAudioSettings();
            SetupAudioSources();
            SetupSfxPool();
            ResolveDefaultClipsIfNeeded();
            EnsureDefaultSceneMappings();

            SceneManager.sceneLoaded -= HandleSceneLoaded;
            SceneManager.sceneLoaded += HandleSceneLoaded;

            _isInitialized = true;
        }

        private void Start()
        {
            if (Instance != this) return;

            if (playOnStart && !IsPlaying && _fadeCoroutine == null)
            {
                PlayBGMForScene(SceneManager.GetActiveScene().name, fadeInDuration);
            }
        }

        private void Update()
        {
            if (Instance != this || !_isInitialized) return;

            if (autoDetectUiSfx)
            {
                MonitorUiSfxEvents();
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                SceneManager.sceneLoaded -= HandleSceneLoaded;
                Instance = null;
            }
        }

        private void OnValidate()
        {
            masterVolume = Mathf.Clamp01(masterVolume);
            bgmVolume = Mathf.Clamp01(bgmVolume);
            sfxVolume = Mathf.Clamp01(sfxVolume);
            uiSfxVolume = Mathf.Clamp01(uiSfxVolume);
            fadeInDuration = Mathf.Max(0f, fadeInDuration);
            crossfadeDuration = Mathf.Max(0f, crossfadeDuration);
            fadeOutDuration = Mathf.Max(0f, fadeOutDuration);
            minHearingDistance = Mathf.Max(0f, minHearingDistance);
            maxHearingDistance = Mathf.Max(minHearingDistance + 0.1f, maxHearingDistance);
            stereoPanSpread = Mathf.Max(0.1f, stereoPanSpread);
            initialSfxPoolSize = Mathf.Max(1, initialSfxPoolSize);
            maxSfxPoolSize = Mathf.Max(initialSfxPoolSize, maxSfxPoolSize);

            ResolveDefaultClipsIfNeeded();
            EnsureDefaultSceneMappings();

            if (Application.isPlaying && _isInitialized && _fadeCoroutine == null && _activeSource != null && _activeSource.isPlaying)
            {
                _activeSource.volume = GetEffectiveTargetVolume();
            }
        }

        private void Reset()
        {
            ResolveDefaultClipsIfNeeded();
            sceneBgmMappings.Clear();
            EnsureDefaultSceneMappings();
        }

        #endregion

        #region Setup & Default Mappings

        private void SetupAudioSources()
        {
            if (_bgmSourceA == null)
            {
                _bgmSourceA = CreateBgmChannel("BGM_Channel_A");
            }
            if (_bgmSourceB == null)
            {
                _bgmSourceB = CreateBgmChannel("BGM_Channel_B");
            }

            if (_activeSource == null)
            {
                _activeSource = _bgmSourceA;
                _inactiveSource = _bgmSourceB;
            }
        }

        private AudioSource CreateBgmChannel(string channelName)
        {
            Transform existingChild = transform.Find(channelName);
            GameObject channelObj = existingChild != null ? existingChild.gameObject : new GameObject(channelName);
            if (existingChild == null)
            {
                channelObj.transform.SetParent(transform, false);
            }

            AudioSource source = channelObj.GetComponent<AudioSource>();
            if (source == null)
            {
                source = channelObj.AddComponent<AudioSource>();
            }

            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f; // 2D penuh agar tidak terpengaruh posisi kamera/pemain
            source.priority = 0;      // Prioritas tertinggi agar tidak tergeser SFX
            source.volume = 0f;
            return source;
        }

        private void SetupSfxPool()
        {
            if (_sfxPoolRoot == null)
            {
                Transform existingRoot = transform.Find("SFX_Pool");
                if (existingRoot != null)
                {
                    _sfxPoolRoot = existingRoot;
                }
                else
                {
                    GameObject poolObj = new GameObject("SFX_Pool");
                    poolObj.transform.SetParent(transform, false);
                    _sfxPoolRoot = poolObj.transform;
                }
            }

            _sfxPool.Clear();
            for (int i = 0; i < _sfxPoolRoot.childCount; i++)
            {
                AudioSource existing = _sfxPoolRoot.GetChild(i).GetComponent<AudioSource>();
                if (existing != null)
                {
                    ConfigureSfxSource(existing);
                    _sfxPool.Add(existing);
                }
            }

            while (_sfxPool.Count < initialSfxPoolSize)
            {
                _sfxPool.Add(CreatePooledSfxSource(_sfxPool.Count));
            }
        }

        private AudioSource CreatePooledSfxSource(int index)
        {
            GameObject go = new GameObject($"SFX_Voice_{index}");
            go.transform.SetParent(_sfxPoolRoot, false);
            AudioSource source = go.AddComponent<AudioSource>();
            ConfigureSfxSource(source);
            return source;
        }

        private static void ConfigureSfxSource(AudioSource source)
        {
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f; // Menggunakan kalkulasi atenuasi & panning 2D XY manual
            source.priority = 128;
            source.volume = 1f;
            source.panStereo = 0f;
            source.pitch = 1f;
        }

        private void ResolveDefaultClipsIfNeeded()
        {
#if UNITY_EDITOR
            if (menuBgmClip == null)
            {
                menuBgmClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(MenuBgmAssetPath);
            }
            if (gameplayBgmClip == null)
            {
                gameplayBgmClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(GameplayBgmAssetPath);
            }
            if (alternateBgmClip == null)
            {
                alternateBgmClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(AlternateBgmAssetPath);
            }

            if (uiHoverSfxClip == null)
            {
                uiHoverSfxClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(UiHoverSfxAssetPath);
            }
            if (uiClickSfxClip == null)
            {
                uiClickSfxClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(UiClickSfxAssetPath);
            }
            if (interactSfxClip == null)
            {
                interactSfxClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(InteractSfxAssetPath);
            }
            if (openSiloSfxClip == null)
            {
                openSiloSfxClip = interactSfxClip;
            }
            if (takeSeedSfxClip == null)
            {
                takeSeedSfxClip = interactSfxClip;
            }
            if (plantSfxClip == null)
            {
                plantSfxClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(PlantSfxAssetPath);
            }
            if (hoeSfxClip == null)
            {
                hoeSfxClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(HoeSfxAssetPath);
            }
            if (waterSfxClip == null)
            {
                waterSfxClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(WaterSfxAssetPath);
            }
            if (scytheSfxClip == null)
            {
                scytheSfxClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(ScytheSfxAssetPath);
            }
            if (stepSfxClip == null)
            {
                stepSfxClip = UnityEditor.AssetDatabase.LoadAssetAtPath<AudioClip>(StepSfxAssetPath);
            }
#endif
        }

        private void EnsureDefaultSceneMappings()
        {
            if (sceneBgmMappings == null)
            {
                sceneBgmMappings = new List<SceneBgmMapping>();
            }

            if (sceneBgmMappings.Count == 0)
            {
                sceneBgmMappings.Add(new SceneBgmMapping { sceneName = "MainMenu", bgmClip = menuBgmClip });
                sceneBgmMappings.Add(new SceneBgmMapping { sceneName = "Auth", bgmClip = menuBgmClip });
                sceneBgmMappings.Add(new SceneBgmMapping { sceneName = "Lobby", bgmClip = menuBgmClip });
                sceneBgmMappings.Add(new SceneBgmMapping { sceneName = "Gameplay", bgmClip = gameplayBgmClip });
                sceneBgmMappings.Add(new SceneBgmMapping { sceneName = "GameplayBackup", bgmClip = gameplayBgmClip });
                return;
            }

            // Sinkronkan klip default jika entri ada namun klipnya masih kosong
            for (int i = 0; i < sceneBgmMappings.Count; i++)
            {
                SceneBgmMapping entry = sceneBgmMappings[i];
                if (entry == null || entry.stopBgmOnEnter || entry.bgmClip != null) continue;

                if (IsSceneMatch(entry.sceneName, "MainMenu") ||
                    IsSceneMatch(entry.sceneName, "Auth") ||
                    IsSceneMatch(entry.sceneName, "Lobby"))
                {
                    entry.bgmClip = menuBgmClip;
                }
                else if (IsSceneMatch(entry.sceneName, "Gameplay") ||
                         IsSceneMatch(entry.sceneName, "GameplayBackup"))
                {
                    entry.bgmClip = gameplayBgmClip;
                }
            }
        }

        #endregion

        #region Scene Transition Handling

        private void HandleSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (Instance != this) return;
            if (mode == LoadSceneMode.Additive) return;

            _cachedAudioListener = null;
            _lastHoveredUiObject = null;
            _lastSelectedUiObject = null;
            DisableAllLoopingWorldSFX();

            PlayBGMForScene(scene.name);
        }

        /// <summary>
        /// Memutar atau melakukan crossfade ke BGM yang terdaftar untuk nama scene tertentu.
        /// Jika scene memakai klip BGM yang sama dengan yang sedang diputar, musik berlanjut seamless tanpa restart.
        /// </summary>
        public void PlayBGMForScene(string sceneName, float? overrideFadeDuration = null)
        {
            if (TryGetMappingForScene(sceneName, out SceneBgmMapping mapping))
            {
                if (mapping.stopBgmOnEnter)
                {
                    StopBGM(overrideFadeDuration ?? fadeOutDuration);
                    return;
                }

                if (mapping.bgmClip != null)
                {
                    PlayBGM(mapping.bgmClip, overrideFadeDuration);
                    return;
                }
            }

            if (!keepCurrentBgmIfUnmapped)
            {
                StopBGM(overrideFadeDuration ?? fadeOutDuration);
            }
        }

        private bool TryGetMappingForScene(string sceneName, out SceneBgmMapping result)
        {
            if (!string.IsNullOrEmpty(sceneName) && sceneBgmMappings != null)
            {
                for (int i = 0; i < sceneBgmMappings.Count; i++)
                {
                    SceneBgmMapping entry = sceneBgmMappings[i];
                    if (entry != null && IsSceneMatch(entry.sceneName, sceneName))
                    {
                        result = entry;
                        return true;
                    }
                }
            }

            result = null;
            return false;
        }

        private static bool IsSceneMatch(string a, string b)
        {
            return string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        #endregion

        #region Public BGM Playback & Volume API

        /// <summary>
        /// Memutar klip BGM secara seamless.
        /// - Jika klip yang sama sudah sedang diputar (dan forceRestart=false), musik diteruskan tanpa terpotong.
        /// - Jika belum ada BGM aktif, klip diputar dengan smooth fade-in.
        /// - Jika ada BGM lain yang sedang aktif, dilakukan equal-power crossfade yang halus.
        /// </summary>
        public void PlayBGM(AudioClip clip, float? customFadeDuration = null, bool forceRestart = false)
        {
            if (clip == null) return;

            InitializeSingletonIfNeeded();

            // Jika lagu yang sama sudah sedang aktif atau menjadi target crossfade, jangan potong/restart
            if (!forceRestart && _targetClip == clip && _activeSource != null && _activeSource.isPlaying)
            {
                if (_fadeCoroutine == null && !Mathf.Approximately(_activeSource.volume, GetEffectiveTargetVolume()))
                {
                    _fadeCoroutine = StartCoroutine(FadeActiveVolumeRoutine(fadeInDuration));
                }
                return;
            }

            _targetClip = clip;

            // Jika sedang memudar dari lagu sebelumnya dan ternyata kembali ke lagu yang masih berputar di channel cadangan
            if (!forceRestart && _inactiveSource != null && _inactiveSource.isPlaying && _inactiveSource.clip == clip)
            {
                SwapActiveChannels();
                float resumeDuration = customFadeDuration ?? crossfadeDuration;
                RestartFadeCoroutine(CrossfadeChannelsRoutine(_activeSource, _inactiveSource, resumeDuration));
                OnBgmChanged?.Invoke(clip);
                return;
            }

            bool hasPlayingSource = _activeSource != null && _activeSource.isPlaying && _activeSource.clip != null;
            if (!hasPlayingSource)
            {
                float inDuration = customFadeDuration ?? fadeInDuration;
                StartSingleChannelWithFadeIn(_activeSource, clip, inDuration);
            }
            else
            {
                float xfDuration = customFadeDuration ?? crossfadeDuration;
                PrepareChannelForPlay(_inactiveSource, clip, 0f);
                SwapActiveChannels();
                RestartFadeCoroutine(CrossfadeChannelsRoutine(_activeSource, _inactiveSource, xfDuration));
            }

            OnBgmChanged?.Invoke(clip);
        }

        /// <summary>
        /// Menghentikan BGM dengan smooth fade-out.
        /// </summary>
        public void StopBGM(float? customFadeOutDuration = null)
        {
            _targetClip = null;
            float duration = customFadeOutDuration ?? fadeOutDuration;

            if (_activeSource == null && _inactiveSource == null) return;

            RestartFadeCoroutine(FadeOutAndStopAllRoutine(duration));
            OnBgmChanged?.Invoke(null);
        }

        public void PauseBGM()
        {
            if (_activeSource != null && _activeSource.isPlaying) _activeSource.Pause();
            if (_inactiveSource != null && _inactiveSource.isPlaying) _inactiveSource.Pause();
        }

        public void ResumeBGM()
        {
            if (_activeSource != null && _activeSource.clip != null) _activeSource.UnPause();
            if (_inactiveSource != null && _inactiveSource.clip != null) _inactiveSource.UnPause();
        }

        /// <summary>
        /// Mengatur volume master keseluruhan (0.0 - 1.0) yang menskalakan BGM, SFX, dan UI SFX.
        /// </summary>
        public void SetMasterVolume(float volume)
        {
            masterVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefKeyMasterVolume, masterVolume);
            PlayerPrefs.Save();
            ApplyImmediateVolumeIfNotFading();
            OnMasterVolumeChanged?.Invoke(isMuted ? 0f : masterVolume);
            OnBgmVolumeChanged?.Invoke(GetEffectiveTargetVolume());
            OnSfxVolumeChanged?.Invoke(isMuted ? 0f : sfxVolume * masterVolume);
        }

        /// <summary>
        /// Mengatur volume master BGM (0.0 - 1.0) secara langsung tanpa memotong lagu.
        /// </summary>
        public void SetBGMVolume(float volume)
        {
            bgmVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefKeyBgmVolume, bgmVolume);
            PlayerPrefs.Save();
            ApplyImmediateVolumeIfNotFading();
            OnBgmVolumeChanged?.Invoke(GetEffectiveTargetVolume());
        }

        /// <summary>
        /// Mengatur volume master SFX gameplay (0.0 - 1.0).
        /// </summary>
        public void SetSFXVolume(float volume)
        {
            sfxVolume = Mathf.Clamp01(volume);
            PlayerPrefs.SetFloat(PrefKeySfxVolume, sfxVolume);
            PlayerPrefs.Save();
            OnSfxVolumeChanged?.Invoke(isMuted ? 0f : sfxVolume * masterVolume);
        }

        /// <summary>
        /// Mengatur volume khusus SFX UI (0.0 - 1.0).
        /// </summary>
        public void SetUISfxVolume(float volume)
        {
            uiSfxVolume = Mathf.Clamp01(volume);
        }

        public void SetMuted(bool muted)
        {
            isMuted = muted;
            PlayerPrefs.SetInt(PrefKeyMuted, isMuted ? 1 : 0);
            PlayerPrefs.Save();
            if (isMuted)
            {
                DisableAllLoopingWorldSFX();
            }
            ApplyImmediateVolumeIfNotFading();
            OnMasterVolumeChanged?.Invoke(isMuted ? 0f : masterVolume);
            OnBgmVolumeChanged?.Invoke(GetEffectiveTargetVolume());
            OnSfxVolumeChanged?.Invoke(isMuted ? 0f : sfxVolume * masterVolume);
        }

        private void LoadSavedAudioSettings()
        {
            if (PlayerPrefs.HasKey(PrefKeyMasterVolume))
                masterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyMasterVolume, masterVolume));
            if (PlayerPrefs.HasKey(PrefKeyBgmVolume))
                bgmVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeyBgmVolume, bgmVolume));
            if (PlayerPrefs.HasKey(PrefKeySfxVolume))
                sfxVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(PrefKeySfxVolume, sfxVolume));
            if (PlayerPrefs.HasKey(PrefKeyMuted))
                isMuted = PlayerPrefs.GetInt(PrefKeyMuted, isMuted ? 1 : 0) == 1;
        }

        public void ToggleMute()
        {
            SetMuted(!isMuted);
        }

        #endregion

        #region Public SFX API (UI, Gameplay, & Spatial 2D)

        /// <summary>
        /// Mengambil AudioClip default berdasarkan kategori SfxType.
        /// </summary>
        public AudioClip GetSfxClip(SfxType sfxType)
        {
            return sfxType switch
            {
                SfxType.UIHover => uiHoverSfxClip,
                SfxType.UIClick => uiClickSfxClip,
                SfxType.OpenSilo => openSiloSfxClip != null ? openSiloSfxClip : interactSfxClip,
                SfxType.TakeSeed => takeSeedSfxClip != null ? takeSeedSfxClip : interactSfxClip,
                SfxType.Interact => interactSfxClip,
                SfxType.Plant => plantSfxClip,
                SfxType.Hoe => hoeSfxClip,
                SfxType.Scythe => scytheSfxClip,
                SfxType.Step => stepSfxClip,
                SfxType.Water => waterSfxClip,
                _ => null
            };
        }

        public void PlayUIHover()
        {
            if (Time.frameCount == _lastHoverPlayedFrame || Time.unscaledTime - _lastHoverPlayedTime < 0.04f)
            {
                return;
            }

            _lastHoverPlayedFrame = Time.frameCount;
            _lastHoverPlayedTime = Time.unscaledTime;
            PlaySFXInternal(SfxType.UIHover, GetSfxClip(SfxType.UIHover), uiSfxVolume * masterVolume, 1f, 0f, null);
        }

        public void PlayUIClick()
        {
            if (Time.frameCount == _lastClickPlayedFrame)
            {
                return;
            }

            _lastClickPlayedFrame = Time.frameCount;
            PlaySFXInternal(SfxType.UIClick, GetSfxClip(SfxType.UIClick), uiSfxVolume * masterVolume, 1f, 0f, null);
        }

        public void PlayOpenSilo(Vector3? worldPosition = null) => PlayGameplaySfxHelper(SfxType.OpenSilo, worldPosition);
        public void PlayTakeSeed(Vector3? worldPosition = null) => PlayGameplaySfxHelper(SfxType.TakeSeed, worldPosition);
        public void PlayInteract(Vector3? worldPosition = null) => PlayGameplaySfxHelper(SfxType.Interact, worldPosition);
        public void PlayPlant(Vector3? worldPosition = null) => PlayGameplaySfxHelper(SfxType.Plant, worldPosition);
        public void PlayHoe(Vector3? worldPosition = null) => PlayGameplaySfxHelper(SfxType.Hoe, worldPosition);
        public void PlayScythe(Vector3? worldPosition = null) => PlayGameplaySfxHelper(SfxType.Scythe, worldPosition);
        public void PlayStep(Vector3? worldPosition = null) => PlayGameplaySfxHelper(SfxType.Step, worldPosition, 0.75f);
        public void PlayWater(Vector3? worldPosition = null) => PlayGameplaySfxHelper(SfxType.Water, worldPosition);

        /// <summary>
        /// Memutar SFX 2D (non-spasial) berdasarkan SfxType.
        /// </summary>
        public void PlaySFX(SfxType sfxType, float volumeScale = 1f)
        {
            if (sfxType == SfxType.UIHover)
            {
                PlayUIHover();
                return;
            }
            if (sfxType == SfxType.UIClick)
            {
                PlayUIClick();
                return;
            }

            AudioClip clip = GetSfxClip(sfxType);
            float baseVol = sfxVolume * masterVolume * Mathf.Clamp01(volumeScale);
            PlaySFXInternal(sfxType, clip, baseVol, GetRandomWorldPitch(), 0f, null);
        }

        /// <summary>
        /// Memutar klip SFX 2D kustom (non-spasial).
        /// </summary>
        public void PlaySFX(AudioClip clip, float volumeScale = 1f, float pitchMin = 1f, float pitchMax = 1f)
        {
            if (clip == null) return;
            float pitch = Mathf.Approximately(pitchMin, pitchMax) ? pitchMin : UnityEngine.Random.Range(pitchMin, pitchMax);
            PlaySFXInternal(SfxType.Interact, clip, sfxVolume * masterVolume * Mathf.Clamp01(volumeScale), pitch, 0f, null);
        }

        /// <summary>
        /// Memutar SFX aksi dunia dengan atenuasi jarak 2D XY & panning stereo terhadap posisi AudioListener lokal.
        /// Cocok untuk aksi lokal maupun aksi pemain lain yang disinkronkan lewat RPC FishNet.
        /// </summary>
        public void PlayWorldSFX(SfxType sfxType, Vector3 worldPosition, float volumeScale = 1f)
        {
            if (sfxType == SfxType.UIHover || sfxType == SfxType.UIClick)
            {
                PlaySFX(sfxType, volumeScale);
                return;
            }

            AudioClip clip = GetSfxClip(sfxType);
            if (clip == null) return;

            if (!TryComputeSpatial2DParams(worldPosition, out float attenuation, out float panStereo))
            {
                return;
            }

            float defaultScale = sfxType == SfxType.Step ? 0.75f : 1f;
            float finalVolume = sfxVolume * masterVolume * defaultScale * Mathf.Clamp01(volumeScale) * attenuation;
            PlaySFXInternal(sfxType, clip, finalVolume, GetRandomWorldPitch(), panStereo, worldPosition);
        }

        /// <summary>
        /// Memutar klip SFX kustom di dunia dengan atenuasi jarak 2D XY & panning stereo.
        /// </summary>
        public void PlayWorldSFX(AudioClip clip, Vector3 worldPosition, float volumeScale = 1f, float pitchMin = 0.95f, float pitchMax = 1.05f)
        {
            if (clip == null) return;
            if (!TryComputeSpatial2DParams(worldPosition, out float attenuation, out float panStereo))
            {
                return;
            }

            float pitch = Mathf.Approximately(pitchMin, pitchMax) ? pitchMin : UnityEngine.Random.Range(pitchMin, pitchMax);
            float finalVolume = sfxVolume * masterVolume * Mathf.Clamp01(volumeScale) * attenuation;
            PlaySFXInternal(SfxType.Interact, clip, finalVolume, pitch, panStereo, worldPosition);
        }

        /// <summary>
        /// Mengatur SFX dunia yang berjalan terus-menerus (looping, misalnya langkah kaki)
        /// menggunakan teknik enable/disable pada AudioSource khusus per owner agar tidak menumpuk atau clipping.
        /// </summary>
        public void SetLoopingWorldSFX(int ownerId, SfxType sfxType, Vector3 worldPosition, bool isActive, float volumeScale = 1f)
        {
            if (!isActive || isMuted)
            {
                DisableLoopingWorldSFX(ownerId);
                return;
            }

            AudioClip clip = GetSfxClip(sfxType);
            if (clip == null || !TryComputeSpatial2DParams(worldPosition, out float attenuation, out float panStereo))
            {
                DisableLoopingWorldSFX(ownerId);
                return;
            }

            float defaultScale = sfxType == SfxType.Step ? 0.75f : 1f;
            float finalVolume = Mathf.Clamp01(sfxVolume * masterVolume * defaultScale * Mathf.Clamp01(volumeScale) * attenuation);
            if (finalVolume <= 0.001f)
            {
                DisableLoopingWorldSFX(ownerId);
                return;
            }

            InitializeSingletonIfNeeded();

            AudioSource source = GetOrCreateLoopingWorldSfxSource(ownerId);
            if (source.clip != clip)
            {
                source.clip = clip;
            }

            source.volume = finalVolume;
            source.panStereo = Mathf.Clamp(panStereo, -1f, 1f);

            if (!source.enabled)
            {
                source.enabled = true;
            }

            if (!source.isPlaying)
            {
                source.Play();
            }
        }

        /// <summary>
        /// Melepaskan dan menghancurkan AudioSource looping milik owner tertentu (misalnya saat objek di-disable atau dihancurkan).
        /// </summary>
        public void ReleaseLoopingWorldSFX(int ownerId)
        {
            if (!_loopingWorldSfxSources.TryGetValue(ownerId, out AudioSource source))
            {
                return;
            }

            _loopingWorldSfxSources.Remove(ownerId);
            if (source != null)
            {
                if (source.isPlaying)
                {
                    source.Stop();
                }
                source.enabled = false;
                Destroy(source.gameObject);
            }
        }

        private void DisableLoopingWorldSFX(int ownerId)
        {
            if (!_loopingWorldSfxSources.TryGetValue(ownerId, out AudioSource source) || source == null)
            {
                return;
            }

            if (source.isPlaying)
            {
                source.Stop();
            }
            if (source.enabled)
            {
                source.enabled = false;
            }
        }

        private void DisableAllLoopingWorldSFX()
        {
            foreach (KeyValuePair<int, AudioSource> kvp in _loopingWorldSfxSources)
            {
                AudioSource source = kvp.Value;
                if (source == null) continue;

                if (source.isPlaying)
                {
                    source.Stop();
                }
                if (source.enabled)
                {
                    source.enabled = false;
                }
            }
        }

        private AudioSource GetOrCreateLoopingWorldSfxSource(int ownerId)
        {
            if (_loopingWorldSfxSources.TryGetValue(ownerId, out AudioSource existing) && existing != null)
            {
                return existing;
            }

            if (_loopingSfxRoot == null)
            {
                Transform existingRoot = transform.Find("SFX_Looping");
                if (existingRoot != null)
                {
                    _loopingSfxRoot = existingRoot;
                }
                else
                {
                    GameObject rootObj = new GameObject("SFX_Looping");
                    rootObj.transform.SetParent(transform, false);
                    _loopingSfxRoot = rootObj.transform;
                }
            }

            GameObject go = new GameObject($"LoopSFX_{ownerId}");
            go.transform.SetParent(_loopingSfxRoot, false);
            AudioSource source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.priority = 128;
            source.volume = 0f;
            source.panStereo = 0f;
            source.pitch = 1f;
            source.enabled = false;

            _loopingWorldSfxSources[ownerId] = source;
            return source;
        }

        private void PlayGameplaySfxHelper(SfxType type, Vector3? worldPosition, float volumeScale = 1f)
        {
            if (worldPosition.HasValue)
            {
                PlayWorldSFX(type, worldPosition.Value, volumeScale);
            }
            else
            {
                PlaySFX(type, volumeScale);
            }
        }

        private float GetRandomWorldPitch()
        {
            float min = Mathf.Min(worldSfxPitchRange.x, worldSfxPitchRange.y);
            float max = Mathf.Max(worldSfxPitchRange.x, worldSfxPitchRange.y);
            if (Mathf.Approximately(min, max)) return min;
            return UnityEngine.Random.Range(min, max);
        }

        private bool TryComputeSpatial2DParams(Vector3 worldPosition, out float attenuation, out float panStereo)
        {
            Vector2 listenerPos = GetListenerPosition2D();
            Vector2 sourcePos = new Vector2(worldPosition.x, worldPosition.y);
            float dist2D = Vector2.Distance(listenerPos, sourcePos);

            if (dist2D > maxHearingDistance)
            {
                attenuation = 0f;
                panStereo = 0f;
                return false;
            }

            float normalizedDist = Mathf.Clamp01((dist2D - minHearingDistance) / Mathf.Max(0.01f, maxHearingDistance - minHearingDistance));
            float linearAttenuation = 1f - normalizedDist;
            attenuation = linearAttenuation * linearAttenuation;
            panStereo = Mathf.Clamp((sourcePos.x - listenerPos.x) / Mathf.Max(0.1f, stereoPanSpread), -0.75f, 0.75f);
            return attenuation > 0.005f;
        }

        private Vector2 GetListenerPosition2D()
        {
            if (_cachedAudioListener == null || !_cachedAudioListener.isActiveAndEnabled)
            {
                _cachedAudioListener = FindObjectOfType<AudioListener>();
            }

            if (_cachedAudioListener != null)
            {
                Vector3 pos = _cachedAudioListener.transform.position;
                return new Vector2(pos.x, pos.y);
            }

            if (Camera.main != null)
            {
                Vector3 camPos = Camera.main.transform.position;
                return new Vector2(camPos.x, camPos.y);
            }

            return Vector2.zero;
        }

        private void PlaySFXInternal(SfxType sfxType, AudioClip clip, float volume, float pitch, float panStereo, Vector3? worldPos)
        {
            if (isMuted || clip == null || volume <= 0.001f) return;

            InitializeSingletonIfNeeded();

            AudioSource voice = AcquireSfxVoice();
            if (voice == null) return;

            voice.clip = clip;
            voice.volume = Mathf.Clamp01(volume);
            voice.pitch = Mathf.Clamp(pitch, 0.5f, 2f);
            voice.panStereo = Mathf.Clamp(panStereo, -1f, 1f);
            voice.Play();

            OnSfxPlayed?.Invoke(sfxType, worldPos);
        }

        private AudioSource AcquireSfxVoice()
        {
            for (int i = 0; i < _sfxPool.Count; i++)
            {
                if (_sfxPool[i] != null && !_sfxPool[i].isPlaying)
                {
                    return _sfxPool[i];
                }
            }

            if (_sfxPool.Count < maxSfxPoolSize)
            {
                AudioSource expanded = CreatePooledSfxSource(_sfxPool.Count);
                _sfxPool.Add(expanded);
                return expanded;
            }

            // Jika seluruh slot penuh, gunakan ulang suara dengan sisa waktu paling sedikit
            AudioSource bestCandidate = null;
            float maxProgress = -1f;
            for (int i = 0; i < _sfxPool.Count; i++)
            {
                AudioSource s = _sfxPool[i];
                if (s == null) continue;
                float progress = s.clip != null && s.clip.length > 0f ? s.time / s.clip.length : 1f;
                if (progress > maxProgress)
                {
                    maxProgress = progress;
                    bestCandidate = s;
                }
            }

            if (bestCandidate != null)
            {
                bestCandidate.Stop();
            }
            return bestCandidate;
        }

        #endregion

        #region Automatic UI SFX Detection

        private void MonitorUiSfxEvents()
        {
            EventSystem eventSystem = EventSystem.current;
            if (eventSystem == null) return;

            // 1. Deteksi navigasi seleksi keyboard/controller
            GameObject selectedObj = eventSystem.currentSelectedGameObject;
            if (selectedObj != _lastSelectedUiObject)
            {
                _lastSelectedUiObject = selectedObj;
                if (selectedObj != null && !Input.GetMouseButton(0) && !Input.GetMouseButtonDown(0))
                {
                    GameObject resolvedSelected = ResolveInteractiveUiTarget(selectedObj);
                    if (resolvedSelected != null && resolvedSelected != _lastHoveredUiObject)
                    {
                        PlayUIHover();
                    }
                }
            }

            // 2. Deteksi hover pointer mouse
            Vector3 mousePos = Input.mousePosition;
            bool mouseMoved = (mousePos - _lastMousePosition).sqrMagnitude > 0.25f;
            bool pointerDown = Input.GetMouseButtonDown(0);

            if (mouseMoved || pointerDown)
            {
                _lastMousePosition = mousePos;
                GameObject hoveredInteractive = RaycastInteractiveUiUnderPointer(eventSystem, mousePos);

                if (mouseMoved && hoveredInteractive != _lastHoveredUiObject)
                {
                    _lastHoveredUiObject = hoveredInteractive;
                    if (hoveredInteractive != null && !Input.GetMouseButton(0))
                    {
                        PlayUIHover();
                    }
                }

                // 3. Deteksi klik pada elemen UI interaktif
                if (pointerDown && hoveredInteractive != null)
                {
                    PlayUIClick();
                }
            }

            // 4. Deteksi tombol Submit (Enter) pada Button/Toggle yang terseleksi
            if (selectedObj != null && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                if (IsSubmitButtonTarget(selectedObj))
                {
                    PlayUIClick();
                }
            }
        }

        private GameObject RaycastInteractiveUiUnderPointer(EventSystem eventSystem, Vector3 pointerPos)
        {
            if (_pointerEventData == null || EventSystem.current != eventSystem)
            {
                _pointerEventData = new PointerEventData(eventSystem);
            }

            _pointerEventData.Reset();
            _pointerEventData.position = pointerPos;
            _uiRaycastResults.Clear();
            eventSystem.RaycastAll(_pointerEventData, _uiRaycastResults);

            if (_uiRaycastResults.Count == 0) return null;

            // Cek elemen teratas (front-most) yang menerima raycast UI
            return ResolveInteractiveUiTarget(_uiRaycastResults[0].gameObject);
        }

        private static GameObject ResolveInteractiveUiTarget(GameObject hitObject)
        {
            if (hitObject == null) return null;

            Selectable selectable = hitObject.GetComponentInParent<Selectable>();
            if (selectable != null && selectable.isActiveAndEnabled && selectable.IsInteractable())
            {
                return selectable.gameObject;
            }

            ModularButtonUI modularBtn = hitObject.GetComponentInParent<ModularButtonUI>();
            if (modularBtn != null && modularBtn.isActiveAndEnabled)
            {
                return modularBtn.gameObject;
            }

            return null;
        }

        private static bool IsSubmitButtonTarget(GameObject selectedObj)
        {
            if (selectedObj == null) return false;
            Button btn = selectedObj.GetComponentInParent<Button>();
            if (btn != null && btn.isActiveAndEnabled && btn.IsInteractable()) return true;

            Toggle toggle = selectedObj.GetComponentInParent<Toggle>();
            return toggle != null && toggle.isActiveAndEnabled && toggle.IsInteractable();
        }

        #endregion

        #region Crossfade & Smooth Fade Coroutines

        private float GetEffectiveTargetVolume()
        {
            return isMuted ? 0f : Mathf.Clamp01(bgmVolume * masterVolume);
        }

        private void ApplyImmediateVolumeIfNotFading()
        {
            if (_fadeCoroutine == null && _activeSource != null && _activeSource.isPlaying)
            {
                _activeSource.volume = GetEffectiveTargetVolume();
            }
        }

        private void SwapActiveChannels()
        {
            AudioSource temp = _activeSource;
            _activeSource = _inactiveSource;
            _inactiveSource = temp;
        }

        private void PrepareChannelForPlay(AudioSource source, AudioClip clip, float startVolume)
        {
            if (source == null) return;

            source.Stop();
            source.clip = clip;
            source.loop = true;
            source.volume = startVolume;
            source.time = 0f;
            source.Play();
        }

        private void StartSingleChannelWithFadeIn(AudioSource source, AudioClip clip, float duration)
        {
            if (_inactiveSource != null && _inactiveSource.isPlaying)
            {
                _inactiveSource.Stop();
                _inactiveSource.clip = null;
                _inactiveSource.volume = 0f;
            }

            float targetVol = GetEffectiveTargetVolume();
            if (duration <= 0.001f)
            {
                PrepareChannelForPlay(source, clip, targetVol);
                StopFadeCoroutineIfRunning();
                return;
            }

            PrepareChannelForPlay(source, clip, 0f);
            RestartFadeCoroutine(FadeActiveVolumeRoutine(duration));
        }

        private void RestartFadeCoroutine(IEnumerator routine)
        {
            StopFadeCoroutineIfRunning();
            _fadeCoroutine = StartCoroutine(routine);
        }

        private void StopFadeCoroutineIfRunning()
        {
            if (_fadeCoroutine != null)
            {
                StopCoroutine(_fadeCoroutine);
                _fadeCoroutine = null;
            }
        }

        private IEnumerator FadeActiveVolumeRoutine(float duration)
        {
            if (_activeSource == null)
            {
                _fadeCoroutine = null;
                yield break;
            }

            float startVolume = _activeSource.volume;
            if (duration <= 0.001f)
            {
                _activeSource.volume = GetEffectiveTargetVolume();
                _fadeCoroutine = null;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float smoothT = Mathf.SmoothStep(0f, 1f, t);
                _activeSource.volume = Mathf.Lerp(startVolume, GetEffectiveTargetVolume(), smoothT);
                yield return null;
            }

            _activeSource.volume = GetEffectiveTargetVolume();
            _fadeCoroutine = null;
        }

        private IEnumerator CrossfadeChannelsRoutine(AudioSource incoming, AudioSource outgoing, float duration)
        {
            float outgoingStartVol = outgoing != null ? outgoing.volume : 0f;
            float incomingStartVol = incoming != null ? incoming.volume : 0f;

            if (duration <= 0.001f)
            {
                if (incoming != null) incoming.volume = GetEffectiveTargetVolume();
                if (outgoing != null)
                {
                    outgoing.volume = 0f;
                    outgoing.Stop();
                    outgoing.clip = null;
                }
                _fadeCoroutine = null;
                yield break;
            }

            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(elapsed / duration);

                // Equal-power curve menjaga level kenyaringan tetap stabil selama transisi lagu
                float fadeInFactor = Mathf.Sin(t * Mathf.PI * 0.5f);
                float fadeOutFactor = Mathf.Cos(t * Mathf.PI * 0.5f);

                float targetVol = GetEffectiveTargetVolume();
                if (incoming != null)
                {
                    incoming.volume = Mathf.Lerp(incomingStartVol, targetVol, fadeInFactor);
                }
                if (outgoing != null && outgoing.isPlaying)
                {
                    outgoing.volume = outgoingStartVol * fadeOutFactor;
                }

                yield return null;
            }

            if (incoming != null)
            {
                incoming.volume = GetEffectiveTargetVolume();
            }

            if (outgoing != null)
            {
                outgoing.volume = 0f;
                outgoing.Stop();
                outgoing.clip = null;
            }

            _fadeCoroutine = null;
        }

        private IEnumerator FadeOutAndStopAllRoutine(float duration)
        {
            float startVolA = _bgmSourceA != null && _bgmSourceA.isPlaying ? _bgmSourceA.volume : 0f;
            float startVolB = _bgmSourceB != null && _bgmSourceB.isPlaying ? _bgmSourceB.volume : 0f;

            if (duration > 0.001f && (startVolA > 0f || startVolB > 0f))
            {
                float elapsed = 0f;
                while (elapsed < duration)
                {
                    elapsed += Time.unscaledDeltaTime;
                    float t = Mathf.Clamp01(elapsed / duration);
                    float smoothFactor = 1f - Mathf.SmoothStep(0f, 1f, t);

                    if (_bgmSourceA != null && _bgmSourceA.isPlaying) _bgmSourceA.volume = startVolA * smoothFactor;
                    if (_bgmSourceB != null && _bgmSourceB.isPlaying) _bgmSourceB.volume = startVolB * smoothFactor;
                    yield return null;
                }
            }

            StopAndClearSource(_bgmSourceA);
            StopAndClearSource(_bgmSourceB);
            _fadeCoroutine = null;
        }

        private static void StopAndClearSource(AudioSource source)
        {
            if (source == null) return;
            source.volume = 0f;
            source.Stop();
            source.clip = null;
        }

        #endregion
    }
}
