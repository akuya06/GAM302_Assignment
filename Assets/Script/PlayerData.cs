using UnityEngine;

public class PlayerData : MonoBehaviour
{
    public int health = 100;
    public int score = 0;

    public void TakeDamage(int damage)
    {
        health -= damage;
        if (health <= 0)
        {
            health = 0;
            Die();
        }
    }

    private void Die()
    {
        // Xử lý khi người chơi chết
        Debug.Log("Player has died.");
    }
}