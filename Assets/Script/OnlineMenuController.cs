using UnityEngine;
using UnityEngine.UIElements;
using Fusion;
using System;
using System.Collections.Generic;
using UnityEngine.SceneManagement;

/// <summary>
/// Simplified controller for the main menu. Handles starting a Quick Match.
/// </summary>
public class OnlineMenuController : MonoBehaviour
{
    private UIDocument uiDocument;
    private VisualElement root;
    
    // Panels
    private VisualElement mainMenuPanel;
    private VisualElement onlineMenuPanel;
    private VisualElement connectingPanel;
    private VisualElement settingsPanel;
    private VisualElement loginPanel;
    private VisualElement leaderboardPanel;

    // Main Menu Buttons
    private Button playOnlineButton;
    private Button loginButton;
    private Button leaderboardButton;
    private Button soloModeButton;
    private Button settingsButton;
    private Button quitButton;

    // Online Menu Buttons
    private Button quickMatchButton;
    private Button createRoomButton;
    private Button joinRoomButton;
    private Button onlineBackButton;

    // Connecting Elements
    private Label connectingStatusLabel;
    private Button cancelConnectButton;

    // Settings Buttons
    private Button settingsBackButton;
    private Button saveSettingsButton;

    // Settings Inputs
    private TextField playerNameInput;

    // Login panel
    private Label loginStateLabel;
    private TextField loginDisplayNameInput;
    private Label loginStatusLabel;
    private Button loginBackButton;
    private Button loginSubmitButton;

    // PlayFab leaderboard panel
    private Label leaderboardStatusLabel;
    private VisualElement leaderboardListContainer;
    private Button leaderboardBackButton;
    private Button leaderboardRefreshButton;
    private bool isAutoLoginForLeaderboard;

    [Header("UI Styling")]
    public Sprite fullscreenBackgroundSprite;
    public Sprite buttonSprite;

    [Header("Scene")]
    [SerializeField] private string soloSceneName = "Game";

    [Header("PlayFab")]
    [SerializeField] private string playFabTitleId = "1F42F1";

    private VisualElement backgroundElement;

    void OnEnable()
    {
        uiDocument = GetComponent<UIDocument>();
        root = uiDocument.rootVisualElement;

        AddFullscreenBackground();

        // Panels
        mainMenuPanel = root.Q<VisualElement>("MainMenuPanel");
        onlineMenuPanel = root.Q<VisualElement>("OnlineMenuPanel");
        connectingPanel = root.Q<VisualElement>("ConnectingPanel");
        settingsPanel = root.Q<VisualElement>("SettingsPanel");
        loginPanel = root.Q<VisualElement>("LoginPanel");
        leaderboardPanel = root.Q<VisualElement>("PlayFabLeaderboardPanel");

        // Main Menu Buttons
        playOnlineButton = root.Q<Button>("PlayOnlineButton");
        loginButton = root.Q<Button>("LoginButton");
        leaderboardButton = root.Q<Button>("LeaderboardButton");
        soloModeButton = root.Q<Button>("SoloModeButton");
        settingsButton = root.Q<Button>("SettingsButton");
        quitButton = root.Q<Button>("QuitButton");

        // Online Menu Buttons
        quickMatchButton = root.Q<Button>("QuickMatchButton");
        createRoomButton = root.Q<Button>("CreateRoomButton");
        joinRoomButton = root.Q<Button>("JoinRoomButton");
        onlineBackButton = root.Q<Button>("OnlineBackButton");

        // Connecting
        connectingStatusLabel = root.Q<Label>("ConnectingStatusLabel");
        cancelConnectButton = root.Q<Button>("CancelConnectButton");

        // Settings
        settingsBackButton = root.Q<Button>("SettingsBackButton");
        saveSettingsButton = root.Q<Button>("SaveSettingsButton");
        playerNameInput = root.Q<TextField>("PlayerNameInput");

        // Login
        loginStateLabel = root.Q<Label>("LoginStateLabel");
        loginDisplayNameInput = root.Q<TextField>("LoginDisplayNameInput");
        loginStatusLabel = root.Q<Label>("LoginStatusLabel");
        loginBackButton = root.Q<Button>("LoginBackButton");
        loginSubmitButton = root.Q<Button>("LoginSubmitButton");

        // PlayFab leaderboard
        leaderboardStatusLabel = root.Q<Label>("LeaderboardStatusLabel");
        leaderboardListContainer = root.Q<VisualElement>("LeaderboardListContainer");
        leaderboardBackButton = root.Q<Button>("LeaderboardBackButton");
        leaderboardRefreshButton = root.Q<Button>("LeaderboardRefreshButton");

        RegisterCallbacks();
        LoadSettingsValues();

        // Show main menu
        ShowPanel(mainMenuPanel);

        // Unlock cursor
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;

        ApplyButtonSprites();
        UpdateLoginStateLabel();
    }

