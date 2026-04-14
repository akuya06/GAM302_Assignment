using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.EventSystems;

public class ToggleChat : MonoBehaviour {
    public RectTransform chatWindow;   // Panel chat
    public Button toggleButton;        // Nút mũi tên
    public Image arrowImage;           // Icon mũi tên
    public float slideDuration = 0.3f; // Thời gian trượt

    [Header("Slide Positions")]
    [SerializeField] private bool useInspectorSlidePositions = false;
    [SerializeField] private Vector2 inspectorOpenPos;
    [SerializeField] private Vector2 inspectorClosedPos;
    [SerializeField] private Vector2 inspectorButtonOpenPos;
    [SerializeField] private Vector2 inspectorButtonClosedPos;

    private bool isOpen = true;
    private Vector2 openPos;
    private Vector2 closedPos;
    private RectTransform toggleButtonRect;
    private Vector2 buttonOpenPos;
    private Vector2 buttonClosedPos;

    void Start() {
        if (toggleButton != null)
        {
            toggleButtonRect = toggleButton.transform as RectTransform;
            if (toggleButtonRect != null)
            {
                buttonOpenPos = toggleButtonRect.anchoredPosition;
            }
        }

        if (useInspectorSlidePositions)
        {
            openPos = inspectorOpenPos;
            closedPos = inspectorClosedPos;
            buttonOpenPos = inspectorButtonOpenPos;
            buttonClosedPos = inspectorButtonClosedPos;
        }
        else
        {
            // Lưu vị trí mở/đóng
            openPos = chatWindow.anchoredPosition;

            float hiddenDistance = chatWindow.rect.width;
            if (toggleButtonRect != null)
            {
                hiddenDistance = Mathf.Max(0f, chatWindow.rect.width - toggleButtonRect.rect.width);
                buttonClosedPos = new Vector2(buttonOpenPos.x - hiddenDistance, buttonOpenPos.y);
            }

            closedPos = new Vector2(openPos.x - hiddenDistance, openPos.y);
        }

        if (chatWindow != null)
            chatWindow.anchoredPosition = closedPos;

        if (toggleButtonRect != null)
            toggleButtonRect.anchoredPosition = buttonClosedPos;

        if (arrowImage != null)
            arrowImage.transform.localScale = new Vector3(-1, 1, 1);

        isOpen = false;

        toggleButton.onClick.AddListener(Toggle);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected == null || selected.GetComponent<TMP_InputField>() == null)
            {
                Toggle();
            }
        }
    }

    public void Toggle() {
        StopAllCoroutines();
        if (isOpen) {
            StartCoroutine(Slide(chatWindow, closedPos));
            if (toggleButtonRect != null) StartCoroutine(Slide(toggleButtonRect, buttonClosedPos));
            arrowImage.transform.localScale = new Vector3(-1, 1, 1); // flip mũi tên
        } else {
            StartCoroutine(Slide(chatWindow, openPos));
            if (toggleButtonRect != null) StartCoroutine(Slide(toggleButtonRect, buttonOpenPos));
            arrowImage.transform.localScale = new Vector3(1, 1, 1); // flip lại
        }
        isOpen = !isOpen;
    }

    System.Collections.IEnumerator Slide(RectTransform panel, Vector2 targetPos) {
        Vector2 startPos = panel.anchoredPosition;
        float t = 0;
        while (t < 1) {
            t += Time.deltaTime / slideDuration;
            panel.anchoredPosition = Vector2.Lerp(startPos, targetPos, t);
            yield return null;
        }
        panel.anchoredPosition = targetPos;
    }
}
