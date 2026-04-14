using Fusion;
using UnityEngine;

[RequireComponent(typeof(NetworkObject))]
public class NetworkPhysicsCollisionSync : NetworkBehaviour
{
    [SerializeField] private bool logCollisions = false;

    private void OnCollisionEnter(Collision collision)
    {
        if (collision == null || collision.contactCount == 0)
        {
            return;
        }

        if (Runner == null || !Runner.IsRunning || !Object.HasInputAuthority)
        {
            return;
        }

        ContactPoint contact = collision.contacts[0];
        string objectName = collision.collider != null ? collision.collider.name : "Unknown";
        RPC_SyncCollision(contact.point, contact.normal, collision.relativeVelocity.magnitude, objectName);
    }

    [Rpc(RpcSources.InputAuthority, RpcTargets.All)]
    private void RPC_SyncCollision(Vector3 point, Vector3 normal, float impactVelocity, string collidedObjectName)
    {
        if (!logCollisions)
        {
            return;
        }

        Debug.Log($"[CollisionSync] {name} collided with {collidedObjectName} at {point} | impact={impactVelocity:0.00}");
    }
}
