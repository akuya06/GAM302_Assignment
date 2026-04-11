using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class ChatUI : MonoBehaviour
{
    [Header("UI References")]
    public Transform content;        // Content của ScrollView (instance trong scene)
    public GameObject dialogPrefab;  // Prefab Dialog (kéo từ Project -> Assets)
    public ScrollRect scrollRect;    // ScrollRect của ScrollView
    public TMP_InputField messageInput;  // Input field để gõ tin nhắn

    [Header("Runtime References")]
    public ChatManager chatManager;

    private Coroutine scrollRoutine;

    private void Awake()
    {
        if (chatManager == null)
            chatManager = FindObjectOfType<ChatManager>();
    }

    // Thêm 1 tin nhắn vào UI (instantiate prefab)
    public void AddMessageToUI(string sender, string msg)
    {
        if (dialogPrefab == null || content == null)
        {
            Debug.LogWarning("ChatUI: dialogPrefab hoặc content chưa được gán.");
            return;
        }


        GameObject go = Instantiate(dialogPrefab, content);
        go.transform.SetAsLastSibling();

        RectTransform dialogRect = go.GetComponent<RectTransform>();
        if (dialogRect != null)
        {
            dialogRect.anchorMin = new Vector2(0f, 1f);
            dialogRect.anchorMax = new Vector2(1f, 1f);
            dialogRect.pivot = new Vector2(0.5f, 1f);
            dialogRect.anchoredPosition = Vector2.zero;
            dialogRect.localScale = Vector3.one;
            dialogRect.localRotation = Quaternion.identity;
        }

        LayoutElement layoutElement = go.GetComponent<LayoutElement>();
        if (layoutElement == null)
            layoutElement = go.AddComponent<LayoutElement>();

        layoutElement.ignoreLayout = false;
        layoutElement.flexibleWidth = 1f;
        layoutElement.flexibleHeight = 0f;
        if (layoutElement.preferredHeight <= 0f && dialogRect != null)
            layoutElement.preferredHeight = Mathf.Max(48f, dialogRect.rect.height);

        ConfigureSpawnedDialog(go, sender, msg);

        // Đúng cấu trúc: Name là con trực tiếp, Text (TMP) là con của Dialog box
        TMP_Text nameT = go.transform.Find("Name")?.GetComponent<TMP_Text>();
        TMP_Text textT = go.transform.Find("Dialog box/Text (TMP)")?.GetComponent<TMP_Text>();

        if (nameT != null) nameT.text = sender;
        if (textT != null) textT.text = msg;
        // Nếu không tìm thấy, fallback như cũ
        if (nameT == null && textT == null)
        {
            TMP_Text any = go.GetComponentInChildren<TMP_Text>();
            if (any != null) any.text = $"[{sender}] {msg}";
        }

        ScrollToBottom();
    }

    private void ConfigureSpawnedDialog(GameObject dialogObject, string sender, string message)
    {
        Transform nameTransform = dialogObject.transform.Find("Name");
        Transform dialogBox = dialogObject.transform.Find("Dialog box");
        if (dialogBox == null) return;

        float nameHeight = 22f;
        if (nameTransform != null)
        {
            TMP_Text nameText = nameTransform.GetComponent<TMP_Text>();
            if (nameText != null)
            {
                nameText.text = sender;
                nameText.enableWordWrapping = false;
                nameText.alignment = TextAlignmentOptions.TopLeft;
                nameText.overflowMode = TextOverflowModes.Overflow;
                nameText.margin = Vector4.zero;

                Vector2 namePreferred = nameText.GetPreferredValues(sender);
                nameHeight = Mathf.Max(18f, Mathf.Ceil(namePreferred.y));
            }

            RectTransform nameRect = nameTransform.GetComponent<RectTransform>();
            if (nameRect != null)
            {
                nameRect.anchorMin = new Vector2(0f, 1f);
                nameRect.anchorMax = new Vector2(0f, 1f);
                nameRect.pivot = new Vector2(0f, 1f);
                nameRect.anchoredPosition = new Vector2(60f, -4f);
                nameRect.sizeDelta = new Vector2(nameRect.sizeDelta.x, nameHeight);
                nameRect.localScale = Vector3.one;
            }
        }

        Transform textTransform = dialogBox.Find("Text (TMP)") ?? dialogBox.Find("Text");
        if (textTransform == null) return;

        TMP_Text textComponent = textTransform.GetComponent<TMP_Text>();
        if (textComponent == null) return;

        RectTransform boxRect = dialogBox.GetComponent<RectTransform>();
        RectTransform textRect = textTransform.GetComponent<RectTransform>();

        float contentWidth = 240f;
        RectTransform contentRect = content as RectTransform;
        if (contentRect != null && contentRect.rect.width > 0f)
            contentWidth = Mathf.Min(240f, Mathf.Max(120f, contentRect.rect.width - 60f));

        float paddingLeft = 10f;
        float paddingRight = 10f;
        float paddingTop = 6f;
        float paddingBottom = 6f;
        float minBubbleWidth = 52f;

        textComponent.fontSize = Mathf.Clamp(textComponent.fontSize, 14f, 18f);
        textComponent.enableAutoSizing = false;
        textComponent.alignment = TextAlignmentOptions.TopLeft;
        textComponent.overflowMode = TextOverflowModes.Overflow;
        textComponent.enableWordWrapping = false;
        textComponent.margin = Vector4.zero;
        textComponent.text = message;
        textComponent.ForceMeshUpdate();

        float singleLineWidth = textComponent.GetPreferredValues(message).x;
        float bubbleWidth = Mathf.Clamp(singleLineWidth + paddingLeft + paddingRight, minBubbleWidth, contentWidth);
        bool shouldWrap = bubbleWidth >= contentWidth - 0.01f;

        textComponent.enableWordWrapping = shouldWrap;
        float textWidth = Mathf.Max(0f, bubbleWidth - paddingLeft - paddingRight);
        Vector2 preferredWrapped = textComponent.GetPreferredValues(message, textWidth, 0f);
        float bubbleHeight = Mathf.Ceil(preferredWrapped.y + paddingTop + paddingBottom);

        if (boxRect != null)
        {
            boxRect.anchorMin = new Vector2(0f, 1f);
            boxRect.anchorMax = new Vector2(0f, 1f);
            boxRect.pivot = new Vector2(0f, 1f);
            boxRect.anchoredPosition = new Vector2(52f, -(nameHeight + 8f));
            boxRect.sizeDelta = new Vector2(bubbleWidth, bubbleHeight);
            boxRect.localScale = Vector3.one;
        }

        LayoutElement boxLayout = dialogBox.GetComponent<LayoutElement>();
        if (boxLayout == null)
            boxLayout = dialogBox.gameObject.AddComponent<LayoutElement>();

        boxLayout.ignoreLayout = false;
        boxLayout.minWidth = bubbleWidth;
        boxLayout.preferredWidth = bubbleWidth;
        boxLayout.flexibleWidth = 0f;
        boxLayout.minHeight = bubbleHeight;
        boxLayout.preferredHeight = bubbleHeight;
        boxLayout.flexibleHeight = 0f;

        HorizontalLayoutGroup horizontalLayout = dialogBox.GetComponent<HorizontalLayoutGroup>();
        if (horizontalLayout != null)
            Destroy(horizontalLayout);

        VerticalLayoutGroup verticalLayout = dialogBox.GetComponent<VerticalLayoutGroup>();
        if (verticalLayout != null)
            Destroy(verticalLayout);

        Image boxImage = dialogBox.GetComponent<Image>();
        if (boxImage != null)
            boxImage.raycastTarget = false;

        ContentSizeFitter fitter = dialogBox.GetComponent<ContentSizeFitter>();
        if (fitter != null)
            Destroy(fitter);

        if (textRect != null)
        {
            textRect.anchorMin = new Vector2(0f, 1f);
            textRect.anchorMax = new Vector2(0f, 1f);
            textRect.pivot = new Vector2(0f, 1f);
            textRect.anchoredPosition = new Vector2(paddingLeft, -paddingTop);
            textRect.sizeDelta = new Vector2(textWidth, bubbleHeight - paddingTop - paddingBottom);
            textRect.localScale = Vector3.one;
        }

        LayoutElement rootLayout = dialogObject.GetComponent<LayoutElement>();
        if (rootLayout == null)
            rootLayout = dialogObject.AddComponent<LayoutElement>();

        rootLayout.ignoreLayout = false;
        rootLayout.flexibleWidth = 1f;
        rootLayout.flexibleHeight = 0f;
        rootLayout.minHeight = nameHeight + bubbleHeight + 12f;
        rootLayout.preferredHeight = nameHeight + bubbleHeight + 12f;
    }

    private void ScrollToBottom()
    {
        if (scrollRect == null || content == null) return;

        if (scrollRoutine != null)
            StopCoroutine(scrollRoutine);

        scrollRoutine = StartCoroutine(ScrollToBottomRoutine());
    }

    private IEnumerator ScrollToBottomRoutine()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(content as RectTransform);
        scrollRect.verticalNormalizedPosition = 0f;
    }

    // Xóa toàn bộ tin nhắn (dùng khi reload lịch sử)
    public void ClearMessages()
    {
        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);
    }

    // Focus vào input field
    public void FocusInputField()
    {
        if (messageInput != null)
        {
            messageInput.ActivateInputField();
            messageInput.Select();
        }
    }

    // Lấy text từ input field
    public string GetMessageText()
    {
        return messageInput != null ? messageInput.text : "";
    }

    // Xóa text từ input field
    public void ClearMessageInput()
    {
        if (messageInput != null)
            messageInput.text = "";
    }

    // Hàm gán cho Send Button (OnClick)
    public void OnSendButtonClicked()
    {
        if (chatManager != null)
            chatManager.SendCurrentInputMessage();
    }
}
