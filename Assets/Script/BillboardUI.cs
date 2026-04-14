using UnityEngine;

public class BillboardUI : MonoBehaviour
{
    [SerializeField] private Camera targetCamera;

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            targetCamera = Camera.main;
            if (targetCamera == null)
            {
                return;
            }
        }

        Vector3 cameraForward = targetCamera.transform.rotation * Vector3.forward;
        Vector3 cameraUp = targetCamera.transform.rotation * Vector3.up;
        transform.LookAt(transform.position + cameraForward, cameraUp);
    }
}
