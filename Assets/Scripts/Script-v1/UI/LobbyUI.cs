using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Unity.Services.Lobbies.Models;

public class LobbyUI : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject lobbyBrowserPanel;
    [SerializeField] private GameObject insideRoomPanel;

    [Header("Create Room Inputs")]
    [SerializeField] private TMP_InputField roomNameInput;
    [SerializeField] private Toggle privateToggle;
    [SerializeField] private Button createRoomButton;

    [Header("Join By Code Inputs")]
    [SerializeField] private TMP_InputField joinCodeInput;
    [SerializeField] private Button joinByCodeButton;

    [Header("Lobby List View")]
    [SerializeField] private Transform lobbyListContainer; // Parent with VerticalLayoutGroup
    [SerializeField] private LobbyItemCard lobbyCardPrefab; // The Card prefab
    [SerializeField] private LobbyItemCard sceneCardTemplate; // Optional editable template in scene hierarchy
    [SerializeField] private Button refreshListButton;
    [SerializeField] private Button openLeaderboardButton;

    private readonly List<LobbyItemCard> _spawnedCards = new List<LobbyItemCard>();
    private bool _hasPlayedEntryAnim = false;

    [Header("Inside Room UI")]
    [SerializeField] private TextMeshProUGUI roomTitleText;
    [SerializeField] private TextMeshProUGUI lobbyCodeText; // Shows join code for private rooms
    [SerializeField] private Button startGameButton;
    [SerializeField] private Button leaveRoomButton;

    private void OnEnable()
    {
        lobby.OnAuthenticated += OnUserAuthenticated;
        lobby.OnLobbyLeft += OnLobbyLeftHandler;
        lobby.OnHostDisconnected += OnHostDisconnectedHandler;
    }

    private void OnDisable()
    {
        lobby.OnAuthenticated -= OnUserAuthenticated;
        lobby.OnLobbyLeft -= OnLobbyLeftHandler;
        lobby.OnHostDisconnected -= OnHostDisconnectedHandler;
    }

    private void Start()
    {
        // Hook up button listeners
        if (createRoomButton != null)
            createRoomButton.onClick.AddListener(OnCreateRoomClicked);

        if (joinByCodeButton != null)
            joinByCodeButton.onClick.AddListener(OnJoinByCodeClicked);

        if (refreshListButton != null)
            refreshListButton.onClick.AddListener(RefreshLobbyList);

        if (openLeaderboardButton != null)
        {
            if (EdenFarm.Core.DevFallbackConfig.DisableLeaderboard)
            {
                openLeaderboardButton.gameObject.SetActive(false);
            }
            else
            {
                openLeaderboardButton.onClick.AddListener(OnOpenLeaderboardClicked);
            }
        }

        if (EdenFarm.Core.DevFallbackConfig.DisableLeaderboard && EdenFarm.Score.UI.LeaderboardUIController.Instance != null)
        {
            EdenFarm.Score.UI.LeaderboardUIController.Instance.SetPanelVisible(false);
        }

        if (startGameButton != null)
            startGameButton.onClick.AddListener(OnStartGameClicked);

        if (leaveRoomButton != null)
            leaveRoomButton.onClick.AddListener(OnLeaveRoomClicked);

        ApplyLobbyUIJuice();

        if (sceneCardTemplate == null && lobbyListContainer != null)
        {
            Transform tpl = lobbyListContainer.Find("Card Lobby");
            if (tpl != null) sceneCardTemplate = tpl.GetComponent<LobbyItemCard>();
        }
        if (sceneCardTemplate != null)
        {
            sceneCardTemplate.gameObject.SetActive(false);
        }

        if (lobby.Instance != null && lobby.Instance.IsAuthenticated)
        {
            ShowBrowserPanel();
        }
        else
        {
            // If panels exist, show browser in waiting state
            if (lobbyBrowserPanel != null)
            {
                lobbyBrowserPanel.SetActive(true);
                PlayBrowserEntryAnimation();
            }
            if (insideRoomPanel != null) insideRoomPanel.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        if (createRoomButton != null)
            createRoomButton.onClick.RemoveListener(OnCreateRoomClicked);

        if (joinByCodeButton != null)
            joinByCodeButton.onClick.RemoveListener(OnJoinByCodeClicked);

        if (refreshListButton != null)
            refreshListButton.onClick.RemoveListener(RefreshLobbyList);

        if (openLeaderboardButton != null)
            openLeaderboardButton.onClick.RemoveListener(OnOpenLeaderboardClicked);

        if (startGameButton != null)
            startGameButton.onClick.RemoveListener(OnStartGameClicked);

        if (leaveRoomButton != null)
            leaveRoomButton.onClick.RemoveListener(OnLeaveRoomClicked);
    }

    private void OnOpenLeaderboardClicked()
    {
        if (EdenFarm.Core.DevFallbackConfig.DisableLeaderboard)
        {
            EdenFarm.Core.DevFallbackConfig.LogFallback("Leaderboard", "Leaderboard dinonaktifkan (Mode Dev Offline).");
            return;
        }

        if (EdenFarm.Score.UI.LeaderboardUIController.Instance != null)
        {
            EdenFarm.Score.UI.LeaderboardUIController.Instance.SetPanelVisible(true);
            EdenFarm.Score.UI.LeaderboardUIController.Instance.RefreshCurrentTab();
        }
        else
        {
            Debug.LogWarning("[LobbyUI] LeaderboardUIController tidak ditemukan di scene Lobby!");
        }
    }

    private void OnUserAuthenticated()
    {
        ShowBrowserPanel();
    }

    private void OnLobbyLeftHandler()
    {
        ShowBrowserPanel();
    }

    private void OnHostDisconnectedHandler(string reason)
    {
        Debug.LogWarning($"[LobbyUI] Ejected from room: {reason}");
        ShowBrowserPanel();
    }

    private void ApplyLobbyUIJuice()
    {
        EdenFarm.Effects.GameEffects.AttachButtonJuice(createRoomButton);
        EdenFarm.Effects.GameEffects.AttachButtonJuice(joinByCodeButton);
        EdenFarm.Effects.GameEffects.AttachButtonJuice(refreshListButton);
        EdenFarm.Effects.GameEffects.AttachButtonJuice(openLeaderboardButton);
        EdenFarm.Effects.GameEffects.AttachButtonJuice(startGameButton);
        EdenFarm.Effects.GameEffects.AttachButtonJuice(leaveRoomButton);

        if (lobbyBrowserPanel != null)
        {
            Transform coverTitle = lobbyBrowserPanel.transform.Find("CoverTitle");
            RectTransform floatTarget = coverTitle != null
                ? coverTitle.GetComponent<RectTransform>()
                : lobbyBrowserPanel.GetComponent<RectTransform>();
            EdenFarm.Effects.GameEffects.StartUIFloatWave(floatTarget, 5f, 2.4f);
        }

        if (roomTitleText != null)
        {
            EdenFarm.Effects.GameEffects.StartUIFloatWave(roomTitleText.rectTransform, 4f, 2.2f);
        }
    }

    private void PlayBrowserEntryAnimation()
    {
        if (_hasPlayedEntryAnim || lobbyBrowserPanel == null) return;
        _hasPlayedEntryAnim = true;
        EdenFarm.Effects.GameEffects.PlaySlideIn(lobbyBrowserPanel.GetComponent<RectTransform>(), -650f, 0.5f);
    }

    private void ShowBrowserPanel()
    {
        if (lobbyBrowserPanel != null)
        {
            lobbyBrowserPanel.SetActive(true);
            if (!_hasPlayedEntryAnim)
            {
                PlayBrowserEntryAnimation();
            }
            else
            {
                EdenFarm.Effects.GameEffects.PlayPopIn(lobbyBrowserPanel.transform, 0.24f);
            }
        }
        if (insideRoomPanel != null) insideRoomPanel.SetActive(false);

        // Pastikan panel Leaderboard berdampingan aktif di browser view (kecuali dinonaktifkan)
        if (EdenFarm.Score.UI.LeaderboardUIController.Instance != null)
        {
            EdenFarm.Score.UI.LeaderboardUIController.Instance.SetPanelVisible(!EdenFarm.Core.DevFallbackConfig.DisableLeaderboard);
        }

        RefreshLobbyList();
    }

    private void ShowInsideRoomPanel(string roomName, string code = "")
    {
        if (lobbyBrowserPanel != null) lobbyBrowserPanel.SetActive(false);
        if (insideRoomPanel != null)
        {
            insideRoomPanel.SetActive(true);
            EdenFarm.Effects.GameEffects.PlayPopIn(insideRoomPanel.transform, 0.24f);
        }

        // Sembunyikan leaderboard saat sudah masuk room agar fokus pada ruang tunggu
        if (EdenFarm.Score.UI.LeaderboardUIController.Instance != null)
        {
            EdenFarm.Score.UI.LeaderboardUIController.Instance.SetPanelVisible(false);
        }

        if (roomTitleText != null) roomTitleText.text = roomName;
        if (lobbyCodeText != null)
        {
            lobbyCodeText.gameObject.SetActive(!string.IsNullOrEmpty(code));
            lobbyCodeText.text = $"Room Code: {code}";
        }

        // Only the host should see the "Start Game" button
        if (startGameButton != null)
        {
            startGameButton.gameObject.SetActive(FishNet.InstanceFinder.IsServerStarted);
        }
    }

    // ==========================================
    // ACTIONS
    // ==========================================
    public async void RefreshLobbyList()
    {
        if (lobby.Instance == null || !lobby.Instance.IsAuthenticated)
        {
            return;
        }

        // Clear existing spawned cards (preserve sceneCardTemplate)
        for (int i = 0; i < _spawnedCards.Count; i++)
        {
            if (_spawnedCards[i] != null)
            {
                Destroy(_spawnedCards[i].gameObject);
            }
        }
        _spawnedCards.Clear();

        // Fetch lobbies
        List<Lobby> lobbies = await lobby.Instance.GetLobbiesList();
        if (lobbies == null) return;

        // Spawn a card for each active lobby
        LobbyItemCard template = sceneCardTemplate != null ? sceneCardTemplate : lobbyCardPrefab;
        if (template != null && lobbyListContainer != null)
        {
            foreach (Lobby item in lobbies)
            {
                LobbyItemCard card = Instantiate(template, lobbyListContainer);
                card.gameObject.SetActive(true);
                card.Setup(item, OnJoinLobbyCardClicked);
                _spawnedCards.Add(card);
            }
        }
    }

    private async void OnCreateRoomClicked()
    {
        string roomName = (roomNameInput != null && !string.IsNullOrEmpty(roomNameInput.text)) ? roomNameInput.text : "My Room";
        bool isPrivate = privateToggle != null && privateToggle.isOn;

        string codeOrId = await lobby.Instance.CreateLobby(roomName, 4, isPrivate);
        if (!string.IsNullOrEmpty(codeOrId))
        {
            ShowInsideRoomPanel(roomName, isPrivate ? codeOrId : "");
        }
    }

    private async void OnJoinByCodeClicked()
    {
        if (joinCodeInput == null) return;
        string code = joinCodeInput.text.Trim();
        if (string.IsNullOrEmpty(code)) return;

        bool success = await lobby.Instance.JoinLobbyByCode(code);
        if (success)
        {
            ShowInsideRoomPanel("Private Room", code);
        }
    }

    private async void OnJoinLobbyCardClicked(Lobby targetLobby)
    {
        bool success = await lobby.Instance.JoinLobbyById(targetLobby.Id);
        if (success)
        {
            ShowInsideRoomPanel(targetLobby.Name);
        }
    }

    private void OnStartGameClicked()
    {
        lobby.Instance.StartGame();
    }

    private async void OnLeaveRoomClicked()
    {
        if (lobby.Instance != null)
        {
            await lobby.Instance.LeaveLobby();
        }
        ShowBrowserPanel();
    }

#if UNITY_EDITOR
    public void SetEditorReferences(
        GameObject browserPanel,
        GameObject insidePanel,
        TMP_InputField roomInput,
        Toggle privToggle,
        Button createBtn,
        TMP_InputField joinInput,
        Button joinBtn,
        Transform listContainer,
        LobbyItemCard cardPrefab,
        Button refreshBtn,
        TextMeshProUGUI titleText,
        TextMeshProUGUI codeText,
        Button startBtn,
        Button leaveBtn)
    {
        lobbyBrowserPanel = browserPanel;
        insideRoomPanel = insidePanel;
        roomNameInput = roomInput;
        privateToggle = privToggle;
        createRoomButton = createBtn;
        joinCodeInput = joinInput;
        joinByCodeButton = joinBtn;
        lobbyListContainer = listContainer;
        lobbyCardPrefab = cardPrefab;
        refreshListButton = refreshBtn;
        roomTitleText = titleText;
        lobbyCodeText = codeText;
        startGameButton = startBtn;
        leaveRoomButton = leaveBtn;

        UnityEditor.EditorUtility.SetDirty(this);
    }
#endif
}
