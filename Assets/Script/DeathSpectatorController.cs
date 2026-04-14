using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DeathSpectatorController : MonoBehaviour
{
    [Header("Camera")]
    [SerializeField] private Camera spectatorCamera;
    [SerializeField] private float retreatDuration = 0.45f;
    [SerializeField] private float retreatDistance = 4.5f;
    [SerializeField] private float retreatHeight = 2f;
    [SerializeField] private float orbitDistance = 4.2f;
    [SerializeField] private float orbitHeight = 1.5f;
    [SerializeField] private float mouseYawSpeed = 140f;
    [SerializeField] private float mousePitchSpeed = 90f;
    [SerializeField] private float minPitch = -25f;
    [SerializeField] private float maxPitch = 55f;

    [Header("UI")]
    [SerializeField] private string statusWatchingPrefix = "Dang xem";
    [SerializeField] private string statusNoTarget = "Khong con nguoi choi nao de xem";

    private readonly List<NetworkPlayer> _aliveTargets = new List<NetworkPlayer>();
    private Canvas _runtimeCanvas;
    private Button _leftButton;
    private Button _rightButton;
    private Text _statusText;

    private bool _isSpectating;
    private int _targetIndex = -1;
    private float _yaw;
    private float _pitch = 12f;
    private float _refreshTimer;
    private int _lookTouchFingerId = -1;

    public bool IsSpectating => _isSpectating;

    public bool BeginSpectatorMode(float deathAnimationSeconds)
    {
        if (_isSpectating)
        {
            return true;
        }

        if (spectatorCamera == null)
        {
            spectatorCamera = GetComponentInChildren<Camera>(true);
        }

        if (spectatorCamera == null)
        {
            spectatorCamera = Camera.main;
        }

        if (spectatorCamera == null)
        {
            Debug.LogWarning("DeathSpectatorController: No camera found for spectator mode.");
            return false;
        }

        RefreshAliveTargets();
        if (_aliveTargets.Count == 0)
        {
            Debug.Log("DeathSpectatorController: No other living targets, skipping spectator mode.");
            TryShowGameOverIfAllDefeated();
            return false;
        }

        EnsureEventSystem();
        EnsureRuntimeUi();
        SetUiVisible(true);

        _isSpectating = true;
        _targetIndex = -1;

        Vector3 cameraEuler = spectatorCamera.transform.eulerAngles;
        _yaw = cameraEuler.y;
        _pitch = NormalizePitch(cameraEuler.x);

        StartCoroutine(BeginSpectatorSequence(Mathf.Max(0f, deathAnimationSeconds)));
        return true;
    }

    public void EndSpectatorMode()
    {
        _isSpectating = false;
        _lookTouchFingerId = -1;
        SetUiVisible(false);
    }

    private IEnumerator BeginSpectatorSequence(float deathAnimationSeconds)
    {
        yield return StartCoroutine(RetreatCameraFromLocalPlayer());

        if (deathAnimationSeconds > 0f)
        {
            yield return new WaitForSeconds(deathAnimationSeconds);
        }

        RefreshAliveTargets();
        SelectFirstAliveTarget();
    }

    private IEnumerator RetreatCameraFromLocalPlayer()
    {
        Vector3 startPos = spectatorCamera.transform.position;
        Quaternion startRot = spectatorCamera.transform.rotation;

        Vector3 focus = transform.position + Vector3.up * 1.2f;
        Vector3 desiredPos = focus - transform.forward * retreatDistance + Vector3.up * retreatHeight;
        Quaternion desiredRot = Quaternion.LookRotation(focus - desiredPos);

        float timer = 0f;
        while (timer < retreatDuration)
        {
            timer += Time.deltaTime;
            float t = Mathf.Clamp01(timer / retreatDuration);
            spectatorCamera.transform.position = Vector3.Lerp(startPos, desiredPos, t);
            spectatorCamera.transform.rotation = Quaternion.Slerp(startRot, desiredRot, t);
            yield return null;
        }

        spectatorCamera.transform.position = desiredPos;
        spectatorCamera.transform.rotation = desiredRot;
    }

    private void LateUpdate()
    {
        if (!_isSpectating || spectatorCamera == null)
        {
            return;
        }

        _refreshTimer += Time.deltaTime;
        if (_refreshTimer >= 0.75f)
        {
            _refreshTimer = 0f;
            RefreshAliveTargets();
            if (_targetIndex >= _aliveTargets.Count)
            {
                _targetIndex = _aliveTargets.Count - 1;
            }
        }

        HandleOrbitInput();

        NetworkPlayer target = GetCurrentTarget();
        if (target == null)
        {
            UpdateStatus(statusNoTarget);
            TryShowGameOverIfAllDefeated();
            return;
        }

        Vector3 focus = target.transform.position + Vector3.up * orbitHeight;
        Quaternion orbitRotation = Quaternion.Euler(_pitch, _yaw, 0f);
        Vector3 desiredPos = focus + orbitRotation * new Vector3(0f, 0f, -orbitDistance);

        spectatorCamera.transform.position = desiredPos;
        spectatorCamera.transform.LookAt(focus);

        string playerName = target.PlayerName.ToString();
        if (string.IsNullOrWhiteSpace(playerName))
        {
            playerName = "Player " + target.Object.InputAuthority.PlayerId;
        }

        UpdateStatus(statusWatchingPrefix + ": " + playerName);
    }

    private void TryShowGameOverIfAllDefeated()
    {
        if (GameOverController.Instance == null)
        {
            return;
        }

        var restartManager = GetRestartManager();
        bool allDefeated = false;

        if (restartManager != null && restartManager.CanReadNetworkState)
        {
            allDefeated = restartManager.AreAllPlayersDefeated();
        }
        else
        {
            allDefeated = AreAllPlayersDefeatedByHealth();
        }

        if (allDefeated)
        {
            GameOverController.Instance.ShowGameOver();
        }
    }

    private void HandleOrbitInput()
    {
        bool rotatedByMouse = false;
        if (Input.GetMouseButton(1) && !IsPointerOverUi())
        {
            float mouseX = Input.GetAxis("Mouse X");
            float mouseY = Input.GetAxis("Mouse Y");
            _yaw += mouseX * mouseYawSpeed * Time.deltaTime;
            _pitch -= mouseY * mousePitchSpeed * Time.deltaTime;
            rotatedByMouse = true;
        }

        if (!rotatedByMouse)
        {
            HandleTouchOrbitInput();
        }

        _pitch = Mathf.Clamp(_pitch, minPitch, maxPitch);
    }

    private void HandleTouchOrbitInput()
    {
        if (Input.touchCount == 0)
        {
            _lookTouchFingerId = -1;
            return;
        }

        if (_lookTouchFingerId == -1)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.phase != TouchPhase.Began)
                {
                    continue;
                }

                if (!IsPointerOverUi(touch.fingerId))
                {
                    _lookTouchFingerId = touch.fingerId;
                    break;
                }
            }
        }

        if (_lookTouchFingerId == -1)
        {
            return;
        }

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch touch = Input.GetTouch(i);
            if (touch.fingerId != _lookTouchFingerId)
            {
                continue;
            }

            if (touch.phase == TouchPhase.Moved)
            {
                Vector2 delta = touch.deltaPosition;
                _yaw += delta.x * 0.1f;
                _pitch -= delta.y * 0.08f;
            }

            if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
            {
                _lookTouchFingerId = -1;
            }

            return;
        }

        _lookTouchFingerId = -1;
    }

    private void RefreshAliveTargets()
    {
        _aliveTargets.Clear();

        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            return;
        }

        List<NetworkPlayer> players = gameManager.GetNetworkPlayers();
        var restartManager = GetRestartManager();
        bool canUseRestartManager = restartManager != null && restartManager.CanReadNetworkState;

        for (int i = 0; i < players.Count; i++)
        {
            NetworkPlayer player = players[i];
            if (player == null)
            {
                continue;
            }

            if (player.Object == null)
            {
                continue;
            }

            if (player.gameObject == gameObject)
            {
                continue;
            }

            if (canUseRestartManager && restartManager.IsPlayerDefeated(player.Object.InputAuthority))
            {
                continue;
            }

            if (player.Health <= 0 || player.IsDeadState)
            {
                continue;
            }

            _aliveTargets.Add(player);
        }
    }

    private static NetworkRestartManager GetRestartManager()
    {
        NetworkRestartManager manager = NetworkRestartManager.Instance;
        if (manager != null)
        {
            return manager;
        }

        return Object.FindFirstObjectByType<NetworkRestartManager>();
    }

    private bool AreAllPlayersDefeatedByHealth()
    {
        GameManager gameManager = GameManager.Instance;
        if (gameManager == null)
        {
            return false;
        }

        List<NetworkPlayer> players = gameManager.GetNetworkPlayers();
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

    private NetworkPlayer GetCurrentTarget()
    {
        if (_aliveTargets.Count == 0)
        {
            return null;
        }

        if (_targetIndex < 0 || _targetIndex >= _aliveTargets.Count)
        {
            _targetIndex = 0;
        }

        return _aliveTargets[_targetIndex];
    }

    private void SelectFirstAliveTarget()
    {
        if (_aliveTargets.Count == 0)
        {
            _targetIndex = -1;
            return;
        }

        _targetIndex = 0;
    }

    private void SwitchTarget(int delta)
    {
        RefreshAliveTargets();
        if (_aliveTargets.Count == 0)
        {
            _targetIndex = -1;
            return;
        }

        if (_targetIndex < 0 || _targetIndex >= _aliveTargets.Count)
        {
            _targetIndex = 0;
        }
        else
        {
            _targetIndex = (_targetIndex + delta + _aliveTargets.Count) % _aliveTargets.Count;
        }
    }

    private void EnsureRuntimeUi()
    {
        if (_runtimeCanvas != null)
        {
            return;
        }

        GameObject canvasObject = new GameObject("SpectatorCanvasRuntime");
        _runtimeCanvas = canvasObject.AddComponent<Canvas>();
        _runtimeCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _runtimeCanvas.sortingOrder = 900;

        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObject.AddComponent<GraphicRaycaster>();

        _leftButton = CreateButton(canvasObject.transform, "<", new Vector2(-120f, 120f));
        _leftButton.onClick.AddListener(() => SwitchTarget(-1));

        _rightButton = CreateButton(canvasObject.transform, ">", new Vector2(120f, 120f));
        _rightButton.onClick.AddListener(() => SwitchTarget(1));

        _statusText = CreateStatusText(canvasObject.transform);
    }

    private static Button CreateButton(Transform parent, string label, Vector2 anchoredPosition)
    {
        GameObject buttonObject = new GameObject("SpectatorSwitchButton");
        buttonObject.transform.SetParent(parent, false);

        Image image = buttonObject.AddComponent<Image>();
        image.color = new Color(0f, 0f, 0f, 0.55f);

        Button button = buttonObject.AddComponent<Button>();
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(88f, 72f);

        GameObject textObject = new GameObject("Label");
        textObject.transform.SetParent(buttonObject.transform, false);
        Text text = textObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.text = label;
        text.color = Color.white;
        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = 38;

        RectTransform textRect = textObject.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        return button;
    }

    private static Text CreateStatusText(Transform parent)
    {
        GameObject statusObject = new GameObject("SpectatorStatusText");
        statusObject.transform.SetParent(parent, false);

        Text text = statusObject.AddComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.text = string.Empty;
        text.color = Color.white;
        text.alignment = TextAnchor.UpperCenter;
        text.fontSize = 24;

        RectTransform rect = statusObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -24f);
        rect.sizeDelta = new Vector2(0f, 42f);

        return text;
    }

    private void SetUiVisible(bool visible)
    {
        if (_runtimeCanvas != null)
        {
            _runtimeCanvas.enabled = visible;
        }
    }

    private void UpdateStatus(string status)
    {
        if (_statusText != null)
        {
            _statusText.text = status;
        }
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject("EventSystem");
        eventSystemObject.AddComponent<EventSystem>();
        eventSystemObject.AddComponent<StandaloneInputModule>();
    }

    private bool IsPointerOverUi()
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
    }

    private bool IsPointerOverUi(int fingerId)
    {
        return EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(fingerId);
    }

    private static float NormalizePitch(float eulerX)
    {
        if (eulerX > 180f)
        {
            eulerX -= 360f;
        }

        return eulerX;
    }
}
