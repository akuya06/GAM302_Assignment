using UnityEngine;
using Fusion;

/// <summary>
/// Đồng bộ animation của player qua mạng bằng networked properties (KHÔNG dùng NetworkAnimator).
/// Gắn script này vào prefab player, kéo Animator vào inspector.
/// </summary>
[RequireComponent(typeof(NetworkObject))]
[RequireComponent(typeof(Animator))]
public class NetworkPlayerAnimatorSync : NetworkBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private CharacterController characterController;
    [Networked] public bool IsRunning { get; set; }

    private void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        if (characterController == null)
            characterController = GetComponent<CharacterController>();
    }

    public override void FixedUpdateNetwork()
    {
        if (Object.HasInputAuthority)
        {
            // Sync trạng thái chạy lên network
            IsRunning = characterController != null && characterController.velocity.magnitude > 0.1f;
        }
        // Dù local hay remote đều set lại Animator theo biến networked
        animator.SetBool("IsRunning", IsRunning);
    }
}
