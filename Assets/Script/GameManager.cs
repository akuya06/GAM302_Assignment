using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }
    private const string SelectedSkillIdKey = "SelectedSkillId";
    
    [Header("Game Settings")]
    [SerializeField] private float mouseSensitivity = 2f;
    [SerializeField] private float masterVolume = 1f;
    [SerializeField] private bool invertYAxis = false;

    [Header("Gameplay Stats")]
    [SerializeField] private int killCount = 0;
    [SerializeField] private int currentWave = 0;
    [Tooltip("UI hiển thị số Zombie đã kill")]
    public Text killText;
    [Tooltip("UI hiển thị wave hiện tại")]
    public Text waveText;
    
    private PauseCanvasController pauseCanvasController;
    
    // Network players tracking
    private List<NetworkPlayer> networkPlayers = new List<NetworkPlayer>();
    
    public bool IsMultiplayer => networkPlayers.Count > 0;
    
    void Awake()
    {
        // Singleton pattern
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadSettings();
        }
        else
        {
            Destroy(gameObject);
        }
    }
    
    void Start()
    {
        // Tìm pause menu controller trong scene
        pauseCanvasController = FindObjectOfType<PauseCanvasController>();

        UpdateKillUI();
        UpdateWaveUI();
        
        // Lock cursor khi bắt đầu game
        if (SceneManager.GetActiveScene().name != "MainMenu")
        {
            LockCursor();
        }
    }
    
    void Update()
    {
        // Refresh pause canvas controller reference nếu cần
        if (pauseCanvasController == null)
        {
            pauseCanvasController = FindObjectOfType<PauseCanvasController>();
        }
    }

    private void UpdateKillUI()
    {
        if (killText != null)
        {
            killText.text = killCount.ToString();
        }
    }

    private void UpdateWaveUI()
    {
        if (waveText != null)
        {
            waveText.text = "Wave " + currentWave;
        }
    }
    
    public void LockCursor()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
    
    public void UnlockCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }
    
    // Settings Management
    public void SetMouseSensitivity(float sensitivity)
    {
        mouseSensitivity = sensitivity;
        PlayerPrefs.SetFloat("MouseSensitivity", sensitivity);
        PlayerPrefs.Save();
    }
    
    public float GetMouseSensitivity()
    {
        return mouseSensitivity;
    }
    
    public void SetMasterVolume(float volume)
    {
        masterVolume = Mathf.Clamp01(volume);
        AudioListener.volume = masterVolume;
        PlayerPrefs.SetFloat("MasterVolume", masterVolume);
        PlayerPrefs.Save();
    }
    
    public float GetMasterVolume()
    {
        return masterVolume;
    }
    
    public void SetInvertYAxis(bool invert)
    {
        invertYAxis = invert;
        PlayerPrefs.SetInt("InvertY", invert ? 1 : 0);
        PlayerPrefs.Save();
    }
    
    public bool GetInvertYAxis()
    {
        return invertYAxis;
    }
    
    private void LoadSettings()
    {
        // Load saved settings
        mouseSensitivity = PlayerPrefs.GetFloat("MouseSensitivity", 2f);
        masterVolume = PlayerPrefs.GetFloat("MasterVolume", 1f);
        invertYAxis = PlayerPrefs.GetInt("InvertY", 0) == 1;
        
        // Apply volume
        AudioListener.volume = masterVolume;
    }

    // Kill counter
    public void AddKill()
    {
        killCount++;
        UpdateKillUI();
    }

    public int GetKillCount()
    {
        return killCount;
    }

    public int GetCurrentWave()
    {
        return currentWave;
    }

    public void SetCurrentWave(int wave)
    {
        currentWave = Mathf.Max(0, wave);
        UpdateWaveUI();
        SyncLocalWaveProgress();
    }

    public void AddWaveCleared()
    {
        currentWave++;
        UpdateWaveUI();
        SyncLocalWaveProgress();
    }

    public void ResetKillCount()
    {
        killCount = 0;
        currentWave = 0;
        UpdateKillUI();
        UpdateWaveUI();
        SyncLocalWaveProgress();
    }

    private void SyncLocalWaveProgress()
    {
        NetworkPlayer localPlayer = GetLocalNetworkPlayer();
        if (localPlayer != null)
        {
            localPlayer.TryReportWaveClearedLocal(currentWave);
        }
    }

    public void SetSelectedSkillId(int skillId)
    {
        int clamped = Mathf.Max(1, skillId);
        PlayerPrefs.SetInt(SelectedSkillIdKey, clamped);
        PlayerPrefs.Save();
    }

    public int GetSelectedSkillId(int fallback = 1)
    {
        return Mathf.Max(1, PlayerPrefs.GetInt(SelectedSkillIdKey, Mathf.Max(1, fallback)));
    }
    
    // Game State Management
    public void LoadLevel(string levelName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(levelName);
    }
    
    public void ReloadCurrentLevel()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }
    
    public void QuitGame()
    {
        #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
        #else
            Application.Quit();
        #endif
    }
    
    public bool IsGamePaused()
    {
        return pauseCanvasController != null && pauseCanvasController.IsPaused();
    }
    
    #region Network Player Management
    
    public void RegisterNetworkPlayer(NetworkPlayer player)
    {
        if (player != null && !networkPlayers.Contains(player))
        {
            networkPlayers.Add(player);
            Debug.Log($"Network player registered. Total players: {networkPlayers.Count}");
        }
    }
    
    public void UnregisterNetworkPlayer(NetworkPlayer player)
    {
        if (player != null && networkPlayers.Contains(player))
        {
            networkPlayers.Remove(player);
            Debug.Log($"Network player unregistered. Total players: {networkPlayers.Count}");
        }
    }
    
    public List<NetworkPlayer> GetNetworkPlayers()
    {
        return new List<NetworkPlayer>(networkPlayers);
    }
    
    public int GetNetworkPlayerCount()
    {
        return networkPlayers.Count;
    }
    
    public NetworkPlayer GetLocalNetworkPlayer()
    {
        foreach (var player in networkPlayers)
        {
            if (player != null && player.IsLocalPlayer)
                return player;
        }
        return null;
    }
    
    #endregion
}