    private void OnDisable()
    {
        UnregisterCallbacks();
    }

    private void RegisterCallbacks()
    {
        if (playOnlineButton != null) playOnlineButton.clicked += OnPlayOnlineClicked;
        if (loginButton != null) loginButton.clicked += OnLoginButtonClicked;
        if (leaderboardButton != null) leaderboardButton.clicked += OnLeaderboardButtonClicked;
        if (soloModeButton != null) soloModeButton.clicked += OnSoloModeClicked;
        if (settingsButton != null) settingsButton.clicked += OnSettingsClicked;
        if (quitButton != null) quitButton.clicked += QuitGame;

        if (quickMatchButton != null) quickMatchButton.clicked += StartQuickMatch;
        if (createRoomButton != null) createRoomButton.clicked += OnCreateRoomClicked;
        if (joinRoomButton != null) joinRoomButton.clicked += OnJoinRoomClicked;
        if (onlineBackButton != null) onlineBackButton.clicked += OnOnlineBackClicked;

        if (cancelConnectButton != null) cancelConnectButton.clicked += CancelConnection;

        if (settingsBackButton != null) settingsBackButton.clicked += OnSettingsBackClicked;
        if (saveSettingsButton != null) saveSettingsButton.clicked += OnSaveSettingsClicked;

        if (loginBackButton != null) loginBackButton.clicked += OnLoginBackClicked;
        if (loginSubmitButton != null) loginSubmitButton.clicked += OnLoginSubmitClicked;

        if (leaderboardBackButton != null) leaderboardBackButton.clicked += OnLeaderboardBackClicked;
        if (leaderboardRefreshButton != null) leaderboardRefreshButton.clicked += RefreshPlayFabLeaderboard;

        PlayFabManager manager = EnsurePlayFabManager();
        if (manager != null)
        {
            manager.ConfigureTitleId(playFabTitleId);
            manager.OnLoginStateChanged += HandlePlayFabLoginStateChanged;
        }
    }

    private void UnregisterCallbacks()
    {
        if (playOnlineButton != null) playOnlineButton.clicked -= OnPlayOnlineClicked;
        if (loginButton != null) loginButton.clicked -= OnLoginButtonClicked;
        if (leaderboardButton != null) leaderboardButton.clicked -= OnLeaderboardButtonClicked;
        if (soloModeButton != null) soloModeButton.clicked -= OnSoloModeClicked;
        if (settingsButton != null) settingsButton.clicked -= OnSettingsClicked;
        if (quitButton != null) quitButton.clicked -= QuitGame;

        if (quickMatchButton != null) quickMatchButton.clicked -= StartQuickMatch;
        if (createRoomButton != null) createRoomButton.clicked -= OnCreateRoomClicked;
        if (joinRoomButton != null) joinRoomButton.clicked -= OnJoinRoomClicked;
        if (onlineBackButton != null) onlineBackButton.clicked -= OnOnlineBackClicked;

        if (cancelConnectButton != null) cancelConnectButton.clicked -= CancelConnection;

        if (settingsBackButton != null) settingsBackButton.clicked -= OnSettingsBackClicked;
        if (saveSettingsButton != null) saveSettingsButton.clicked -= OnSaveSettingsClicked;

        if (loginBackButton != null) loginBackButton.clicked -= OnLoginBackClicked;
        if (loginSubmitButton != null) loginSubmitButton.clicked -= OnLoginSubmitClicked;

        if (leaderboardBackButton != null) leaderboardBackButton.clicked -= OnLeaderboardBackClicked;
        if (leaderboardRefreshButton != null) leaderboardRefreshButton.clicked -= RefreshPlayFabLeaderboard;

        PlayFabManager manager = PlayFabManager.Instance;
        if (manager != null)
        {
            manager.OnLoginStateChanged -= HandlePlayFabLoginStateChanged;
        }
    }

