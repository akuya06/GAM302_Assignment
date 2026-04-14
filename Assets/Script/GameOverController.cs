using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections;

/// <summary>
/// Quản lý màn hình Game Over và xử lý restart/main menu cho cả chế độ solo và online.
/// Online: tất cả players phải bấm restart, nếu đợi quá 15 giây thì tự về main menu.
/// Solo: restart/main menu hoạt động ngay lập tức.
/// </summary>
public class GameOverController : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;
    [SerializeField] private Text statusText;
    [SerializeField] private Text countdownText;

    [Header("Settings")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField] private float onlineTimeout = 15f;

    private bool isOnlineMode = false;
    private bool hasClickedRestart = false;
    private bool isWaitingForOthers = false;
    private bool hasBoundNetworkEvents = false;
    private bool allPlayersDefeated = false;
    private Coroutine timeoutCoroutine;

    // Singleton để dễ truy cập từ PlayerHealth
    public static GameOverController Instance { get; private set; }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        // Kiểm tra chế độ chơi (online hay solo)
        RefreshOnlineMode();

        // Ẩn panel khi bắt đầu
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }

        // Đăng ký sự kiện cho các nút
        if (restartButton != null)
        {
            restartButton.onClick.AddListener(OnRestartClicked);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.AddListener(OnMainMenuClicked);
        }

        TryBindNetworkEvents();
    }

    private void Update()
    {
        if (!hasBoundNetworkEvents)
        {
            RefreshOnlineMode();
            TryBindNetworkEvents();
        }

        if (isOnlineMode && !allPlayersDefeated && AreAllPlayersDefeatedSafely())
        {
            OnAllPlayersDefeated();
        }
    }

    private void OnDestroy()
    {
        if (restartButton != null)
        {
            restartButton.onClick.RemoveListener(OnRestartClicked);
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
        }

        UnbindNetworkEvents();

        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Hiển thị màn hình Game Over
    /// </summary>
    public void ShowGameOver()
    {
        ShowGameOverInternal(false);
    }

    public void NotifyLocalPlayerDefeated()
    {
        RefreshOnlineMode();
        TryBindNetworkEvents();

        if (!isOnlineMode)
        {
            ShowGameOverInternal(false);
            return;
        }

        var restartManager = GetRestartManager();
        if (restartManager != null && restartManager.CanReadNetworkState)
        {
            restartManager.ReportLocalPlayerDefeated();
        }

        if (AreAllPlayersDefeatedSafely())
        {
            OnAllPlayersDefeated();
            return;
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }
    }

    private void ShowGameOverInternal(bool forcedFromAllDefeated)
    {
        RefreshOnlineMode();
        TryBindNetworkEvents();

        if (isOnlineMode)
        {
            bool managerSaysAllDefeated = AreAllPlayersDefeatedSafely();
            if (!forcedFromAllDefeated && !managerSaysAllDefeated)
            {
                return;
            }

            allPlayersDefeated = true;
        }

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
        }

        hasClickedRestart = false;
        isWaitingForOthers = false;

        if (restartButton != null)
        {
            restartButton.interactable = true;
        }

        // Mở khóa chuột
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        NetworkLeaderboardManager leaderboardManager = NetworkLeaderboardManager.Instance;
        if (leaderboardManager != null)
        {
            leaderboardManager.SubmitLocalResultIfNeeded();
            leaderboardManager.RefreshLeaderboardUI();
        }

        if (PlayFabManager.Instance != null && PlayFabManager.Instance.IsLoggedIn)
        {
            PlayFabManager.Instance.SubmitCurrentRunStats((success, message) =>
            {
                if (!success)
                {
                    Debug.LogWarning("PlayFab submit failed: " + message);
                }
            });
        }

        // Hiển thị trạng thái phù hợp
        if (isOnlineMode)
        {
            UpdateStatusText("Tat ca da thua. Bam Restart de san sang cho van moi.");

            if (timeoutCoroutine != null)
            {
                StopCoroutine(timeoutCoroutine);
            }
            timeoutCoroutine = StartCoroutine(OnlineTimeoutCoroutine());
        }
        else
        {
            UpdateStatusText("Bấm Restart để chơi lại hoặc Main Menu để về menu chính");
            if (countdownText != null) countdownText.text = "";
        }
    }

    /// <summary>
    /// Ẩn màn hình Game Over
    /// </summary>
    public void HideGameOver()
    {
        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(false);
        }

        if (timeoutCoroutine != null)
        {
            StopCoroutine(timeoutCoroutine);
            timeoutCoroutine = null;
        }

        if (countdownText != null)
        {
            countdownText.text = "";
        }

        isWaitingForOthers = false;
    }

    private void OnRestartClicked()
    {
        if (isOnlineMode)
        {
            HandleOnlineRestart();
        }
        else
        {
            HandleSoloRestart();
        }
    }

    private void OnMainMenuClicked()
    {
        if (isOnlineMode)
        {
            HandleOnlineMainMenu();
        }
        else
        {
            HandleSoloMainMenu();
        }
    }

    #region Solo Mode

    private void HandleSoloRestart()
    {
        Time.timeScale = 1f;
        var currentScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(currentScene.name);
    }

    private void HandleSoloMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    #endregion

    #region Online Mode

    private void HandleOnlineRestart()
    {
        if (hasClickedRestart) return;
        if (!allPlayersDefeated) return;

        hasClickedRestart = true;
        isWaitingForOthers = true;

        // Thông báo cho server biết player này đã sẵn sàng restart
        var restartManager = GetRestartManager();
        if (restartManager != null)
        {
            restartManager.RequestRestart();
        }

        // Disable nút restart sau khi đã bấm
        if (restartButton != null)
        {
            restartButton.interactable = false;
        }

        UpdateStatusText("Đang chờ các người chơi khác...");
    }

    private async void HandleOnlineMainMenu()
    {
        // Ngắt kết nối mạng trước khi về main menu
        if (FusionNetworkManager.Instance != null && FusionNetworkManager.Instance.Runner != null)
        {
            await FusionNetworkManager.Instance.Runner.Shutdown();
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private IEnumerator OnlineTimeoutCoroutine()
    {
        float remainingTime = onlineTimeout;

        while (remainingTime > 0)
        {
            if (countdownText != null)
            {
                countdownText.text = $"Chon restart trong: {Mathf.CeilToInt(remainingTime)}s";
            }

            yield return new WaitForSecondsRealtime(1f);
            remainingTime -= 1f;
        }

        if (hasClickedRestart)
        {
            UpdateStatusText("Khong du nguoi san sang. Dang vao phong moi...");
            yield return new WaitForSecondsRealtime(0.5f);
            BeginRematchForReadyPlayer();
            yield break;
        }

        UpdateStatusText("Ban khong san sang. Dang ve Main Menu...");

        yield return new WaitForSecondsRealtime(0.5f);

        HandleOnlineMainMenu();
    }

    private void OnAllPlayersReadyToRestart()
    {
        // Tất cả players đã sẵn sàng - restart game
        if (timeoutCoroutine != null)
        {
            StopCoroutine(timeoutCoroutine);
            timeoutCoroutine = null;
        }

        UpdateStatusText("Tất cả người chơi đã sẵn sàng! Đang khởi động lại...");

        if (countdownText != null)
        {
            countdownText.text = "";
        }

        // Delay nhỏ trước khi restart
        StartCoroutine(DelayedRestart());
    }

    private IEnumerator DelayedRestart()
    {
        yield return new WaitForSecondsRealtime(1f);

        Time.timeScale = 1f;
        var currentScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(currentScene.name);
    }

    private void UpdateWaitingStatus(int readyCount, int totalCount)
    {
        if (isWaitingForOthers)
        {
            UpdateStatusText($"Đang chờ: {readyCount}/{totalCount} người chơi đã sẵn sàng");
        }
    }

    private void OnAllPlayersDefeated()
    {
        allPlayersDefeated = true;
        ShowGameOverInternal(true);
    }

    private bool AreAllPlayersDefeatedSafely()
    {
        var restartManager = GetRestartManager();
        if (restartManager != null && restartManager.CanReadNetworkState)
        {
            return restartManager.AreAllPlayersDefeated();
        }

        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            return false;
        }

        var players = gameManager.GetNetworkPlayers();
        if (players.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < players.Count; i++)
        {
            NetworkPlayer player = players[i];
            if (player == null || player.Object == null)
            {
                continue;
            }

            if (player.Health > 0 && !player.IsDeadState)
            {
                return false;
            }
        }

        return true;
    }

    private void BeginRematchForReadyPlayer()
    {
        HideGameOver();

        var networkManager = FusionNetworkManager.Instance;
        if (networkManager == null)
        {
            HandleOnlineMainMenu();
            return;
        }

        string baseSessionName = networkManager.quickMatchSessionName;
        if (networkManager.Runner != null)
        {
            string currentSessionName = networkManager.Runner.SessionInfo.Name;
            if (!string.IsNullOrWhiteSpace(currentSessionName))
            {
                baseSessionName = currentSessionName;
            }
        }

        string roomName = baseSessionName + "_Rematch";
        networkManager.QuickMatchInRoom(roomName);
    }

    private void RefreshOnlineMode()
    {
        var networkManager = FusionNetworkManager.Instance;
        if (networkManager != null && networkManager.Runner != null && networkManager.Runner.IsRunning)
        {
            isOnlineMode = true;
            return;
        }

        var runner = FindFirstObjectByType<Fusion.NetworkRunner>();
        isOnlineMode = runner != null && runner.IsRunning;
    }

    private void TryBindNetworkEvents()
    {
        if (!isOnlineMode || hasBoundNetworkEvents)
        {
            return;
        }

        var restartManager = GetRestartManager();
        if (restartManager == null)
        {
            return;
        }

        restartManager.OnAllPlayersReady += OnAllPlayersReadyToRestart;
        restartManager.OnPlayerCountUpdate += UpdateWaitingStatus;
        restartManager.OnAllPlayersDefeated += OnAllPlayersDefeated;
        hasBoundNetworkEvents = true;
    }

    private void UnbindNetworkEvents()
    {
        if (!hasBoundNetworkEvents)
        {
            return;
        }

        var restartManager = GetRestartManager();
        if (restartManager != null)
        {
            restartManager.OnAllPlayersReady -= OnAllPlayersReadyToRestart;
            restartManager.OnPlayerCountUpdate -= UpdateWaitingStatus;
            restartManager.OnAllPlayersDefeated -= OnAllPlayersDefeated;
        }

        hasBoundNetworkEvents = false;
    }

    private static NetworkRestartManager GetRestartManager()
    {
        NetworkRestartManager manager = NetworkRestartManager.Instance;
        if (manager != null)
        {
            return manager;
        }

        return FindFirstObjectByType<NetworkRestartManager>();
    }

    #endregion

    private void UpdateStatusText(string text)
    {
        if (statusText != null)
        {
            statusText.text = text;
        }
    }
}
