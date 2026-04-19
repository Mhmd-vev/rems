using UnityEngine;
using UnityEngine.Events;

public class WolfHealth : MonoBehaviour
{
    [Header("Vie")]
    public float maxHealth = 50f;
    public float currentHealth;

    [Header("Events")]
    public UnityEvent onDeath;

    private bool _isDead = false;
    public bool IsDead => _isDead;

    private void Start()
    {
        currentHealth = maxHealth;
    }

    public void TakeDamage(float amount)
    {
        if (_isDead) return;

        currentHealth -= amount;
        Debug.Log($"[Wolf] Dégâts reçus : {amount} — Vie restante : {currentHealth}");

        if (currentHealth <= 0f)
            Die();
    }

    private void Die()
    {
        if (_isDead) return;
        _isDead = true;

        Debug.Log("[Wolf] Loup mort !");
        onDeath?.Invoke();

        // Désactive le loup visuellement après un court délai
        Invoke(nameof(DisableWolf), 0.5f);
    }

    private void DisableWolf()
    {
        gameObject.SetActive(false);
    }
}