    private void LoadSettingsValues()
    {
        string savedName = PlayerPrefs.GetString("PlayerName", string.Empty);
        if (playerNameInput != null)
        {
            playerNameInput.SetValueWithoutNotify(savedName);
        }
    }

    private void OnPlayOnlineClicked()
    {
        ShowPanel(onlineMenuPanel);
    }

    private void OnLoginButtonClicked()
    {
        PlayFabManager manager = EnsurePlayFabManager();
        if (manager != null)
        {
            manager.ConfigureTitleId(playFabTitleId);
            if (loginDisplayNameInput != null)
            {
                string candidateName = !string.IsNullOrWhiteSpace(manager.GetSavedDisplayName())
                    ? manager.GetSavedDisplayName()
                    : PlayerPrefs.GetString("PlayerName", string.Empty);
                loginDisplayNameInput.SetValueWithoutNotify(candidateName);
            }
        }

        SetStatusLabel(loginStatusLabel, string.Empty, true);
        ShowPanel(loginPanel);
    }

    private void OnLeaderboardButtonClicked()
    {
        ShowPanel(leaderboardPanel);
        RefreshPlayFabLeaderboard();
    }

    private void OnSoloModeClicked()
    {
        if (string.IsNullOrWhiteSpace(soloSceneName))
        {
            Debug.LogError("Solo scene name is empty.");
            return;
        }

        SceneManager.LoadScene(soloSceneName);
    }

    private void OnSettingsClicked()
    {
        ShowPanel(settingsPanel);
    }

    private void OnCreateRoomClicked()
    {
        Debug.Log("Create Room Clicked!");
    }

    private void OnJoinRoomClicked()
    {
        Debug.Log("Join Room Clicked!");
    }

    private void OnOnlineBackClicked()
    {
        ShowPanel(mainMenuPanel);
    }

    private void OnSettingsBackClicked()
    {
        ShowPanel(mainMenuPanel);
    }

    private void OnSaveSettingsClicked()
    {
        if (playerNameInput != null)
        {
            string playerName = string.IsNullOrWhiteSpace(playerNameInput.value) ? "Player" : playerNameInput.value.Trim();
            PlayerPrefs.SetString("PlayerName", playerName);
            PlayerPrefs.Save();
        }

        ShowPanel(mainMenuPanel);
    }

    private void OnLoginBackClicked()
    {
        ShowPanel(mainMenuPanel);
    }

    private void OnLeaderboardBackClicked()
    {
        ShowPanel(mainMenuPanel);
    }

    private void OnLoginSubmitClicked()
    {
        PlayFabManager manager = EnsurePlayFabManager();
        if (manager == null)
        {
            SetStatusLabel(loginStatusLabel, "Khong tim thay PlayFabManager", false);
            return;
        }

        manager.ConfigureTitleId(playFabTitleId);

        string displayName = loginDisplayNameInput != null ? loginDisplayNameInput.value : string.Empty;

        if (string.IsNullOrWhiteSpace(displayName))
        {
            displayName = PlayerPrefs.GetString("PlayerName", string.Empty);
        }

        SetStatusLabel(loginStatusLabel, "Dang dang nhap...", true);

        manager.Login(string.Empty, displayName, (success, message) =>
        {
            SetStatusLabel(loginStatusLabel, message, success);
            if (success)
            {
                if (!string.IsNullOrWhiteSpace(displayName))
                {
                    PlayerPrefs.SetString("PlayerName", displayName.Trim());
                    PlayerPrefs.Save();
                }

                UpdateLoginStateLabel();
            }
        });
    }

