using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(NetworkObject))]
public class NetworkLeaderboardManager : NetworkBehaviour
{
    private const string LeaderboardEnabledKey = "ShowLeaderboard";

    private struct LeaderboardRow
    {
        public string Name;
        public int Score;
        public int Kills;
        public int Waves;
    }

    public static NetworkLeaderboardManager Instance { get; private set; }

    [Header("UI")]
    [SerializeField] private GameObject leaderboardPanel;
    [SerializeField] private Text leaderboardText;

    [Header("Scoring")]
    [SerializeField] private int scorePerKill = 100;
    [SerializeField] private int scorePerWave = 250;

    [Networked, Capacity(16)]
    private NetworkDictionary<PlayerRef, int> SubmittedKills => default;

    [Networked, Capacity(16)]
    private NetworkDictionary<PlayerRef, int> SubmittedWaves => default;

    [Networked, Capacity(16)]
    private NetworkDictionary<PlayerRef, int> SubmittedScore => default;

    private bool _localSubmitted;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        bool enabled = IsLeaderboardEnabled();
        if (leaderboardPanel != null)
        {
            leaderboardPanel.SetActive(enabled);
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    public override void Spawned()
    {
        _localSubmitted = false;

        if (Object.HasStateAuthority)
        {
            SubmittedKills.Clear();
            SubmittedWaves.Clear();
            SubmittedScore.Clear();
        }
    }

    public void SubmitLocalResultIfNeeded()
    {
        if (_localSubmitted)
        {
            return;
        }

        if (Runner == null || !Runner.IsRunning)
        {
            return;
        }

        int kills = GameManager.Instance != null ? GameManager.Instance.GetKillCount() : 0;
        int waves = GameManager.Instance != null ? GameManager.Instance.GetCurrentWave() : 0;
        int score = kills * scorePerKill + waves * scorePerWave;

        RPC_SubmitStats(Runner.LocalPlayer, kills, waves, score);
        _localSubmitted = true;
    }

    public void ToggleLeaderboardVisible(bool enabled)
    {
        PlayerPrefs.SetInt(LeaderboardEnabledKey, enabled ? 1 : 0);
        PlayerPrefs.Save();

        if (leaderboardPanel != null)
        {
            leaderboardPanel.SetActive(enabled);
        }

        if (enabled)
        {
            RefreshLeaderboardUI();
        }
    }

    public bool IsLeaderboardEnabled()
    {
        return PlayerPrefs.GetInt(LeaderboardEnabledKey, 1) == 1;
    }

    public void RefreshLeaderboardUI()
    {
        if (leaderboardText == null)
        {
            return;
        }

        List<LeaderboardRow> rows = BuildRows();
        rows.Sort((a, b) =>
        {
            int scoreCompare = b.Score.CompareTo(a.Score);
            if (scoreCompare != 0)
            {
                return scoreCompare;
            }

            int waveCompare = b.Waves.CompareTo(a.Waves);
            if (waveCompare != 0)
            {
                return waveCompare;
            }

            return b.Kills.CompareTo(a.Kills);
        });

        System.Text.StringBuilder builder = new System.Text.StringBuilder();
        builder.AppendLine("Leaderboard");

        for (int i = 0; i < rows.Count; i++)
        {
            LeaderboardRow row = rows[i];
            builder.AppendLine($"{i + 1}. {row.Name} | Score: {row.Score} | K: {row.Kills} | W: {row.Waves}");
        }

        if (rows.Count == 0)
        {
            builder.AppendLine("No entries yet.");
        }

        leaderboardText.text = builder.ToString();
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_SubmitStats(PlayerRef player, int kills, int waves, int score)
    {
        SetOrAddValue(SubmittedKills, player, kills);
        SetOrAddValue(SubmittedWaves, player, waves);
        SetOrAddValue(SubmittedScore, player, score);

        RPC_RefreshLeaderboard();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_RefreshLeaderboard()
    {
        if (!IsLeaderboardEnabled())
        {
            return;
        }

        RefreshLeaderboardUI();
    }

    private List<LeaderboardRow> BuildRows()
    {
        List<LeaderboardRow> rows = new List<LeaderboardRow>();

        if (Runner == null)
        {
            return rows;
        }

        foreach (PlayerRef player in Runner.ActivePlayers)
        {
            int kills = TryGetDictionaryValue(SubmittedKills, player, 0);
            int waves = TryGetDictionaryValue(SubmittedWaves, player, 0);
            int score = TryGetDictionaryValue(SubmittedScore, player, kills * scorePerKill + waves * scorePerWave);

            string playerName = $"Player {player.PlayerId}";
            NetworkObject playerObj = Runner.GetPlayerObject(player);
            if (playerObj != null)
            {
                NetworkPlayer networkPlayer = playerObj.GetComponent<NetworkPlayer>();
                if (networkPlayer != null)
                {
                    string parsedName = networkPlayer.PlayerName.ToString();
                    if (!string.IsNullOrWhiteSpace(parsedName))
                    {
                        playerName = parsedName;
                    }
                }
            }

            rows.Add(new LeaderboardRow
            {
                Name = playerName,
                Kills = kills,
                Waves = waves,
                Score = score
            });
        }

        return rows;
    }

    private static void SetOrAddValue(NetworkDictionary<PlayerRef, int> dictionary, PlayerRef key, int value)
    {
        if (dictionary.ContainsKey(key))
        {
            dictionary.Set(key, value);
        }
        else
        {
            dictionary.Add(key, value);
        }
    }

    private static int TryGetDictionaryValue(NetworkDictionary<PlayerRef, int> dictionary, PlayerRef key, int fallback)
    {
        foreach (var pair in dictionary)
        {
            if (pair.Key == key)
            {
                return pair.Value;
            }
        }

        return fallback;
    }
}
