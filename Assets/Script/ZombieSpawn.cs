using System.Collections;
using System.Collections.Generic;
using Fusion;
using UnityEngine;
using UnityEngine.UI;

public class ZombieSpawn : MonoBehaviour
{
    public GameObject zombiePrefab;
    [SerializeField] private NetworkObject zombieNetworkPrefab;
    public Transform baseCenter; // Gán vị trí trung tâm căn cứ trong Inspector
    public float spawnRadius = 30f; // Bán kính spawn quanh căn cứ
    public int zombieCount = 10;

    [Header("Quick Match Start")]
    [SerializeField] private bool requireMinimumPlayersInOnlineMode = true;
    [SerializeField] private int minimumPlayersToStart = 2;
    [SerializeField] private int startCountdownSeconds = 3;
    [SerializeField] private Text matchStatusText;

    [Header("Wave Settings")]
    [SerializeField] private bool autoSpawnNextWave = true;
    [SerializeField] private float delayBetweenWaves = 2f;
    [SerializeField] private int zombiesAddedPerWave = 2;

    private readonly List<GameObject> aliveZombies = new List<GameObject>();
    private int currentWave;
    private const float loopPollInterval = 0.5f;

    void Start()
    {
        currentWave = 0;

        if (baseCenter == null)
        {
            baseCenter = transform;
        }

        if (zombieNetworkPrefab == null && zombiePrefab != null)
        {
            zombieNetworkPrefab = zombiePrefab.GetComponent<NetworkObject>();
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetCurrentWave(0);
        }

        StartCoroutine(SpawnLoopCoroutine());
    }

    private IEnumerator SpawnLoopCoroutine()
    {
        while (true)
        {
            NetworkRunner runner = GetRunner();
            bool isOnline = runner != null && runner.IsRunning;
            if (requireMinimumPlayersInOnlineMode && !isOnline)
            {
                UpdateMatchStatus("Dang khoi tao ket noi...");
                yield return new WaitForSeconds(loopPollInterval);
                continue;
            }

            if (isOnline && !runner.IsSharedModeMasterClient)
            {
                UpdateMatchStatus("Dang doi host spawn wave...");
                yield return new WaitForSeconds(loopPollInterval);
                continue;
            }

            // Wait until enough players are present in online mode.
            while (!HasEnoughPlayersToStart())
            {
                NetworkRunner waitingRunner = GetRunner();
                if (waitingRunner != null && waitingRunner.IsRunning)
                {
                    int connectedPlayers = GetConnectedPlayerCount(waitingRunner);
                    int spawnedPlayers = GetSpawnedPlayerCount(waitingRunner);
                    if (connectedPlayers >= Mathf.Max(2, minimumPlayersToStart) && spawnedPlayers < Mathf.Max(2, minimumPlayersToStart))
                    {
                        UpdateMatchStatus("Da du nguoi, dang doi player spawn...");
                    }
                    else
                    {
                        UpdateMatchStatus($"Dang cho du {minimumPlayersToStart} nguoi de bat dau...");
                    }
                }
                else
                {
                    UpdateMatchStatus($"Dang cho du {minimumPlayersToStart} nguoi de bat dau...");
                }

                yield return new WaitForSeconds(loopPollInterval);
            }

            // Countdown 1,2,3 only when enough players are present.
            for (int count = 1; count <= startCountdownSeconds; count++)
            {
                if (!HasEnoughPlayersToStart())
                {
                    break;
                }

                UpdateMatchStatus(count.ToString());
                yield return new WaitForSeconds(1f);
            }

            if (!HasEnoughPlayersToStart())
            {
                continue;
            }

            SpawnWave();

            while (GetAliveZombieCount() > 0)
            {
                yield return new WaitForSeconds(loopPollInterval);
            }

            if (!autoSpawnNextWave)
            {
                UpdateMatchStatus("Da hoan thanh wave");
                yield break;
            }

            if (delayBetweenWaves > 0f)
            {
                UpdateMatchStatus("Wave tiep theo...");
                yield return new WaitForSeconds(delayBetweenWaves);
            }
        }
    }

    private void SpawnWave()
    {
        NetworkRunner runner = GetRunner();
        bool shouldUseNetworkSpawn = runner != null && runner.IsRunning;

        if (requireMinimumPlayersInOnlineMode && !shouldUseNetworkSpawn)
        {
            Debug.LogWarning("ZombieSpawn: Runner is not ready in online mode. Skip spawning to avoid local-only zombies.");
            return;
        }

        if (shouldUseNetworkSpawn && !runner.IsSharedModeMasterClient)
        {
            return;
        }

        currentWave++;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetCurrentWave(currentWave);
        }

