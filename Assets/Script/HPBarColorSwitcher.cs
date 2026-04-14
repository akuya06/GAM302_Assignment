using UnityEngine;
using UnityEngine.UI;

public class HPBarColorSwitcher : MonoBehaviour
{
    [Header("References")] 
    public Slider healthSlider;
    public Image fillImage;
    public Sprite greenSprite;
    public Sprite yellowSprite;
    public Sprite redSprite;

    private void Awake()
    {
        if (healthSlider == null)
            healthSlider = GetComponent<Slider>();
        if (fillImage == null && healthSlider != null)
            fillImage = healthSlider.fillRect?.GetComponent<Image>();
    }

    public void UpdateHPBar(int current, int max)
    {
        if (healthSlider == null || fillImage == null) return;
        float percent = (float)current / max;
        if (percent > 0.5f)
            fillImage.sprite = greenSprite;
        else if (percent > 0.2f)
            fillImage.sprite = yellowSprite;
        else
            fillImage.sprite = redSprite;
    }
}
