using UnityEngine;
using UnityEngine.UI;
using Fusion;

public class PlayerHealth : MonoBehaviour
{
    [SerializeField] private int maxHealth = 100;
    [SerializeField] private GameObject gameOverScreen; // Gán panel Game Over trong Inspector (ẩn sẵn)
    [SerializeField] private bool stopTimeOnDeath = true;

    [Header("Death Flow")]
    [SerializeField] private Animator characterAnimator;
    [SerializeField] private string deathTriggerName = "Death";
    [SerializeField] private string deathBoolName = "isDead";
    [SerializeField] private float localDeathAnimationSeconds = 2.25f;
    [SerializeField] private GameObject[] skillUiObjectsToDisable;
    [SerializeField] private Canvas[] skillCanvasesToDisable;

    [Header("UI References")]
    [SerializeField] private Slider healthSlider;          // Legacy reference (kept for backward compatibility)
    [SerializeField] private Slider worldHealthSlider;     // Slider trên đầu player (cho người khác thấy)
    [SerializeField] private Slider localHudHealthSlider;  // Slider trong HUB Canvas (cho chính mình)
    [SerializeField] private Image hurtEffectImage;        // Image overlay hiệu ứng hurt (UI full screen)
    [SerializeField] private float hurtFadeDuration = 0.5f;
    [SerializeField] private float hurtMaxAlpha = 0.7f;
    [SerializeField] public Text restartCountdownText; // Text hiển thị đếm ngược khi restart

    private int currentHealth;
    private bool isDead = false;
    private NetworkObject _networkObject;
    private NetworkPlayer _networkPlayer;
    private bool _isNetworkedAvatar;
    private bool _isLocalAvatar = true;
    private bool _deathSequenceStarted;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;

    void Start()
    {
        _networkObject = GetComponent<NetworkObject>();
        ResolveNetworkPlayer();
        RefreshOwnershipFlags();

        if (characterAnimator == null)
        {
            characterAnimator = GetComponentInChildren<Animator>();
        }

        if (gameOverScreen == null)
        {
            gameOverScreen = FindGameOverScreen();
        }

        currentHealth = maxHealth;

        if (gameOverScreen != null)
        {
            gameOverScreen.SetActive(false);
        }

        ResolveHealthSliders();

        // Đảm bảo hiệu ứng hurt ban đầu tắt
        if (hurtEffectImage != null)
        {
            var c = hurtEffectImage.color;
            c.a = 0f;
            hurtEffectImage.color = c;
        }

        if (restartCountdownText != null)
        {
            restartCountdownText.text = "";
        }

        UpdateHealthUI();
    }

    private void ResolveHealthSliders()
    {
        // Backward compatibility: existing scenes/prefabs that only used healthSlider.
        if (worldHealthSlider == null)
        {
            worldHealthSlider = healthSlider;
        }

        if (worldHealthSlider == null)
        {
            worldHealthSlider = GetComponentInChildren<Slider>(true);
        }

        if (_isLocalAvatar && localHudHealthSlider == null)
        {
            localHudHealthSlider = FindLocalHudHealthSlider();
        }

        InitializeSlider(worldHealthSlider);
        InitializeSlider(localHudHealthSlider);

        if (worldHealthSlider != null)
        {
            worldHealthSlider.gameObject.SetActive(!_isLocalAvatar);
        }
    }

    private Slider FindLocalHudHealthSlider()
    {
        GameObject hubCanvas = GameObject.Find("HUB Canvas");
        if (hubCanvas != null)
        {
            Transform hpRoot = hubCanvas.transform.Find("HP");
            if (hpRoot != null)
            {
                Slider hpSlider = hpRoot.GetComponentInChildren<Slider>(true);
                if (hpSlider != null)
                {
                    return hpSlider;
                }
            }
        }

        return null;
    }

    private void InitializeSlider(Slider slider)
    {
        if (slider == null)
        {
            return;
        }

        slider.minValue = 0;
        slider.maxValue = maxHealth;
        slider.value = currentHealth;
    }

