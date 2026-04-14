using System;
using System.Collections.Generic;
using PlayFab;
using PlayFab.ClientModels;
using UnityEngine;

public class PlayFabManager : MonoBehaviour
{
    [Serializable]
    public class LeaderboardEntryData
    {
        public int Rank;
        public string DisplayName;
        public int Score;
        public int Kills;
        public int Waves;
        public string PlayFabId;
        public bool IsLocalPlayer;
    }

    public static PlayFabManager Instance { get; private set; }

    [Header("PlayFab")]
    [SerializeField] private string titleId = "";
    [SerializeField] private string fallbackTitleId = "1F42F1";
    [SerializeField] private bool autoLoginOnStart = true;
    [SerializeField] private bool createAccountIfMissing = true;

    [Header("Statistics")]
    [SerializeField] private string scoreStatisticName = "ZombieHighScore";
    [SerializeField] private string killsStatisticName = "ZombieKills";
    [SerializeField] private string wavesStatisticName = "ZombieWaves";
    [SerializeField] private int defaultLeaderboardCount = 20;

    public bool IsLoggedIn { get; private set; }
    public string PlayFabId { get; private set; }
    public string DisplayName { get; private set; }
    public string CurrentTitleId => PlayFabSettings.staticSettings.TitleId;
    public string ScoreStatisticName => scoreStatisticName;

    public event Action<bool, string> OnLoginStateChanged;

