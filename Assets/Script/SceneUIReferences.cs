using UnityEngine;

public class SceneUIReferences : MonoBehaviour
{
    public static SceneUIReferences Instance { get; private set; }

    [Header("UI To Hide When Defeated")]
    [SerializeField] private GameObject[] uiObjectsToHide;
    [SerializeField] private Canvas[] uiCanvasesToHide;

    public GameObject[] UiObjectsToHide => uiObjectsToHide;
    public Canvas[] UiCanvasesToHide => uiCanvasesToHide;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }
}
