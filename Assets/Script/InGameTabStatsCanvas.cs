using System.Collections.Generic;
using System;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class InGameTabStatsCanvas : MonoBehaviour
{
    [SerializeField] private KeyCode holdKey = KeyCode.Tab;
    [SerializeField] private float refreshInterval = 0.2f;
    [SerializeField] private string fallbackGameSceneName = "Game";

    private static InGameTabStatsCanvas _instance;

    private Canvas _canvas;
    private GameObject _panel;
    private Image _panelImage;
    private Text _headerText;
    private Text _bodyText;
    private float _refreshTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (_instance != null)
        {
            return;
        }

        GameObject go = new GameObject("InGameTabStatsCanvas");
        _instance = go.AddComponent<InGameTabStatsCanvas>();
    }

    private void Awake()
    {
        if (_instance != null && _instance != this)
        {
            Destroy(gameObject);
            return;
        }

        _instance = this;
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;
        BuildCanvas();
        EvaluateSceneVisibility();
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (_instance == this)
        {
            _instance = null;
        }
    }

    private void OnDisable()
    {
        // Fail-safe: if this component is disabled by inspector/runtime, never leave overlay visible.
        if (_canvas != null)
        {
            _canvas.enabled = false;
        }

        SetPanelVisible(false);
    }

    private void Update()
    {
        if (_panel == null)
        {
            return;
        }

        bool canShow = CanShowInCurrentState();
        if (!canShow)
        {
            if (_canvas != null)
            {
                _canvas.enabled = false;
            }

            SetPanelVisible(false);
            return;
        }

        if (_canvas != null && !_canvas.enabled)
        {
            _canvas.enabled = true;
        }

        bool shouldShow = Input.GetKey(holdKey);
        if (_panel.activeSelf != shouldShow)
        {
            SetPanelVisible(shouldShow);
            _refreshTimer = 0f;
        }

        if (!shouldShow)
        {
            return;
        }

        _refreshTimer -= Time.unscaledDeltaTime;
        if (_refreshTimer <= 0f)
        {
            RefreshStatsText();
            _refreshTimer = refreshInterval;
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EvaluateSceneVisibility();
    }

    private void EvaluateSceneVisibility()
    {
        bool isGameplay = CanShowInCurrentState();
        if (_canvas != null)
        {
            _canvas.enabled = isGameplay;
        }

        if (_panel != null)
        {
            SetPanelVisible(false);
        }
    }

    private bool CanShowInCurrentState()
    {
        Scene active = SceneManager.GetActiveScene();
        string expectedGameSceneName = ResolveGameSceneName();
        if (!string.Equals(active.name, expectedGameSceneName, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        FusionNetworkManager networkManager = FusionNetworkManager.Instance;
        if (networkManager == null || networkManager.Runner == null || !networkManager.Runner.IsRunning)
        {
            return false;
        }

        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            return false;
        }

        return gm.GetNetworkPlayerCount() > 0;
    }

    private string ResolveGameSceneName()
    {
        FusionNetworkManager networkManager = FusionNetworkManager.Instance;
        if (networkManager != null && !string.IsNullOrWhiteSpace(networkManager.gameSceneName))
        {
            return networkManager.gameSceneName;
        }

        return fallbackGameSceneName;
    }

    private void BuildCanvas()
    {
        GameObject canvasObject = new GameObject("TabStatsCanvas");
        canvasObject.transform.SetParent(transform, false);

        _canvas = canvasObject.AddComponent<Canvas>();
        _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _canvas.sortingOrder = 600;
        _canvas.enabled = false;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        _panel = new GameObject("Panel");
        _panel.transform.SetParent(canvasObject.transform, false);

        _panelImage = _panel.AddComponent<Image>();
        _panelImage.color = new Color(0f, 0f, 0f, 0f);

        RectTransform panelRect = _panel.GetComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 1f);
        panelRect.anchorMax = new Vector2(0.5f, 1f);
        panelRect.pivot = new Vector2(0.5f, 1f);
        panelRect.anchoredPosition = new Vector2(0f, -22f);
        panelRect.sizeDelta = new Vector2(820f, 360f);

        _headerText = CreateText("Header", _panel.transform, 24, TextAnchor.UpperCenter, FontStyle.Bold);
        RectTransform headerRect = _headerText.GetComponent<RectTransform>();
        headerRect.anchorMin = new Vector2(0f, 1f);
        headerRect.anchorMax = new Vector2(1f, 1f);
        headerRect.pivot = new Vector2(0.5f, 1f);
        headerRect.anchoredPosition = new Vector2(0f, -16f);
        headerRect.sizeDelta = new Vector2(0f, 40f);

        _bodyText = CreateText("Body", _panel.transform, 20, TextAnchor.UpperLeft, FontStyle.Normal);
        RectTransform bodyRect = _bodyText.GetComponent<RectTransform>();
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 1f);
        bodyRect.pivot = new Vector2(0.5f, 1f);
        bodyRect.offsetMin = new Vector2(24f, 20f);
        bodyRect.offsetMax = new Vector2(-24f, -68f);

        SetPanelVisible(false);
    }

    private void SetPanelVisible(bool visible)
    {
        if (_panel == null)
        {
            return;
        }

        _panel.SetActive(visible);
        if (_panelImage != null)
        {
            _panelImage.color = visible
                ? new Color(0f, 0f, 0f, 0.72f)
                : new Color(0f, 0f, 0f, 0f);
        }
    }

    private static Text CreateText(string name, Transform parent, int fontSize, TextAnchor anchor, FontStyle style)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);

        Text text = go.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.fontSize = fontSize;
        text.alignment = anchor;
        text.fontStyle = style;
        text.horizontalOverflow = HorizontalWrapMode.Wrap;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.color = Color.white;
        text.text = string.Empty;

        return text;
    }

    private void RefreshStatsText()
    {
        if (_headerText == null || _bodyText == null)
        {
            return;
        }

        GameManager gm = GameManager.Instance;
        if (gm == null)
        {
            _headerText.text = "Match Stats";
            _bodyText.text = "GameManager not found.";
            return;
        }

        int currentWave = gm.GetCurrentWave();
        int totalKills = gm.GetKillCount();

        _headerText.text = "TAB - Match Stats";

        List<NetworkPlayer> networkPlayers = gm.GetNetworkPlayers();
        if (networkPlayers != null && networkPlayers.Count > 0)
        {
            networkPlayers.Sort((a, b) =>
            {
                if (a == null && b == null) return 0;
                if (a == null) return 1;
                if (b == null) return -1;

                int scoreCompare = b.Score.CompareTo(a.Score);
                if (scoreCompare != 0)
                {
                    return scoreCompare;
                }

                return b.Kills.CompareTo(a.Kills);
            });

            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            builder.AppendLine("Wave reached: " + currentWave + " | Total zombie kills: " + totalKills);
            builder.AppendLine("---------------------------------------------");

            int rank = 1;
            for (int i = 0; i < networkPlayers.Count; i++)
            {
                NetworkPlayer player = networkPlayers[i];
                if (player == null)
                {
                    continue;
                }

                string playerName = player.PlayerName.ToString();
                if (string.IsNullOrWhiteSpace(playerName))
                {
                    playerName = "Player " + rank;
                }

                builder.AppendLine(rank + ". " + playerName + " | W: " + player.WavesCleared + " | K: " + player.Kills);
                rank++;
            }

            if (rank == 1)
            {
                builder.AppendLine("No active player data.");
            }

            _bodyText.text = builder.ToString();
            return;
        }

        _bodyText.text =
            "Wave reached: " + currentWave + "\n" +
            "Zombie kills: " + totalKills + "\n" +
            "---------------------------------------------\n" +
            "Dang doi thong tin player trong room...";
    }
}
