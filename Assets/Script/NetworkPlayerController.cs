using UnityEngine;
using Fusion;

/// <summary>
/// Handles player movement and camera control for a networked player.
/// It reads input for the local player and moves the character controller.
/// For remote players, it relies on Fusion's network transform synchronization.
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(NetworkObject))]
public class NetworkPlayerController : NetworkBehaviour
{
    [Header("Movement Settings")]
    [SerializeField] private float _moveSpeed = 5.0f;

    [Header("Camera")]
    [SerializeField] private Camera _playerCamera;
    [SerializeField] private Transform _cameraHolder;
    [SerializeField] private float _mouseSensitivity = 2.0f;

    [Header("Camera Mode")]
    [Tooltip("Chuyển đổi giữa góc nhìn FPS và TPS trong Inspector")]
    [SerializeField] private bool _isFPSMode = true; // true = FPS, false = TPS
    [SerializeField] private float _tpsDistance = 3f; // Khoảng cách camera từ nhân vật khi ở TPS
    [SerializeField] private float _tpsHeight = 1.5f; // Độ cao camera khi ở TPS

    [Header("Animation")]
    [SerializeField] private Animator _animator; // Animator để điều khiển animation blend tree
    [SerializeField] private float _runThreshold = 0.1f; // Ngưỡng để bật isRunning
    [SerializeField] private float _aimPitchMin = -80f;
    [SerializeField] private float _aimPitchMax = 80f;
    [Header("Input")]
    [SerializeField] private KeyCode _cursorToggleKey = KeyCode.Q;

    private CharacterController _cc;
    private float _pitch = 0f;
    private NetworkPlayer _networkPlayer;
    private Vector3 _fpsCameraLocalPos; // Lưu vị trí camera FPS ban đầu
    private Vector3 _currentMoveInput = Vector3.zero; // Cache movement input để cập nhật animation mỗi frame
    private bool _isCursorLocked = true;

    public override void Spawned()
    {
        _cc = GetComponent<CharacterController>();
        _networkPlayer = GetComponent<NetworkPlayer>();
        if (_animator == null)
        {
            _animator = GetComponentInChildren<Animator>();
        }

        if (_animator == null)
        {
            Debug.LogWarning("Animator not found. Assign it in the Inspector to drive blend tree parameters.");
        }

        if (_playerCamera != null)
        {
            bool isLocal = Object.HasInputAuthority;
            _playerCamera.gameObject.SetActive(isLocal);

            var audioListener = _playerCamera.GetComponent<AudioListener>();
            if (audioListener != null)
            {
                audioListener.enabled = isLocal;
            }

            // Lưu vị trí FPS ban đầu của camera
            if (_cameraHolder != null)
            {
                _fpsCameraLocalPos = _cameraHolder.localPosition;
            }
        }

        if (Object.HasInputAuthority)
        {
            SetCursorLock(true);
            Debug.Log("Local player spawned. Camera and input enabled.");
        }
        else
        {
            // For remote players, disable character controller since we'll move via network position sync
            if (_cc != null)
            {
                _cc.enabled = false;
            }
        }
    }

    public override void FixedUpdateNetwork()
    {
        if (_cc == null || _networkPlayer == null)
        {
            return;
        }

        // Local player: read input and move
        if (Object.HasInputAuthority)
        {
            if (GetInput(out NetworkInputData data))
            {
                // Di chuyển theo hướng player (local space)
                Vector3 move = transform.right * data.MoveDirection.x + transform.forward * data.MoveDirection.z;
                _cc.Move(_moveSpeed * move.normalized * Runner.DeltaTime);

                // Mouse look
                if (_playerCamera != null && _cameraHolder != null)
                {
                    float mouseX = data.LookDelta.x * _mouseSensitivity;
                    float mouseY = data.LookDelta.y * _mouseSensitivity;

                    // Rotate player horizontally
                    transform.Rotate(Vector3.up * mouseX);

                    // Rotate camera vertically
                    _pitch -= mouseY;
                    _pitch = Mathf.Clamp(_pitch, _aimPitchMin, _aimPitchMax);
                    _cameraHolder.localRotation = Quaternion.Euler(_pitch, 0, 0);
                }

                // Lưu movement input
                _currentMoveInput = data.MoveDirection;

                // Sync position and rotation to network
                _networkPlayer.NetPosition = transform.position;
                _networkPlayer.NetRotation = transform.rotation;
            }

            // Cập nhật animation blend tree mỗi frame (dùng cached input)
            UpdateAnimationBlendTree(_currentMoveInput.x, _currentMoveInput.z);
            UpdateIsRunning(_currentMoveInput);
            UpdateAimPitch(_pitch);

            HandleCursorToggle();

            // Cập nhật vị trí camera dựa trên mode FPS/TPS
            UpdateCameraMode();
        }
        else
        {
            // Remote player: apply networked position and rotation
            transform.position = _networkPlayer.NetPosition;
            transform.rotation = _networkPlayer.NetRotation;
        }
    }

    /// <summary>
    /// Cập nhật vị trí camera dựa trên toggle FPS/TPS
    /// </summary>
    private void UpdateCameraMode()
    {
        if (_cameraHolder == null) return;

        if (_isFPSMode)
        {
            SwitchToFPS();
        }
        else
        {
            SwitchToTPS();
        }
    }

    /// <summary>
    /// Chuyển sang chế độ FPS (camera tại vị trí đầu nhân vật)
    /// </summary>
    private void SwitchToFPS()
    {
        _cameraHolder.localPosition = _fpsCameraLocalPos;
    }

    /// <summary>
    /// Chuyển sang chế độ TPS (camera nhìn từ phía sau và trên nhân vật)
    /// </summary>
    private void SwitchToTPS()
    {
        // Tính vị trí camera TPS: phía sau Player, cách xa một khoảng
        Vector3 tpsOffset = -transform.forward * _tpsDistance + Vector3.up * _tpsHeight;
        _cameraHolder.localPosition = tpsOffset;
    }

    /// <summary>
    /// Cập nhật Animator Blend Tree parameters dựa trên hướng di chuyển
    /// </summary>
    private void UpdateAnimationBlendTree(float moveX, float moveZ)
    {
        if (_animator == null) return;

        // Set MoveX và MoveZ parameters cho Blend Tree
        // MoveX: chuyển động trái (-1) / phải (1)
        // MoveZ: chuyển động lùi (-1) / tiến (1)
        _animator.SetFloat("MoveX", moveX);
        _animator.SetFloat("MoveZ", moveZ);
    }

    /// <summary>
    /// Bật/tắt isRunning để chuyển trạng thái Idle -> Run Blend Tree
    /// </summary>
    private void UpdateIsRunning(Vector3 moveDirection)
    {
        if (_animator == null) return;

        bool isRunning = moveDirection.sqrMagnitude > (_runThreshold * _runThreshold);
        _animator.SetBool("isRunning", isRunning);
    }

    private void UpdateAimPitch(float pitchDegrees)
    {
        if (_animator == null) return;

        // Normalize pitch to 0..1 (1 = looking up, 0 = looking down).
        float aimPitch = Mathf.InverseLerp(_aimPitchMin, _aimPitchMax, pitchDegrees);
        aimPitch = Mathf.Clamp01(1f - aimPitch);
        _animator.SetFloat("AimPitch", aimPitch);
    }

    private void HandleCursorToggle()
    {
        if (Input.GetKeyDown(_cursorToggleKey))
        {
            SetCursorLock(!_isCursorLocked);
        }
    }

    private void SetCursorLock(bool locked)
    {
        _isCursorLocked = locked;
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