    private void RefreshPlayFabLeaderboard()
    {
        PlayFabManager manager = EnsurePlayFabManager();
        if (manager == null)
        {
            SetStatusLabel(leaderboardStatusLabel, "Khong tim thay PlayFabManager", false);
            ClearLeaderboardRows();
            return;
        }

        if (!manager.IsLoggedIn)
        {
            if (isAutoLoginForLeaderboard)
            {
                SetStatusLabel(leaderboardStatusLabel, "Dang dang nhap PlayFab...", true);
                return;
            }

            isAutoLoginForLeaderboard = true;
            SetStatusLabel(leaderboardStatusLabel, "Dang tao tai khoan va dang nhap PlayFab...", true);

            string displayName = PlayerPrefs.GetString("PlayerName", string.Empty);
            manager.Login(string.Empty, displayName, (success, message) =>
            {
                isAutoLoginForLeaderboard = false;

                if (!success)
                {
                    SetStatusLabel(leaderboardStatusLabel, message, false);
                    ClearLeaderboardRows();
                    return;
                }

                RefreshPlayFabLeaderboard();
            });
            return;
        }

        SetStatusLabel(leaderboardStatusLabel, "Dang tai leaderboard...", true);
        manager.GetLeaderboard((entries, status) =>
        {
            bool ok = string.Equals(status, "OK", StringComparison.OrdinalIgnoreCase);
            SetStatusLabel(leaderboardStatusLabel, ok ? "Top nguoi choi - Score / Waves / Kills" : status, ok);
            BuildLeaderboardRows(entries);
        }, 20);
    }

    private void BuildLeaderboardRows(List<PlayFabManager.LeaderboardEntryData> entries)
    {
        ClearLeaderboardRows();
        if (leaderboardListContainer == null)
        {
            return;
        }

        if (entries == null || entries.Count == 0)
        {
            Label emptyLabel = new Label("Chua co du lieu leaderboard.");
            emptyLabel.AddToClassList("status-label");
            leaderboardListContainer.Add(emptyLabel);
            return;
        }

        VisualElement headerRow = new VisualElement();
        headerRow.AddToClassList("leaderboard-row");
        headerRow.AddToClassList("leaderboard-header-row");

        Label rankHeader = new Label("#");
        rankHeader.AddToClassList("leaderboard-rank");

        Label nameHeader = new Label("Player");
        nameHeader.AddToClassList("leaderboard-name");

        Label wavesHeader = new Label("Waves");
        wavesHeader.AddToClassList("leaderboard-metric");

        Label killsHeader = new Label("Kills");
        killsHeader.AddToClassList("leaderboard-metric");

        Label scoreHeader = new Label("Score");
        scoreHeader.AddToClassList("leaderboard-score");

        headerRow.Add(rankHeader);
        headerRow.Add(nameHeader);
        headerRow.Add(wavesHeader);
        headerRow.Add(killsHeader);
        headerRow.Add(scoreHeader);
        leaderboardListContainer.Add(headerRow);

        for (int i = 0; i < entries.Count; i++)
        {
            PlayFabManager.LeaderboardEntryData entry = entries[i];

            VisualElement row = new VisualElement();
            row.AddToClassList("leaderboard-row");
            if (entry.IsLocalPlayer)
            {
                row.AddToClassList("local-player");
            }

            Label rank = new Label("#" + entry.Rank);
            rank.AddToClassList("leaderboard-rank");

            Label name = new Label(string.IsNullOrWhiteSpace(entry.DisplayName) ? "Unknown" : entry.DisplayName);
            name.AddToClassList("leaderboard-name");

            Label waves = new Label(entry.Waves.ToString());
            waves.AddToClassList("leaderboard-metric");

            Label kills = new Label(entry.Kills.ToString());
            kills.AddToClassList("leaderboard-metric");

            Label score = new Label(entry.Score.ToString());
            score.AddToClassList("leaderboard-score");

            row.Add(rank);
            row.Add(name);
            row.Add(waves);
            row.Add(kills);
            row.Add(score);

            leaderboardListContainer.Add(row);
        }
    }

    private void ClearLeaderboardRows()
    {
        leaderboardListContainer?.Clear();
    }