    private GameObject FindGameOverScreen()
    {
        GameObject byName = GameObject.Find("23Died Canvas");
        if (byName != null)
        {
            return byName;
        }

        var canvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < canvases.Length; i++)
        {
            Canvas canvas = canvases[i];
            if (canvas == null)
            {
                continue;
            }

            string canvasName = canvas.name.ToLowerInvariant();
            if (canvasName.Contains("gameover"))
            {
                return canvas.gameObject;
            }
        }

        return null;
    }

    public void TakeDamage(int amount)
    {
        RefreshOwnershipFlags();

        if (isDead || amount <= 0) return;

        if (_isNetworkedAvatar)
        {
            ResolveNetworkPlayer();

            if (_networkPlayer != null)
            {
                _networkPlayer.RequestDamage(amount, PlayerRef.None);
                return;
            }

            if (_networkObject != null && !_networkObject.HasStateAuthority)
            {
                return;
            }
        }

        currentHealth -= amount;

        if (currentHealth < 0)
            currentHealth = 0;

        UpdateHealthUI();
        PlayHurtEffect();

        if (currentHealth <= 0)
        {
            currentHealth = 0;
            Die();
        }
    }

    public void SetHealthFromNetwork(int healthValue)
    {
        SetHealthFromNetwork(healthValue, healthValue <= 0);
    }

    public void SetHealthFromNetwork(int healthValue, bool isDeadFromNetwork)
    {
        RefreshOwnershipFlags();

        int clampedHealth = Mathf.Clamp(healthValue, 0, maxHealth);
        if (clampedHealth == currentHealth && isDead == isDeadFromNetwork)
        {
            return;
        }

        bool wasAlive = !isDead;
        bool tookDamage = clampedHealth < currentHealth;

        currentHealth = clampedHealth;
        UpdateHealthUI();

        if (tookDamage && _isLocalAvatar)
        {
            PlayHurtEffect();
        }

        if (clampedHealth <= 0 || isDeadFromNetwork)
        {
            if (wasAlive)
            {
                Die();
            }
            else
            {
                isDead = true;
            }
        }
        else
        {
            isDead = false;
            _deathSequenceStarted = false;
        }
    }

    private void Die()
    {
        RefreshOwnershipFlags();

        if (isDead) return;
        isDead = true;

        if (_isNetworkedAvatar && !_isLocalAvatar)
        {
            return;
        }

        DisablePlayerControls();
        DisableSkillUI();
        PlayDeathAnimation();

        // Mở khóa chuột
        if (GameManager.Instance != null)
        {
            GameManager.Instance.UnlockCursor();
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // Dừng thời gian nếu muốn (chỉ cho solo mode)
        var networkManager = FusionNetworkManager.Instance;
        bool isOnlineMode = networkManager != null && networkManager.Runner != null && networkManager.Runner.IsRunning;

        if (isOnlineMode)
        {
            if (GameOverController.Instance != null)
            {
                GameOverController.Instance.NotifyLocalPlayerDefeated();
            }

            if (!_deathSequenceStarted)
            {
                StartCoroutine(OnlineDeathSequenceCoroutine());
            }

            return;
        }

        // Solo mode: hiện màn hình Game Over ngay
        if (gameOverScreen != null)
        {
            gameOverScreen.SetActive(true);
        }
        
        if (stopTimeOnDeath && !isOnlineMode)
        {
            Time.timeScale = 0f;
        }

        // Sử dụng GameOverController nếu có (hỗ trợ cả online và solo)
        if (GameOverController.Instance != null)
        {
            GameOverController.Instance.ShowGameOver();
        }
        else
        {
            // Fallback: bắt đầu đếm ngược restart nếu có text (chỉ cho solo mode)
            if (restartCountdownText != null && !isOnlineMode)
            {
                StartCoroutine(RestartCountdownCoroutine());
            }
        }
    }

    private System.Collections.IEnumerator OnlineDeathSequenceCoroutine()
    {
        _deathSequenceStarted = true;

        var spectator = GetComponent<DeathSpectatorController>();
        if (spectator == null)
        {
            spectator = gameObject.AddComponent<DeathSpectatorController>();
        }

        if (spectator != null)
        {
            spectator.BeginSpectatorMode(Mathf.Max(0.3f, localDeathAnimationSeconds));
        }

        yield return new WaitForSeconds(Mathf.Max(0.3f, localDeathAnimationSeconds));
        HideLocalAvatarVisuals();
    }

    private void DisablePlayerControls()
    {
        var movement = GetComponent<PlayerMovement>();
        if (movement != null) movement.enabled = false;

        var mouseLook = GetComponent<MouseMovement>();
        if (mouseLook != null) mouseLook.enabled = false;

        var networkController = GetComponent<NetworkPlayerController>();
        if (networkController != null) networkController.enabled = false;

        var networkSkillCaster = GetComponentInChildren<NetworkSkillCaster>(true);
        if (networkSkillCaster != null) networkSkillCaster.enabled = false;

        var weapon = GetComponentInChildren<Weapon>(true);
        if (weapon != null)
        {
            weapon.enabled = false;
        }
    }

    private void DisableSkillUI()
    {
        var sceneUi = SceneUIReferences.Instance;
        if (sceneUi != null)
        {
            var sceneObjects = sceneUi.UiObjectsToHide;
            if (sceneObjects != null)
            {
                for (int i = 0; i < sceneObjects.Length; i++)
                {
                    if (sceneObjects[i] != null)
                    {
                        sceneObjects[i].SetActive(false);
                    }
                }
            }

            var sceneCanvases = sceneUi.UiCanvasesToHide;
            if (sceneCanvases != null)
            {
                for (int i = 0; i < sceneCanvases.Length; i++)
                {
                    if (sceneCanvases[i] != null)
                    {
                        sceneCanvases[i].enabled = false;
                    }
                }
            }
        }

        if (skillUiObjectsToDisable != null)
        {
            for (int i = 0; i < skillUiObjectsToDisable.Length; i++)
            {
                if (skillUiObjectsToDisable[i] != null)
                {
                    skillUiObjectsToDisable[i].SetActive(false);
                }
            }
        }

        if (skillCanvasesToDisable != null)
        {
            for (int i = 0; i < skillCanvasesToDisable.Length; i++)
            {
                if (skillCanvasesToDisable[i] != null)
                {
                    skillCanvasesToDisable[i].enabled = false;
                }
            }
        }

        var allCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        for (int i = 0; i < allCanvases.Length; i++)
        {
            Canvas canvas = allCanvases[i];
            if (canvas == null)
            {
                continue;
            }

            string canvasName = canvas.name.ToLowerInvariant();
            if (canvasName.Contains("skill"))
            {
                canvas.enabled = false;
            }
        }

        var skillSelectionController = FindFirstObjectByType<SkillSelectionController>();
        if (skillSelectionController != null)
        {
            skillSelectionController.gameObject.SetActive(false);
        }
    }

    private void PlayDeathAnimation()
    {
        if (characterAnimator == null)
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(deathBoolName))
        {
            characterAnimator.SetBool(deathBoolName, true);
        }

        if (!string.IsNullOrWhiteSpace(deathTriggerName))
        {
            characterAnimator.SetTrigger(deathTriggerName);
        }
    }

    private void HideLocalAvatarVisuals()
    {
        if (_networkObject != null && !_networkObject.HasInputAuthority)
        {
            return;
        }

        Transform modelRoot = characterAnimator != null ? characterAnimator.transform : transform;

        var renderers = modelRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].enabled = false;
            }
        }

        var colliders = modelRoot.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = false;
            }
        }

        var controller = GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.enabled = false;
        }
    }

    public bool IsDead()
    {
        ResolveNetworkPlayer();

        if (_networkPlayer != null)
        {
            return _networkPlayer.Health <= 0 || _networkPlayer.IsDeadState || isDead;
        }

        return isDead;
    }

    private void UpdateHealthUI()
    {
        RefreshOwnershipFlags();

        UpdateSlider(worldHealthSlider, currentHealth, maxHealth);

        if (_isLocalAvatar)
        {
            UpdateSlider(localHudHealthSlider, currentHealth, maxHealth);
        }
    }

    private void UpdateSlider(Slider slider, int value, int max)
    {
        if (slider == null)
        {
            return;
        }

        if (slider.maxValue != max)
        {
            slider.maxValue = max;
        }

        slider.value = value;

        var colorSwitcher = slider.GetComponent<HPBarColorSwitcher>();
        if (colorSwitcher != null)
        {
            colorSwitcher.UpdateHPBar(value, max);
        }
    }

    private void RefreshOwnershipFlags()
    {
        if (_networkObject == null)
        {
            _networkObject = GetComponent<NetworkObject>();
        }

        ResolveNetworkPlayer();

        _isNetworkedAvatar = _networkObject != null && _networkObject.Runner != null && _networkObject.Runner.IsRunning;
        _isLocalAvatar = _networkObject == null || _networkObject.HasInputAuthority;
    }

    private void ResolveNetworkPlayer()
    {
        if (_networkPlayer != null)
        {
            return;
        }

        _networkPlayer = GetComponent<NetworkPlayer>();
        if (_networkPlayer == null)
        {
            _networkPlayer = GetComponentInChildren<NetworkPlayer>();
        }
    }

    private void PlayHurtEffect()
    {
        if (hurtEffectImage == null) return;

        // Reset alpha lên max mỗi lần bị trúng đạn
        var c = hurtEffectImage.color;
        c.a = hurtMaxAlpha;
        hurtEffectImage.color = c;

        // Bắt đầu fade dần về 0
        CancelInvoke(nameof(FadeHurtEffectStep));
        InvokeRepeating(nameof(FadeHurtEffectStep), 0.02f, 0.02f);
    }

    private void FadeHurtEffectStep()
    {
        if (hurtEffectImage == null)
        {
            CancelInvoke(nameof(FadeHurtEffectStep));
            return;
        }

        var c = hurtEffectImage.color;
        float deltaAlpha = (hurtMaxAlpha / hurtFadeDuration) * 0.02f;
        c.a -= deltaAlpha;

        if (c.a <= 0f)
        {
            c.a = 0f;
            hurtEffectImage.color = c;
            CancelInvoke(nameof(FadeHurtEffectStep));
        }
        else
        {
            hurtEffectImage.color = c;
        }
    }

    private System.Collections.IEnumerator RestartCountdownCoroutine()
    {
        // Chỉ dành cho solo mode khi không có GameOverController
        float countdown = 5f;
        while (countdown > 0f)
        {
            if (restartCountdownText != null)
            {
                restartCountdownText.text = $"Chơi lại sau {Mathf.CeilToInt(countdown)}";
            }

            yield return new WaitForSecondsRealtime(1f);
            countdown -= 1f;
        }

        if (restartCountdownText != null)
        {
            restartCountdownText.text = "Đang chơi lại...";
        }

        // trả time scale về 1 rồi reload scene hiện tại
        Time.timeScale = 1f;
        var currentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
        UnityEngine.SceneManagement.SceneManager.LoadScene(currentScene.name);
    }

    /// <summary>
    /// Reset máu về đầy (sử dụng khi restart game)
    /// </summary>
    public void ResetHealth()
    {
        currentHealth = maxHealth;
        isDead = false;
        _deathSequenceStarted = false;

        if (characterAnimator != null)
        {
            if (!string.IsNullOrWhiteSpace(deathBoolName))
            {
                characterAnimator.SetBool(deathBoolName, false);
            }

            if (!string.IsNullOrWhiteSpace(deathTriggerName))
            {
                characterAnimator.ResetTrigger(deathTriggerName);
            }
        }

        var renderers = GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null)
            {
                renderers[i].enabled = true;
            }
        }

        var colliders = GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliders[i].enabled = true;
            }
        }

        var controller = GetComponent<CharacterController>();
        if (controller != null)
        {
            controller.enabled = true;
        }

        UpdateHealthUI();

        // Bật lại điều khiển player
        var movement = GetComponent<PlayerMovement>();
        if (movement != null) movement.enabled = true;

        var mouseLook = GetComponent<MouseMovement>();
        if (mouseLook != null) mouseLook.enabled = true;

        var weapon = GetComponentInChildren<Weapon>(true);
        if (weapon != null) weapon.enabled = true;
    }
}
