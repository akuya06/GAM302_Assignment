using UnityEngine;
using Fusion;

/// <summary>
/// Network player component for syncing player data in multiplayer.
/// Attach to player prefab for networked gameplay.
/// </summary>
public class NetworkPlayer : NetworkBehaviour
{
    [Networked] public NetworkString<_32> PlayerName { get; set; }
    [Networked] public int Score { get; set; }
    [Networked] public int Kills { get; set; }
    [Networked] public int WavesCleared { get; set; }
    [Networked] public int SkillId { get; set; }
    [Networked] public NetworkBool IsReady { get; set; }
    [Networked] public int Health { get; set; }
    [Networked] public NetworkBool IsDead { get; set; }
    
    // Network synchronization for position and rotation
    [Networked] public Vector3 NetPosition { get; set; }
    [Networked] public Quaternion NetRotation { get; set; }
    
    [Header("References")]
    [SerializeField] private PlayerHealth playerHealth;
    [SerializeField] private PlayerMovement playerMovement;

    [Header("Skill")]
    [SerializeField] private int defaultSkillId = 1;
    
    // Local references
    private bool _isLocalPlayer;
    private int _lastAppliedHealth = -1;
    private bool _lastAppliedIsDead;
    
    public override void Spawned()
    {
        _isLocalPlayer = Object.HasInputAuthority;

        if (playerHealth == null)
        {
            playerHealth = GetComponent<PlayerHealth>();
        }
        
        if (_isLocalPlayer)
        {
            // Set player name from local settings
            string localName = PlayerPrefs.GetString("PlayerName", $"Player{Random.Range(1000, 9999)}");
            PlayerName = localName;
        }

        if (Object.HasStateAuthority)
        {
            int defaultHealth = playerHealth != null ? playerHealth.MaxHealth : 100;
            Health = Mathf.Max(1, defaultHealth);
            IsDead = false;

            int selectedSkillId = defaultSkillId;
            if (_isLocalPlayer)
            {
                selectedSkillId = GameManager.Instance != null
                    ? GameManager.Instance.GetSelectedSkillId(defaultSkillId)
                    : PlayerPrefs.GetInt("SelectedSkillId", defaultSkillId);
            }

            SkillId = Mathf.Max(1, selectedSkillId);
        }

        _lastAppliedHealth = Health;
        _lastAppliedIsDead = IsDead;
        ApplyHealthVisuals();
        
        // Register with game manager
        GameManager.Instance?.RegisterNetworkPlayer(this);
    }

    public override void FixedUpdateNetwork()
    {
        if (_lastAppliedHealth != Health || _lastAppliedIsDead != IsDead)
        {
            ApplyHealthVisuals();
            _lastAppliedHealth = Health;
            _lastAppliedIsDead = IsDead;
        }
    }
    
    public override void Despawned(NetworkRunner runner, bool hasState)
    {
        GameManager.Instance?.UnregisterNetworkPlayer(this);
    }
    
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_AddKill()
    {
        Kills++;
        Score += 100;
    }
    
    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_RequestDamage(int damage, PlayerRef attacker)
    {
        ApplyDamageInternal(damage, attacker);
    }

    public void RequestDamage(int damage, PlayerRef attacker)
    {
        if (Object != null && Object.HasStateAuthority)
        {
            ApplyDamageInternal(damage, attacker);
            return;
        }

        RPC_RequestDamage(damage, attacker);
    }

    [Rpc(RpcSources.All, RpcTargets.StateAuthority)]
    public void RPC_TakeDamage(int damage)
    {
        RequestDamage(damage, PlayerRef.None);
    }
    
    public bool IsLocalPlayer => _isLocalPlayer;

    public bool IsDeadState => IsDead;

    public bool TrySetSkillIdLocal(int newSkillId)
    {
        newSkillId = Mathf.Max(1, newSkillId);

        if (!_isLocalPlayer)
        {
            return false;
        }

        if (Object.HasStateAuthority)
        {
            SkillId = newSkillId;
            return true;
        }

        RPC_RequestSetSkillId(newSkillId);
        return true;
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestSetSkillId(int newSkillId)
    {
        SkillId = Mathf.Max(1, newSkillId);
    }

    public void ApplyHealFromAuthority(int amount)
    {
        if (!Object.HasStateAuthority || amount <= 0)
        {
            return;
        }

        int maxHealthValue = playerHealth != null ? playerHealth.MaxHealth : 100;
        Health = Mathf.Clamp(Health + amount, 0, maxHealthValue);
        if (Health > 0)
        {
            IsDead = false;
        }
    }

    public void ReportWaveCleared(int waveNumber)
    {
        if (!Object.HasStateAuthority)
        {
            return;
        }

        WavesCleared = Mathf.Max(WavesCleared, waveNumber);
        Score = Mathf.Max(Score, Kills * 100 + WavesCleared * 250);
    }

    public bool TryReportWaveClearedLocal(int waveNumber)
    {
        if (!_isLocalPlayer)
        {
            return false;
        }

        int clampedWave = Mathf.Max(0, waveNumber);
        if (Object.HasStateAuthority)
        {
            ReportWaveCleared(clampedWave);
            return true;
        }

        RPC_RequestReportWaveCleared(clampedWave);
        return true;
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.StateAuthority)]
    private void RPC_RequestReportWaveCleared(int waveNumber)
    {
        ReportWaveCleared(waveNumber);
    }

    private void ApplyHealthVisuals()
    {
        if (playerHealth != null)
        {
            playerHealth.SetHealthFromNetwork(Health, IsDead);
        }
    }

    private void ApplyDamageInternal(int damage, PlayerRef attacker)
    {
        if (damage <= 0 || Health <= 0)
        {
            return;
        }

        Health = Mathf.Max(0, Health - damage);
        IsDead = Health <= 0;

        if (Health <= 0)
        {
            TryRewardAttacker(attacker);
        }
    }

    private void TryRewardAttacker(PlayerRef attacker)
    {
        if (Runner == null || attacker == PlayerRef.None)
        {
            return;
        }

        NetworkObject attackerObject = Runner.GetPlayerObject(attacker);
        if (attackerObject == null)
        {
            return;
        }

        NetworkPlayer attackerPlayer = attackerObject.GetComponent<NetworkPlayer>();
        if (attackerPlayer == null)
        {
            return;
        }

        attackerPlayer.RPC_AddKill();
    }
}