    private const string SavedCustomIdKey = "PlayFabCustomId";
    private const string SavedDisplayNameKey = "PlayFabDisplayName";
    private const string SavedTitleIdKey = "PlayFabTitleId";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null)
        {
            return;
        }

        PlayFabManager existing = FindFirstObjectByType<PlayFabManager>();
        if (existing != null)
        {
            return;
        }

        GameObject go = new GameObject("PlayFabManager");
        go.AddComponent<PlayFabManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        InitializeTitleId();
    }

    private void Start()
    {
        if (!autoLoginOnStart)
        {
            return;
        }

        string savedCustomId = PlayerPrefs.GetString(SavedCustomIdKey, string.Empty);
        string savedDisplayName = PlayerPrefs.GetString(SavedDisplayNameKey, string.Empty);
        if (string.IsNullOrWhiteSpace(savedDisplayName))
        {
            savedDisplayName = PlayerPrefs.GetString("PlayerName", string.Empty);
        }

        // Auto-create/sign-in guest account so first-time players can view global leaderboard immediately.
        Login(savedCustomId, savedDisplayName, null);
    }

    public string GetSavedCustomId()
    {
        return PlayerPrefs.GetString(SavedCustomIdKey, string.Empty);
    }

    public string GetSavedDisplayName()
    {
        return PlayerPrefs.GetString(SavedDisplayNameKey, string.Empty);
    }

    public void ConfigureTitleId(string configuredTitleId, bool overwrite = false)
    {
        if (string.IsNullOrWhiteSpace(configuredTitleId))
        {
            return;
        }

        if (!overwrite && !string.IsNullOrWhiteSpace(PlayFabSettings.staticSettings.TitleId))
        {
            return;
        }

        string normalized = configuredTitleId.Trim().ToUpperInvariant();
        titleId = normalized;
        PlayFabSettings.staticSettings.TitleId = normalized;
        PlayerPrefs.SetString(SavedTitleIdKey, normalized);
        PlayerPrefs.Save();
    }

    public void Login(string customId, string displayName, Action<bool, string> callback)
    {
        customId = ResolveCustomId(customId);

        EnsureTitleIdReady();
        if (string.IsNullOrWhiteSpace(PlayFabSettings.staticSettings.TitleId))
        {
            const string titleError = "Dang nhap that bai: Chua cau hinh PlayFab TitleId";
            callback?.Invoke(false, titleError);
            OnLoginStateChanged?.Invoke(false, titleError);
            return;
        }

        LoginWithCustomIDRequest request = new LoginWithCustomIDRequest
        {
            CustomId = customId,
            CreateAccount = createAccountIfMissing,
            InfoRequestParameters = new GetPlayerCombinedInfoRequestParams
            {
                GetPlayerProfile = true
            }
        };

        PlayFabClientAPI.LoginWithCustomID(request,
            result =>
            {
                IsLoggedIn = true;
                PlayFabId = result.PlayFabId;
                DisplayName = ReadDisplayName(result);

                PlayerPrefs.SetString(SavedCustomIdKey, customId);
                if (!string.IsNullOrWhiteSpace(displayName))
                {
                    PlayerPrefs.SetString(SavedDisplayNameKey, displayName.Trim());
                }
                else if (!string.IsNullOrWhiteSpace(DisplayName))
                {
                    PlayerPrefs.SetString(SavedDisplayNameKey, DisplayName);
                }
                PlayerPrefs.Save();

                if (!string.IsNullOrWhiteSpace(displayName) && !string.Equals(displayName.Trim(), DisplayName, StringComparison.Ordinal))
                {
                    UpdateDisplayName(displayName.Trim(), success =>
                    {
                        string message = success
                            ? "Dang nhap PlayFab thanh cong"
                            : "Dang nhap thanh cong nhung cap nhat ten that bai";

                        callback?.Invoke(true, message);
                        OnLoginStateChanged?.Invoke(true, message);
                    });
                    return;
                }

                const string okMessage = "Dang nhap PlayFab thanh cong";
                callback?.Invoke(true, okMessage);
                OnLoginStateChanged?.Invoke(true, okMessage);
            },
            error =>
            {
                IsLoggedIn = false;
                PlayFabId = string.Empty;
                string errorMessage = "Dang nhap that bai: " + error.GenerateErrorReport();
                callback?.Invoke(false, errorMessage);
                OnLoginStateChanged?.Invoke(false, errorMessage);
            });
    }

    public void SubmitCurrentRunStats(Action<bool, string> callback)
    {
        int kills = GameManager.Instance != null ? GameManager.Instance.GetKillCount() : 0;
        int waves = GameManager.Instance != null ? GameManager.Instance.GetCurrentWave() : 0;
        int score = kills * 100 + waves * 250;

        SubmitStats(score, kills, waves, callback);
    }

    public void SubmitStats(int score, int kills, int waves, Action<bool, string> callback)
    {
        if (!IsLoggedIn)
        {
            callback?.Invoke(false, "Chua dang nhap PlayFab");
            return;
        }

        int safeScore = Mathf.Max(0, score);
        int safeKills = Mathf.Max(0, kills);
        int safeWaves = Mathf.Max(0, waves);

        GetPlayerStatisticsRequest currentStatsRequest = new GetPlayerStatisticsRequest
        {
            StatisticNames = new List<string> { scoreStatisticName }
        };

        PlayFabClientAPI.GetPlayerStatistics(currentStatsRequest,
            result =>
            {
                int currentBestScore = ExtractStatisticValue(result != null ? result.Statistics : null, scoreStatisticName);
                if (safeScore <= currentBestScore)
                {
                    callback?.Invoke(true, "Khong vuot ky luc. Da giu diem cao nhat tren leaderboard");
                    return;
                }

                SubmitRecordStats(safeScore, safeKills, safeWaves, callback);
            },
            _ =>
            {
                // Fallback upload to avoid losing this run when reading existing stats fails.
                SubmitRecordStats(safeScore, safeKills, safeWaves, callback);
            });
    }

    private void SubmitRecordStats(int score, int kills, int waves, Action<bool, string> callback)
    {

        List<StatisticUpdate> updates = new List<StatisticUpdate>
        {
            new StatisticUpdate { StatisticName = scoreStatisticName, Value = score },
            new StatisticUpdate { StatisticName = killsStatisticName, Value = kills },
            new StatisticUpdate { StatisticName = wavesStatisticName, Value = waves }
        };

        UpdatePlayerStatisticsRequest request = new UpdatePlayerStatisticsRequest
        {
            Statistics = updates
        };

        PlayFabClientAPI.UpdatePlayerStatistics(request,
            _ => callback?.Invoke(true, "Da cap nhat diem len PlayFab"),
            error => callback?.Invoke(false, "Cap nhat diem that bai: " + error.ErrorMessage));
    }

    public void GetLeaderboard(Action<List<LeaderboardEntryData>, string> callback, int maxResults = -1)
    {
        if (!IsLoggedIn)
        {
            callback?.Invoke(new List<LeaderboardEntryData>(), "Chua dang nhap PlayFab");
            return;
        }

        int takeCount = maxResults > 0 ? maxResults : defaultLeaderboardCount;

        GetLeaderboardRequest request = new GetLeaderboardRequest
        {
            StatisticName = scoreStatisticName,
            StartPosition = 0,
            MaxResultsCount = Mathf.Clamp(takeCount, 1, 100),
            ProfileConstraints = new PlayerProfileViewConstraints
            {
                ShowDisplayName = true,
                ShowStatistics = true
            }
        };

        PlayFabClientAPI.GetLeaderboard(request,
            result =>
            {
                List<LeaderboardEntryData> rows = new List<LeaderboardEntryData>();
                if (result.Leaderboard != null)
                {
                    for (int i = 0; i < result.Leaderboard.Count; i++)
                    {
                        PlayerLeaderboardEntry entry = result.Leaderboard[i];
                        string resolvedName = ResolveEntryName(entry);

                        rows.Add(new LeaderboardEntryData
                        {
                            Rank = entry.Position + 1,
                            DisplayName = resolvedName,
                            Score = entry.StatValue,
                            Kills = ExtractProfileStatisticValue(entry.Profile, killsStatisticName),
                            Waves = ExtractProfileStatisticValue(entry.Profile, wavesStatisticName),
                            PlayFabId = entry.PlayFabId,
                            IsLocalPlayer = !string.IsNullOrWhiteSpace(PlayFabId) && string.Equals(entry.PlayFabId, PlayFabId, StringComparison.Ordinal)
                        });
                    }
                }

                callback?.Invoke(rows, "OK");
            },
            error => callback?.Invoke(new List<LeaderboardEntryData>(), "Lay leaderboard that bai: " + error.ErrorMessage));
    }

    private void EnsureTitleIdReady()
    {
        if (!string.IsNullOrWhiteSpace(PlayFabSettings.staticSettings.TitleId))
        {
            return;
        }

        InitializeTitleId();
    }

    private string ResolveCustomId(string preferredCustomId)
    {
        string resolved = preferredCustomId;
        if (string.IsNullOrWhiteSpace(resolved))
        {
            resolved = PlayerPrefs.GetString(SavedCustomIdKey, string.Empty);
        }

        if (string.IsNullOrWhiteSpace(resolved))
        {
            resolved = SystemInfo.deviceUniqueIdentifier;
        }

        if (string.IsNullOrWhiteSpace(resolved) || string.Equals(resolved, "unknown", StringComparison.OrdinalIgnoreCase))
        {
            resolved = Guid.NewGuid().ToString("N");
        }

        resolved = resolved.Trim();
        PlayerPrefs.SetString(SavedCustomIdKey, resolved);
        PlayerPrefs.Save();
        return resolved;
    }

    private void InitializeTitleId()
    {
        string resolvedTitleId = string.Empty;

        if (!string.IsNullOrWhiteSpace(titleId))
        {
            resolvedTitleId = titleId.Trim();
        }
        else
        {
            string fromPrefs = PlayerPrefs.GetString(SavedTitleIdKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(fromPrefs))
            {
                resolvedTitleId = fromPrefs.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(PlayFabSettings.staticSettings.TitleId))
            {
                resolvedTitleId = PlayFabSettings.staticSettings.TitleId.Trim();
            }
            else if (!string.IsNullOrWhiteSpace(fallbackTitleId))
            {
                resolvedTitleId = fallbackTitleId.Trim();
            }
        }

        if (!string.IsNullOrWhiteSpace(resolvedTitleId))
        {
            PlayFabSettings.staticSettings.TitleId = resolvedTitleId;
            PlayerPrefs.SetString(SavedTitleIdKey, resolvedTitleId);
            PlayerPrefs.Save();
        }
    }

    private void UpdateDisplayName(string newDisplayName, Action<bool> callback)
    {
        UpdateUserTitleDisplayNameRequest request = new UpdateUserTitleDisplayNameRequest
        {
            DisplayName = newDisplayName
        };

        PlayFabClientAPI.UpdateUserTitleDisplayName(request,
            result =>
            {
                DisplayName = result.DisplayName;
                PlayerPrefs.SetString(SavedDisplayNameKey, DisplayName);
                PlayerPrefs.Save();
                callback?.Invoke(true);
            },
            _ => callback?.Invoke(false));
    }

    private static string ReadDisplayName(LoginResult result)
    {
        if (result != null && result.InfoResultPayload != null && result.InfoResultPayload.PlayerProfile != null)
        {
            string profileName = result.InfoResultPayload.PlayerProfile.DisplayName;
            if (!string.IsNullOrWhiteSpace(profileName))
            {
                return profileName;
            }
        }

        return string.Empty;
    }

    private static string ResolveEntryName(PlayerLeaderboardEntry entry)
    {
        if (!string.IsNullOrWhiteSpace(entry.DisplayName))
        {
            return entry.DisplayName;
        }

        if (entry.Profile != null && !string.IsNullOrWhiteSpace(entry.Profile.DisplayName))
        {
            return entry.Profile.DisplayName;
        }

        if (string.IsNullOrWhiteSpace(entry.PlayFabId))
        {
            return "Unknown";
        }

        return "Player " + entry.PlayFabId.Substring(0, Mathf.Min(6, entry.PlayFabId.Length));
    }

    private static int ExtractStatisticValue(List<StatisticValue> statistics, string statisticName)
    {
        if (statistics == null || string.IsNullOrWhiteSpace(statisticName))
        {
            return 0;
        }

        for (int i = 0; i < statistics.Count; i++)
        {
            StatisticValue statistic = statistics[i];
            if (statistic == null || string.IsNullOrWhiteSpace(statistic.StatisticName))
            {
                continue;
            }

            if (string.Equals(statistic.StatisticName, statisticName, StringComparison.OrdinalIgnoreCase))
            {
                return Mathf.Max(0, statistic.Value);
            }
        }

        return 0;
    }

    private static int ExtractProfileStatisticValue(PlayerProfileModel profile, string statisticName)
    {
        if (profile == null || profile.Statistics == null || string.IsNullOrWhiteSpace(statisticName))
        {
            return 0;
        }

        for (int i = 0; i < profile.Statistics.Count; i++)
        {
            StatisticModel statistic = profile.Statistics[i];
            if (statistic == null || string.IsNullOrWhiteSpace(statistic.Name))
            {
                continue;
            }

            if (string.Equals(statistic.Name, statisticName, StringComparison.OrdinalIgnoreCase))
            {
                return Mathf.Max(0, statistic.Value);
            }
        }

        return 0;
    }
}