        int currentWaveZombieCount = zombieCount + Mathf.Max(0, currentWave - 1) * Mathf.Max(0, zombiesAddedPerWave);
        aliveZombies.Clear();

        for (int i = 0; i < currentWaveZombieCount; i++)
        {
            Vector3 spawnPos = GetRandomPositionAroundBase();
            if (shouldUseNetworkSpawn)
            {
                if (zombieNetworkPrefab == null)
                {
                    Debug.LogError("ZombieSpawn: zombieNetworkPrefab is missing or zombiePrefab has no NetworkObject. Cannot sync zombie spawn.");
                    break;
                }

                NetworkObject zombieObject = runner.Spawn(zombieNetworkPrefab, spawnPos, Quaternion.identity, PlayerRef.None);
                if (zombieObject != null)
                {
                    aliveZombies.Add(zombieObject.gameObject);
                }
            }
            else
            {
                GameObject zombie = Instantiate(zombiePrefab, spawnPos, Quaternion.identity);
                if (zombie != null)
                {
                    aliveZombies.Add(zombie);
                }
            }
        }

        UpdateMatchStatus($"Wave {currentWave}");
    }

    private int GetAliveZombieCount()
    {
        int aliveCount = 0;
        for (int i = 0; i < aliveZombies.Count; i++)
        {
            if (aliveZombies[i] != null)
            {
                aliveCount++;
            }
        }

        return aliveCount;
    }

    private bool HasEnoughPlayersToStart()
    {
        if (!requireMinimumPlayersInOnlineMode)
        {
            return true;
        }

        NetworkRunner runner = GetRunner();
        if (runner == null || !runner.IsRunning)
        {
            return false;
        }

        int requiredPlayers = Mathf.Max(2, minimumPlayersToStart);
        int connectedPlayers = GetConnectedPlayerCount(runner);
        if (connectedPlayers < requiredPlayers)
        {
            return false;
        }

        int spawnedPlayers = GetSpawnedPlayerCount(runner);
        return spawnedPlayers >= requiredPlayers;
    }

    private int GetConnectedPlayerCount(NetworkRunner runner)
    {
        int connectedPlayers = 0;
        foreach (PlayerRef _ in runner.ActivePlayers)
        {
            connectedPlayers++;
        }

        return connectedPlayers;
    }

    private int GetSpawnedPlayerCount(NetworkRunner runner)
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager != null)
        {
            List<NetworkPlayer> players = gameManager.GetNetworkPlayers();
            int count = 0;
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i] != null)
                {
                    count++;
                }
            }

            return count;
        }

        int spawnedPlayers = 0;
        foreach (PlayerRef player in runner.ActivePlayers)
        {
            NetworkObject playerObject = runner.GetPlayerObject(player);
            if (playerObject != null)
            {
                spawnedPlayers++;
            }
        }

        return spawnedPlayers;
    }

    private NetworkRunner GetRunner()
    {
        if (FusionNetworkManager.Instance != null && FusionNetworkManager.Instance.Runner != null)
        {
            return FusionNetworkManager.Instance.Runner;
        }

        return FindFirstObjectByType<NetworkRunner>();
    }

    private void UpdateMatchStatus(string message)
    {
        if (matchStatusText != null)
        {
            matchStatusText.text = message;
        }
    }

    Vector3 GetRandomPositionAroundBase()
    {
        // Lấy vị trí ngẫu nhiên trên mặt phẳng xung quanh căn cứ
        Vector2 randomCircle = Random.insideUnitCircle.normalized * spawnRadius;
        Vector3 pos = baseCenter.position + new Vector3(randomCircle.x, 0, randomCircle.y);

        // Nếu cần đặt zombie trên mặt đất, có thể raycast xuống để lấy đúng độ cao mặt đất
        RaycastHit hit;
        if (Physics.Raycast(pos + Vector3.up * 50, Vector3.down, out hit, 100f))
        {
            pos.y = hit.point.y;
        }
        return pos;
    }

    void OnDrawGizmos()
    {
        if (baseCenter != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(baseCenter.position, spawnRadius);
        }
    }
}
