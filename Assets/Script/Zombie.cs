using UnityEngine;
using UnityEngine.AI;
using Fusion;
using UnityEngine.UI;

public class Zombie : MonoBehaviour
{
    [SerializeField] int health = 100;
    [SerializeField] float attackRange = 2f;
    [SerializeField] float stunDuration = 1.5f;
    [SerializeField] float playerSearchInterval = 0.25f;
    [Header("UI")]
    [SerializeField] private Slider healthSlider;
    [SerializeField] private bool autoFindHealthSlider = true;
    [SerializeField] private bool createHealthBarIfMissing = true;
    [SerializeField] private bool hideHealthBarWhenFull = true;
    [SerializeField] private bool billboardHealthBar = true;
    [SerializeField] private bool preferPlayerCamera = true;
    [SerializeField] private Vector3 healthBarLocalOffset = new Vector3(0f, 2.2f, 0f);
    [SerializeField] private Vector2 runtimeHealthBarSize = new Vector2(120f, 18f);

    public int damage = 20;
    public bool isDead = false;
    private Animator animator;


    public Transform player; // Sẽ tự động tìm Player có CharacterController
    private NavMeshAgent agent;
    private bool isAttacking = false;
    private bool wasRunning = false;

    private PlayerHealth playerHealth;
    private PlayerStun playerStun;
    private NetworkPlayer targetNetworkPlayer;
    private float nextPlayerSearchTime;
    private int maxHealth;
    private Canvas healthBarCanvas;
    private bool runtimeHealthBarCreated;
    private Camera playerCamera;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponent<Animator>();
        maxHealth = health;
        InitializeHealthBar();
        TryAssignPlayer(true);
    }

    void Update()
    {
        if (agent == null || animator == null) return;
        if (!agent.enabled || health <= 0) return;

        // Re-check target periodically so zombie can switch to the nearest player.
        TryAssignPlayer();
        if (player == null)
        {
            animator.SetBool("isRunning", false);
            return;
        }

        // Nếu player đã chết thì zombie dừng lại
        if (playerHealth != null && playerHealth.IsDead())
        {
            agent.isStopped = true;
            animator.SetBool("isRunning", false);
            player = null;
            ClearPlayerReferences();
            return;
        }

        agent.isStopped = false;

        float distanceToPlayer = Vector3.Distance(transform.position, player.position);
        agent.SetDestination(player.position);
        var audio = SoundManager.Instance.zombieAudioSource;

        if (distanceToPlayer > attackRange)
        {
            animator.SetBool("isRunning", true);
            isAttacking = false;
            if (!wasRunning)
            {
                if (audio.clip != SoundManager.Instance.zombieChasing)
                {
                    audio.clip = SoundManager.Instance.zombieChasing;
                    audio.loop = true;
                    audio.Play();
                }
                wasRunning = true;
            }
        }
        else
        {
            animator.SetBool("isRunning", false);
            if (wasRunning)
            {
                if (audio.isPlaying && audio.clip == SoundManager.Instance.zombieChasing)
                    audio.Stop();
                wasRunning = false;
            }
            if (!isAttacking)
            {
                audio.PlayOneShot(SoundManager.Instance.zombieAttack);
                animator.SetTrigger("Attack");
                isAttacking = true;
            }
        }
    }

    void LateUpdate()
    {
        UpdateHealthBarBillboard();
    }

    // Gọi hàm này từ Animation Event ở animation Attack
    public void DealDamageToPlayer()
    {
        if (isDead) return;

        bool dealtViaNetwork = false;
        if (targetNetworkPlayer != null && targetNetworkPlayer.Runner != null && targetNetworkPlayer.Runner.IsRunning)
        {
            targetNetworkPlayer.RequestDamage(damage, PlayerRef.None);
            dealtViaNetwork = true;
        }

        if (!dealtViaNetwork && playerHealth != null)
        {
            playerHealth.TakeDamage(damage);
        }
        else if (!dealtViaNetwork)
        {
            Debug.LogWarning("Zombie: PlayerHealth reference is null, cannot deal damage.");
        }

        if (playerStun != null)
        {
            playerStun.Stun(stunDuration);
        }
    }

    public void TakeDamage(int damage)
    {
        if (isDead) return; // tránh trừ máu/đếm kill nhiều lần

        health -= damage;
        health = Mathf.Clamp(health, 0, maxHealth);
        UpdateHealthBar();

        var audio = SoundManager.Instance.zombieAudioSource;
        if (audio.isPlaying && audio.clip == SoundManager.Instance.zombieChasing)
            audio.Stop(); // Tắt chasing khi bị hurt hoặc die
        if (health <= 0)
        {
            isDead = true;
            animator.SetBool("isDead", true);
            audio.PlayOneShot(SoundManager.Instance.zombieDie);
            Die();
        }
        else if (animator != null)
        {
            audio.PlayOneShot(SoundManager.Instance.zombieHurt);
            animator.SetTrigger("Hurt");
        }
    }

    private void Die()
    {
        SoundManager.Instance.zombieAudioSource.PlayOneShot(SoundManager.Instance.zombieDie);
        if (animator != null)
            animator.SetTrigger("Die");

        if (healthSlider != null)
            healthSlider.gameObject.SetActive(false);
        
        if (agent != null)
            agent.enabled = false;

        // Báo cho GameManager để tăng số kill
        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddKill();
        }

        NetworkPlayer localPlayer = GameManager.Instance != null ? GameManager.Instance.GetLocalNetworkPlayer() : null;
        if (localPlayer != null)
        {
            localPlayer.RPC_AddKill();
        }
            
        Destroy(gameObject, 3f);
    }

    public void ResetAttack()
    {
        isAttacking = false;
    }

    private void TryAssignPlayer(bool forceSearch = false)
    {
        if (!forceSearch && Time.time < nextPlayerSearchTime)
            return;

        nextPlayerSearchTime = Time.time + playerSearchInterval;
        Transform nearestPlayer = FindNearestAlivePlayer();
        if (nearestPlayer == null)
        {
            player = null;
            ClearPlayerReferences();
            return;
        }

        if (player != nearestPlayer)
        {
            player = nearestPlayer;
            CachePlayerReferences();
        }
    }

    private Transform FindNearestAlivePlayer()
    {
        CharacterController[] players = FindObjectsOfType<CharacterController>();
        if (players == null || players.Length == 0)
            return null;

        Transform nearest = null;
        float closestDistanceSqr = float.MaxValue;
        Vector3 zombiePosition = transform.position;

        foreach (CharacterController characterController in players)
        {
            if (characterController == null || !characterController.gameObject.activeInHierarchy)
                continue;

            Transform candidate = characterController.transform;
            PlayerHealth candidateHealth = candidate.GetComponent<PlayerHealth>();
            if (candidateHealth == null)
                candidateHealth = candidate.GetComponentInChildren<PlayerHealth>();

            if (candidateHealth != null && candidateHealth.IsDead())
                continue;

            float distanceSqr = (candidate.position - zombiePosition).sqrMagnitude;
            if (distanceSqr < closestDistanceSqr)
            {
                closestDistanceSqr = distanceSqr;
                nearest = candidate;
            }
        }

        return nearest;
    }

    private void CachePlayerReferences()
    {
        if (player == null)
        {
            ClearPlayerReferences();
            return;
        }

        playerHealth = player.GetComponent<PlayerHealth>();
        if (playerHealth == null)
            playerHealth = player.GetComponentInChildren<PlayerHealth>();

        targetNetworkPlayer = player.GetComponent<NetworkPlayer>();
        if (targetNetworkPlayer == null)
            targetNetworkPlayer = player.GetComponentInChildren<NetworkPlayer>();

        playerStun = player.GetComponent<PlayerStun>();
        if (playerStun == null)
            playerStun = player.GetComponentInChildren<PlayerStun>();

        playerCamera = player.GetComponentInChildren<Camera>();
    }

    private void ClearPlayerReferences()
    {
        playerHealth = null;
        targetNetworkPlayer = null;
        playerStun = null;
        playerCamera = null;
    }

    private void InitializeHealthBar()
    {
        if (autoFindHealthSlider && healthSlider == null)
            healthSlider = GetComponentInChildren<Slider>(true);

        if (createHealthBarIfMissing && healthSlider == null)
            healthSlider = CreateRuntimeHealthBar();

        if (healthSlider == null)
            return;

        healthBarCanvas = healthSlider.GetComponentInParent<Canvas>();

        healthSlider.minValue = 0;
        healthSlider.maxValue = maxHealth;
        UpdateHealthBar();
    }

    private void UpdateHealthBar()
    {
        if (healthSlider == null)
            return;

        int clampedHealth = Mathf.Clamp(health, 0, maxHealth);
        healthSlider.value = clampedHealth;

        var colorSwitcher = healthSlider.GetComponent<HPBarColorSwitcher>();
        if (colorSwitcher != null)
            colorSwitcher.UpdateHPBar(clampedHealth, maxHealth);

        bool shouldShow = !isDead && (!hideHealthBarWhenFull || clampedHealth < maxHealth);
        if (healthSlider.gameObject.activeSelf != shouldShow)
            healthSlider.gameObject.SetActive(shouldShow);
    }

    private Slider CreateRuntimeHealthBar()
    {
        GameObject canvasObject = new GameObject("ZombieHealthBarCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        canvasObject.transform.localPosition = healthBarLocalOffset;
        canvasObject.transform.localScale = Vector3.one * 0.01f;

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 200;

        CanvasScaler canvasScaler = canvasObject.GetComponent<CanvasScaler>();
        canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
        canvasScaler.dynamicPixelsPerUnit = 25f;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();
        canvasRect.sizeDelta = runtimeHealthBarSize;

        Sprite backgroundSprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/Background.psd");
        Sprite fillSprite = Resources.GetBuiltinResource<Sprite>("UI/Skin/UISprite.psd");

        GameObject sliderObject = new GameObject("HealthSlider", typeof(RectTransform), typeof(Image), typeof(Slider));
        sliderObject.transform.SetParent(canvasObject.transform, false);

        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = Vector2.zero;
        sliderRect.anchorMax = Vector2.one;
        sliderRect.offsetMin = Vector2.zero;
        sliderRect.offsetMax = Vector2.zero;

        Image backgroundImage = sliderObject.GetComponent<Image>();
        backgroundImage.sprite = backgroundSprite != null ? backgroundSprite : fillSprite;
        backgroundImage.type = Image.Type.Sliced;
        backgroundImage.color = new Color(0f, 0f, 0f, 0.6f);

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.transition = Selectable.Transition.None;
        slider.direction = Slider.Direction.LeftToRight;
        slider.targetGraphic = backgroundImage;

        GameObject fillAreaObject = new GameObject("Fill Area", typeof(RectTransform));
        fillAreaObject.transform.SetParent(sliderObject.transform, false);

        RectTransform fillAreaRect = fillAreaObject.GetComponent<RectTransform>();
        fillAreaRect.anchorMin = Vector2.zero;
        fillAreaRect.anchorMax = Vector2.one;
        fillAreaRect.offsetMin = new Vector2(4f, 4f);
        fillAreaRect.offsetMax = new Vector2(-4f, -4f);

        GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
        fillObject.transform.SetParent(fillAreaObject.transform, false);

        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        Image fillImage = fillObject.GetComponent<Image>();
        fillImage.sprite = fillSprite != null ? fillSprite : backgroundSprite;
        fillImage.type = Image.Type.Sliced;
        fillImage.color = new Color(0.22f, 0.85f, 0.35f, 1f);

        slider.fillRect = fillRect;

        runtimeHealthBarCreated = true;
        return slider;
    }

    private void UpdateHealthBarBillboard()
    {
        if (!billboardHealthBar || healthBarCanvas == null || healthBarCanvas.renderMode != RenderMode.WorldSpace)
            return;

        Camera activeCamera = ResolveBillboardCamera();
        if (activeCamera == null)
            return;

        if (runtimeHealthBarCreated)
            healthBarCanvas.transform.localPosition = healthBarLocalOffset;

        Vector3 toCamera = healthBarCanvas.transform.position - activeCamera.transform.position;
        if (toCamera.sqrMagnitude > 0.0001f)
            healthBarCanvas.transform.rotation = Quaternion.LookRotation(toCamera.normalized, Vector3.up);
    }

    private Camera ResolveBillboardCamera()
    {
        if (preferPlayerCamera && playerCamera != null)
            return playerCamera;

        return Camera.main;
    }
}