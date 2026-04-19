using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Composant de vie pour les personnages (joueur IA + compagnon).
/// À ajouter sur chaque personnage qui peut être attaqué.
/// </summary>
public class CharacterHealth : MonoBehaviour
{
    [Header("Vie")]
    public float maxHealth = 100f;
    public float currentHealth;

    [Header("Combat — Attaque")]
    [Tooltip("Dégâts infligés par attaque au corps à corps.")]
    public float attackDamage = 15f;
    [Tooltip("Portée d'attaque au corps à corps.")]
    public float attackRange = 2f;
    [Tooltip("Cooldown entre deux attaques (secondes).")]
    public float attackCooldown = 1.2f;

    [Header("Events")]
    public UnityEvent onDeath;
    public UnityEvent<float> onDamageTaken;

    private bool _isDead = false;
    public bool IsDead => _isDead;

    private float _attackTimer = 0f;

    private void Start()
    {
        currentHealth = maxHealth;
    }

    private void Update()
    {
        if (_attackTimer > 0f)
            _attackTimer -= Time.deltaTime;
    }

    public void TakeDamage(float amount)
    {
        if (_isDead) return;

        currentHealth -= amount;
        onDamageTaken?.Invoke(currentHealth);
        Debug.Log($"[CharacterHealth] {gameObject.name} reçoit {amount} dégâts — Vie : {currentHealth}/{maxHealth}");

        if (currentHealth <= 0f)
            Die();
    }

    /// <summary>
    /// Attaque un loup si il est à portée et que le cooldown est écoulé.
    /// </summary>
    public bool TryAttack(WolfHealth wolf)
    {
        if (_isDead || wolf == null || wolf.IsDead) return false;
        if (_attackTimer > 0f) return false;

        float dist = Vector3.Distance(transform.position, wolf.transform.position);
        if (dist > attackRange) return false;

        _attackTimer = attackCooldown;
        wolf.TakeDamage(attackDamage);
        Debug.Log($"[CharacterHealth] {gameObject.name} attaque le loup pour {attackDamage} dégâts");
        return true;
    }

    private void Die()
    {
        if (_isDead) return;
        _isDead = true;
        Debug.Log($"[CharacterHealth] {gameObject.name} est mort !");
        onDeath?.Invoke();
    }
}
