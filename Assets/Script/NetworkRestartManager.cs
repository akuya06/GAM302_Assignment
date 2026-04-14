using System;
using System.Collections.Generic;
using UnityEngine;
using Fusion;

/// <summary>
/// Quản lý việc đồng bộ restart giữa các players trong chế độ online.
/// Sử dụng Fusion RPC để thông báo và kiểm tra trạng thái sẵn sàng restart.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class NetworkRestartManager : NetworkBehaviour
{
    public static NetworkRestartManager Instance { get; private set; }

    // Events cho UI
    public event Action OnAllPlayersReady;
    public event Action OnAllPlayersDefeated;
    public event Action<int, int> OnPlayerCountUpdate; // (readyCount, totalCount)
    public event Action<int, int> OnDefeatedCountUpdate; // (defeatedCount, totalCount)

    // Networked dictionary để theo dõi ai đã sẵn sàng restart
    [Networked, Capacity(8)]
    private NetworkDictionary<PlayerRef, NetworkBool> PlayersReadyToRestart => default;

    [Networked, Capacity(8)]
    private NetworkDictionary<PlayerRef, NetworkBool> PlayersDefeated => default;

    [Networked]
    private NetworkBool AllPlayersDefeatedBroadcasted { get; set; }

    private bool _isSpawned;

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

    public override void Spawned()
    {
        base.Spawned();
        _isSpawned = true;

        if (Instance == null)
        {
            Instance = this;
        }

        // Reset trạng thái khi spawned (chỉ State Authority)
        if (Object != null && Object.HasStateAuthority)
        {
            PlayersReadyToRestart.Clear();
            PlayersDefeated.Clear();
            AllPlayersDefeatedBroadcasted = false;

            foreach (var player in Runner.ActivePlayers)
            {
                PlayersDefeated.Add(player, false);
            }
        }
    }

    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        _isSpawned = false;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// Gọi khi player local bấm restart
    /// </summary>
    public void RequestRestart()
    {
        if (Runner == null || !Runner.IsRunning) return;
        RPC_RequestRestart(Runner.LocalPlayer);
    }

    public void ReportLocalPlayerDefeated()
    {
        if (Runner == null || !Runner.IsRunning)
        {
            return;
        }

        RPC_ReportPlayerDefeated(Runner.LocalPlayer, true);
    }

    public bool IsLocalPlayerDefeated()
    {
        if (Runner == null || !Runner.IsRunning)
        {
            return false;
        }

        return IsPlayerDefeated(Runner.LocalPlayer);
    }

    public bool IsPlayerDefeated(PlayerRef player)
    {
        if (!_isSpawned)
        {
            return false;
        }

        foreach (var kvp in PlayersDefeated)
        {
            if (kvp.Key == player)
            {
                return kvp.Value;
            }
        }

        return false;
    }

    public bool AreAllPlayersDefeated()
    {
        if (!_isSpawned)
        {
            return false;
        }

        return GetTotalPlayerCount() > 0 && GetDefeatedCount() >= GetTotalPlayerCount();
    }

    public bool CanReadNetworkState => _isSpawned;

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_RequestRestart(PlayerRef player)
    {
        if (!PlayersReadyToRestart.ContainsKey(player))
        {
            PlayersReadyToRestart.Add(player, true);
        }
        else
        {
            PlayersReadyToRestart.Set(player, true);
        }

        int readyCount = GetReadyCount();
        int totalCount = GetTotalPlayerCount();
        Debug.Log($"Player {player} is ready to restart. Total ready: {readyCount}/{totalCount}");

        RPC_UpdateRestartStatus(readyCount, totalCount);

        if (CheckAllPlayersReady())
        {
            RPC_TriggerRestart();
        }
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    private void RPC_ReportPlayerDefeated(PlayerRef player, NetworkBool defeated)
    {
        if (!PlayersDefeated.ContainsKey(player))
        {
            PlayersDefeated.Add(player, defeated);
        }
        else
        {
            PlayersDefeated.Set(player, defeated);
        }

        int defeatedCount = GetDefeatedCount();
        int totalCount = GetTotalPlayerCount();
        RPC_UpdateDefeatedStatus(defeatedCount, totalCount);

        if (!AllPlayersDefeatedBroadcasted && totalCount > 0 && defeatedCount >= totalCount)
        {
            AllPlayersDefeatedBroadcasted = true;
            RPC_TriggerAllPlayersDefeated();
        }
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_UpdateRestartStatus(int readyCount, int totalCount)
    {
        OnPlayerCountUpdate?.Invoke(readyCount, totalCount);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_UpdateDefeatedStatus(int defeatedCount, int totalCount)
    {
        OnDefeatedCountUpdate?.Invoke(defeatedCount, totalCount);
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_TriggerRestart()
    {
        Debug.Log("All players ready - triggering restart!");
        OnAllPlayersReady?.Invoke();
    }

    [Rpc(RpcSources.StateAuthority, RpcTargets.All)]
    private void RPC_TriggerAllPlayersDefeated()
    {
        Debug.Log("All players defeated - showing lose flow.");
        OnAllPlayersDefeated?.Invoke();
    }

    private bool CheckAllPlayersReady()
    {
        int totalPlayers = GetTotalPlayerCount();
        int readyPlayers = GetReadyCount();
        return totalPlayers > 0 && readyPlayers >= totalPlayers;
    }

    private int GetReadyCount()
    {
        if (!_isSpawned)
        {
            return 0;
        }

        int count = 0;
        foreach (var kvp in PlayersReadyToRestart)
        {
            if (kvp.Value)
            {
                count++;
            }
        }
        return count;
    }

    private int GetDefeatedCount()
    {
        if (!_isSpawned)
        {
            return 0;
        }

        int count = 0;
        foreach (var kvp in PlayersDefeated)
        {
            if (kvp.Value)
            {
                count++;
            }
        }

        return count;
    }

    private int GetTotalPlayerCount()
    {
        if (Runner == null) return 0;

        int count = 0;
        foreach (var player in Runner.ActivePlayers)
        {
            count++;
        }
        return count;
    }

    /// <summary>
    /// Reset trạng thái restart
    /// </summary>
    public void ResetRestartState()
    {
        if (_isSpawned && Object != null && Object.HasStateAuthority)
        {
            PlayersReadyToRestart.Clear();
            PlayersDefeated.Clear();
            AllPlayersDefeatedBroadcasted = false;

            foreach (var player in Runner.ActivePlayers)
            {
                PlayersDefeated.Add(player, false);
            }

            RPC_UpdateRestartStatus(0, GetTotalPlayerCount());
            RPC_UpdateDefeatedStatus(0, GetTotalPlayerCount());
        }
    }

    /// <summary>
    /// Xóa player khỏi danh sách khi họ disconnect
    /// </summary>
    public void RemovePlayer(PlayerRef player)
    {
        if (_isSpawned && Object != null && Object.HasStateAuthority)
        {
            if (PlayersReadyToRestart.ContainsKey(player))
            {
                PlayersReadyToRestart.Remove(player);
            }

            if (PlayersDefeated.ContainsKey(player))
            {
                PlayersDefeated.Remove(player);
            }

            int readyCount = GetReadyCount();
            int defeatedCount = GetDefeatedCount();
            int totalCount = GetTotalPlayerCount();
            RPC_UpdateRestartStatus(readyCount, totalCount);
            RPC_UpdateDefeatedStatus(defeatedCount, totalCount);

            if (CheckAllPlayersReady())
            {
                RPC_TriggerRestart();
            }

            if (!AllPlayersDefeatedBroadcasted && totalCount > 0 && defeatedCount >= totalCount)
            {
                AllPlayersDefeatedBroadcasted = true;
                RPC_TriggerAllPlayersDefeated();
            }
        }
    }
}
