using UnityEngine;
using UnityEngine.UI;

public class SkillSelectionController : MonoBehaviour
{
    [System.Serializable]
    private class SkillButtonEntry
    {
        public int skillId = PlayerSkillIds.Flame;
        public Button button;
    }

    [SerializeField] private int defaultSkillId = PlayerSkillIds.Flame;
    [SerializeField] private SkillButtonEntry[] skillButtons;
    [SerializeField] private Color normalColor = new Color(1f, 1f, 1f, 0.5f);
    [SerializeField] private Color selectedColor = new Color(1f, 0.9f, 0.2f, 1f);

    private int _selectedSkillId;
    private bool _pendingRuntimeApply;

    private void Start()
    {
        if (GameManager.Instance != null)
        {
            _selectedSkillId = GameManager.Instance.GetSelectedSkillId(defaultSkillId);
            GameManager.Instance.SetSelectedSkillId(_selectedSkillId);
            RefreshSelectionVisuals(_selectedSkillId);
        }
        else
        {
            _selectedSkillId = PlayerPrefs.GetInt("SelectedSkillId", defaultSkillId);
            RefreshSelectionVisuals(_selectedSkillId);
        }

        _pendingRuntimeApply = true;
    }

    private void Update()
    {
        SyncSelectionFromLocalNetworkPlayer();

        if (_pendingRuntimeApply)
        {
            _pendingRuntimeApply = !TryApplySelectionToLocalNetworkPlayer(_selectedSkillId);
        }
    }

    public void SelectFlame()
    {
        SelectSkill(PlayerSkillIds.Flame);
    }

    public void SelectLightning()
    {
        SelectSkill(PlayerSkillIds.Lightning);
    }

    public void SelectHeal()
    {
        SelectSkill(PlayerSkillIds.Heal);
    }

    public void SelectTornado()
    {
        SelectSkill(PlayerSkillIds.Tornado);
    }

    public void SelectSkill(int skillId)
    {
        _selectedSkillId = Mathf.Max(1, skillId);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetSelectedSkillId(_selectedSkillId);
        }
        else
        {
            PlayerPrefs.SetInt("SelectedSkillId", _selectedSkillId);
            PlayerPrefs.Save();
        }

        _pendingRuntimeApply = !TryApplySelectionToLocalNetworkPlayer(_selectedSkillId);
        RefreshSelectionVisuals(_selectedSkillId);
        Debug.Log($"Selected skill id: {_selectedSkillId}");
    }

    private bool TryApplySelectionToLocalNetworkPlayer(int skillId)
    {
        NetworkPlayer localPlayer = GameManager.Instance != null ? GameManager.Instance.GetLocalNetworkPlayer() : null;
        if (localPlayer == null)
        {
            return false;
        }

        return localPlayer.TrySetSkillIdLocal(skillId);
    }

    private void SyncSelectionFromLocalNetworkPlayer()
    {
        NetworkPlayer localPlayer = GameManager.Instance != null ? GameManager.Instance.GetLocalNetworkPlayer() : null;
        if (localPlayer == null)
        {
            return;
        }

        int skillId = Mathf.Max(1, localPlayer.SkillId);
        if (skillId == _selectedSkillId)
        {
            return;
        }

        _selectedSkillId = skillId;

        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetSelectedSkillId(_selectedSkillId);
        }
        else
        {
            PlayerPrefs.SetInt("SelectedSkillId", _selectedSkillId);
            PlayerPrefs.Save();
        }

        RefreshSelectionVisuals(_selectedSkillId);
    }

    private void RefreshSelectionVisuals(int selectedSkillId)
    {
        if (skillButtons == null)
        {
            return;
        }

        for (int i = 0; i < skillButtons.Length; i++)
        {
            SkillButtonEntry entry = skillButtons[i];
            if (entry == null || entry.button == null)
            {
                continue;
            }

            Image image = entry.button.GetComponent<Image>();
            if (image == null)
            {
                continue;
            }

            image.color = entry.skillId == selectedSkillId ? selectedColor : normalColor;
        }
    }
}
