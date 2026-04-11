using UnityEngine;
using UnityEngine.UI;

public class ToggleChat : MonoBehaviour {
    public RectTransform chatWindow;   // Panel chat
    public Button toggleButton;        // Nút mũi tên
    public Image arrowImage;           // Icon mũi tên
    public float slideDuration = 0.3f; // Thời gian trượt

    private bool isOpen = true;
    private Vector2 openPos;
    private Vector2 closedPos;

    void Start() {
        // Lưu vị trí mở/đóng
        openPos = chatWindow.anchoredPosition;
        closedPos = new Vector2(openPos.x + chatWindow.rect.width, openPos.y);

        toggleButton.onClick.AddListener(Toggle);
    }

    public void Toggle() {
        StopAllCoroutines();
        if (isOpen) {
            StartCoroutine(Slide(chatWindow, closedPos));
            arrowImage.transform.localScale = new Vector3(-1, 1, 1); // flip mũi tên
        } else {
            StartCoroutine(Slide(chatWindow, openPos));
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