    private void HandlePlayFabLoginStateChanged(bool success, string message)
    {
        UpdateLoginStateLabel();

        if (loginPanel != null && loginPanel.style.display == DisplayStyle.Flex)
        {
            SetStatusLabel(loginStatusLabel, message, success);
        }
    }

    private void UpdateLoginStateLabel()
    {
        if (loginStateLabel == null)
        {
            return;
        }

        PlayFabManager manager = PlayFabManager.Instance;
        if (manager == null || !manager.IsLoggedIn)
        {
            loginStateLabel.text = "PlayFab: Chua dang nhap";
            return;
        }

        string displayName = string.IsNullOrWhiteSpace(manager.DisplayName) ? "NoName" : manager.DisplayName;
        loginStateLabel.text = "PlayFab: " + displayName;
    }

    private void SetStatusLabel(Label label, string message, bool success)
    {
        if (label == null)
        {
            return;
        }

        label.text = message;
        label.RemoveFromClassList("error-status");
        label.RemoveFromClassList("success-status");

        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        label.AddToClassList(success ? "success-status" : "error-status");
    }

    private static PlayFabManager EnsurePlayFabManager()
    {
        if (PlayFabManager.Instance != null)
        {
            return PlayFabManager.Instance;
        }

        PlayFabManager existing = FindFirstObjectByType<PlayFabManager>();
        if (existing != null)
        {
            return existing;
        }

        GameObject go = new GameObject("PlayFabManager");
        return go.AddComponent<PlayFabManager>();
    }

    private void AddFullscreenBackground()
    {
        if (fullscreenBackgroundSprite == null || root == null)
            return;

        if (backgroundElement != null && backgroundElement.parent != null)
        {
            backgroundElement.parent.Remove(backgroundElement);
        }

        backgroundElement = new VisualElement();
        backgroundElement.style.position = Position.Absolute;
        backgroundElement.style.left = 0;
        backgroundElement.style.top = 0;
        backgroundElement.style.width = Length.Percent(100);
        backgroundElement.style.height = Length.Percent(100);
        backgroundElement.style.backgroundImage = new StyleBackground(fullscreenBackgroundSprite);

        root.Insert(0, backgroundElement);
    }

    private void ApplyButtonSprites()
    {
        if (buttonSprite != null)
        {
            var buttons = root.Query<Button>().ToList();
            foreach (var btn in buttons)
            {
                btn.style.backgroundImage = new StyleBackground(buttonSprite);
            }
        }
    }

    private void ShowPanel(VisualElement panel)
    {
        // Ẩn tất cả panel
        if (mainMenuPanel != null) mainMenuPanel.style.display = DisplayStyle.None;
        if (onlineMenuPanel != null) onlineMenuPanel.style.display = DisplayStyle.None;
        if (connectingPanel != null) connectingPanel.style.display = DisplayStyle.None;
        if (settingsPanel != null) settingsPanel.style.display = DisplayStyle.None;
        if (loginPanel != null) loginPanel.style.display = DisplayStyle.None;
        if (leaderboardPanel != null) leaderboardPanel.style.display = DisplayStyle.None;

        // Hiện panel mong muốn
        if (panel != null)
        {
            panel.style.display = DisplayStyle.Flex;
        }
    }

    private void StartQuickMatch()
    {
        ShowPanel(connectingPanel);
        if (connectingStatusLabel != null)
        {
            connectingStatusLabel.text = "Connecting...";
        }

        var networkManager = FindFirstObjectByType<FusionNetworkManager>();
        if (networkManager != null)
        {
            networkManager.QuickMatch();
        }
        else
        {
            Debug.LogError("FusionNetworkManager not found in scene!");
            if (connectingStatusLabel != null)
            {
                connectingStatusLabel.text = "Error: Network Manager not found!";
            }
        }
    }

    private async void CancelConnection()
    {
        ShowPanel(mainMenuPanel);
        var networkManager = FindFirstObjectByType<FusionNetworkManager>();
        if (networkManager != null && networkManager.Runner != null)
        {
            await networkManager.Runner.Shutdown();
        }
    }

        private void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
