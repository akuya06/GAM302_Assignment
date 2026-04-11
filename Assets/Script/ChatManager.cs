using System.Collections.Generic;
using UnityEngine;
using Photon.Pun;
using Photon.Realtime;
using ExitGames.Client.Photon; // Hashtable
using TMPro;

[RequireComponent(typeof(PhotonView))]
public class ChatManager : MonoBehaviourPunCallbacks
{
    public ChatUI chatUI;

    [Header("Photon Chat Settings")]
    public bool autoConnect = true;
    public string roomName = "QuickMatchSession";
    public byte maxPlayers = 8;

    private const string CHAT_HISTORY_KEY = "chatHistory";
    private const int MAX_HISTORY = 20;

    private TMP_InputField cachedInputField;
    private bool joinRequested;

    private void Start()
    {
        if (chatUI != null)
        {
            cachedInputField = chatUI.messageInput;
            if (cachedInputField != null)
                cachedInputField.onSubmit.AddListener(OnInputSubmit);
        }

        // Đảm bảo NickName luôn có giá trị
        if (string.IsNullOrEmpty(PhotonNetwork.NickName))
        {
            // Lấy tên từ PlayerPrefs hoặc đặt mặc định
            string savedName = PlayerPrefs.GetString("PlayerName", "Player" + Random.Range(1000, 9999));
            PhotonNetwork.NickName = savedName;
        }

        if (autoConnect)
            EnsureConnectedAndJoined();
    }

    private void OnDestroy()
    {
        if (cachedInputField != null)
            cachedInputField.onSubmit.RemoveListener(OnInputSubmit);
    }

    // Gọi khi bấm Send
    public bool SendMessageToRoom(string rawMsg)
    {
        if (string.IsNullOrWhiteSpace(rawMsg)) return false;
        if (!PhotonNetwork.InRoom)
        {
            Debug.LogWarning("ChatManager: Chua vao room nen khong gui duoc tin nhan.");
            return false;
        }

        rawMsg = rawMsg.Trim();

        string sender = PhotonNetwork.NickName;

        // Lưu lịch sử dưới dạng "sender|msg"
        List<string> history = GetHistoryFromRoom();
        history.Add(sender + "|" + rawMsg);

        // Giữ tối đa MAX_HISTORY tin nhắn cuối
        if (history.Count > MAX_HISTORY)
        {
            int removeCount = history.Count - MAX_HISTORY;
            history.RemoveRange(0, removeCount);
        }

        // Serialize và set vào Room Properties
        string json = ChatHistoryWrapper.ToJson(history);
        Hashtable props = new Hashtable { { CHAT_HISTORY_KEY, json } };
        PhotonNetwork.CurrentRoom.SetCustomProperties(props);

        // Hiển thị ngay cho local
        if (chatUI != null)
            chatUI.AddMessageToUI(sender, rawMsg);

        return true;
    }

    public void SendCurrentInputMessage()
    {
        if (chatUI == null) return;

        string message = chatUI.GetMessageText();
        if (string.IsNullOrWhiteSpace(message)) return;

        bool sent = SendMessageToRoom(message);
        if (sent)
        {
            chatUI.ClearMessageInput();
            chatUI.FocusInputField();
        }
    }

    private void OnInputSubmit(string _)
    {
        SendCurrentInputMessage();
    }

    private void EnsureConnectedAndJoined()
    {
        if (PhotonNetwork.InRoom) return;

        if (!PhotonNetwork.IsConnected)
        {
            PhotonNetwork.ConnectUsingSettings();
            return;
        }

        TryJoinRoom();
    }

    private void TryJoinRoom()
    {
        if (joinRequested || PhotonNetwork.InRoom) return;
        if (!PhotonNetwork.IsConnectedAndReady) return;
        joinRequested = true;

        RoomOptions options = new RoomOptions
        {
            MaxPlayers = maxPlayers
        };

        PhotonNetwork.JoinOrCreateRoom(roomName, options, TypedLobby.Default);
    }

    private void Update()
    {
        // Bấm "/" để focus vào input field
        if (Input.GetKeyDown(KeyCode.Slash) || Input.GetKeyDown(KeyCode.Question))
        {
            if (chatUI != null)
                chatUI.FocusInputField();
        }
    }

    // Khi join room: load lịch sử hiện có
    public override void OnJoinedRoom()
    {
        base.OnJoinedRoom();
        Debug.Log($"ChatManager: Joined room '{PhotonNetwork.CurrentRoom.Name}'");
        List<string> history = GetHistoryFromRoom();
        foreach (var m in history)
        {
            string[] parts = m.Split('|');
            if (parts.Length == 2)
                chatUI.AddMessageToUI(parts[0], parts[1]);
        }
    }

    public override void OnConnectedToMaster()
    {
        base.OnConnectedToMaster();
        Debug.Log("ChatManager: Connected to Master, attempting to join chat room...");
        joinRequested = false;
        if (autoConnect)
            TryJoinRoom();
    }

    public override void OnJoinRoomFailed(short returnCode, string message)
    {
        base.OnJoinRoomFailed(returnCode, message);
        joinRequested = false;
        Debug.LogWarning($"ChatManager: JoinRoom failed ({returnCode}) {message}");
        if (returnCode == -1 && !string.IsNullOrEmpty(message) && message.Contains("226"))
        {
            Debug.LogError("ChatManager: Photon AppId dang sai loai cho PUN/Realtime. Hay dung Realtime/Fusion AppId cho App Id PUN.");
        }
    }

    public override void OnCreateRoomFailed(short returnCode, string message)
    {
        base.OnCreateRoomFailed(returnCode, message);
        joinRequested = false;
        Debug.LogWarning($"ChatManager: CreateRoom failed ({returnCode}) {message}");
    }

    // Khi Room Properties thay đổi (mọi client sẽ nhận)
    public override void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged)
    {
        base.OnRoomPropertiesUpdate(propertiesThatChanged);

        if (propertiesThatChanged.ContainsKey(CHAT_HISTORY_KEY))
        {
            string json = propertiesThatChanged[CHAT_HISTORY_KEY] as string;
            List<string> history = ChatHistoryWrapper.FromJson(json);

            chatUI.ClearMessages();
            foreach (var m in history)
            {
                string[] parts = m.Split('|');
                if (parts.Length == 2)
                    chatUI.AddMessageToUI(parts[0], parts[1]);
            }
        }
    }

    // Lấy lịch sử hiện tại từ Room.CustomProperties
    private List<string> GetHistoryFromRoom()
    {
        if (!PhotonNetwork.InRoom) return new List<string>();

        var props = PhotonNetwork.CurrentRoom.CustomProperties;
        if (props != null && props.ContainsKey(CHAT_HISTORY_KEY))
        {
            string json = props[CHAT_HISTORY_KEY] as string;
            return ChatHistoryWrapper.FromJson(json);
        }
        return new List<string>();
    }
}

// Wrapper để serialize/deserialize danh sách string bằng JsonUtility
[System.Serializable]
public class ChatHistoryWrapper
{
    public string[] messages;

    public static string ToJson(List<string> list)
    {
        ChatHistoryWrapper w = new ChatHistoryWrapper();
        w.messages = list.ToArray();
        return JsonUtility.ToJson(w);
    }

    public static List<string> FromJson(string json)
    {
        if (string.IsNullOrEmpty(json)) return new List<string>();
        try
        {
            ChatHistoryWrapper w = JsonUtility.FromJson<ChatHistoryWrapper>(json);
            if (w == null || w.messages == null) return new List<string>();
            return new List<string>(w.messages);
        }
        catch
        {
            return new List<string>();
        }
    }
}
