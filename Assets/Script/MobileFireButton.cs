using UnityEngine;
using UnityEngine.EventSystems;
using Fusion;

// Gắn script này vào GameObject nút bắn Mobile (Image/Button)
public class MobileFireButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public Weapon weapon;

    private void Reset()
    {
        if (weapon == null)
        {
            weapon = FindLocalWeapon();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (weapon == null)
        {
            weapon = FindLocalWeapon();
        }

        if (weapon != null)
        {
            weapon.OnMobileFireButtonDown();
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (weapon == null)
        {
            weapon = FindLocalWeapon();
        }

        if (weapon != null)
        {
            weapon.OnMobileFireButtonUp();
        }
    }

    private Weapon FindLocalWeapon()
    {
        Weapon[] weapons = FindObjectsByType<Weapon>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < weapons.Length; i++)
        {
            Weapon candidate = weapons[i];
            if (candidate == null)
            {
                continue;
            }

            NetworkObject owner = candidate.GetComponentInParent<NetworkObject>();
            if (owner == null || owner.Runner == null || !owner.Runner.IsRunning || owner.HasInputAuthority)
            {
                return candidate;
            }
        }

        return null;
    }
}
