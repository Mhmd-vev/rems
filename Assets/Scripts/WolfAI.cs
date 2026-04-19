using UnityEngine;

[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(WolfHealth))]
public class WolfAI : MonoBehaviour
{
    public enum WolfState { Idle, Chase, Attack, Dead }
    [SerializeField] private WolfState _state = WolfState.Idle;

    [Header("Détection")]
    public float detectionRadius = 12f;
    public LayerMask targetMask = ~0;

    [Header("Mouvement")]
    public float moveSpeed = 3.5f;
    public float rotationSpeed = 8f;

    [Header("Combat")]
    public float attackRange = 1.5f;
    public float attackDamage = 10f;
    public float attackCooldown = 1.5f;

    [Header("Gravité")]
    public float gravity = -20f;

    private CharacterController _controller;
    private WolfHealth _health;

    [Header("Animation")]
    private Animator _animator;
    private static readonly int AnimSpeed = Animator.StringToHash("Speed");
    private static readonly int AnimAttack = Animator.StringToHash("Attack");
    private static readonly int AnimDie = Animator.StringToHash("Die");

    private Transform _target;
    private float _attackTimer = 0f;
    private float _verticalVelocity = 0f;

    // Le loup attend que le combat soit lancé avant de chasser
    [SerializeField] private bool _fightEnabled = false;

    public Transform CurrentTarget => _target;
    public WolfState State => _state;

    /// <summary>
    /// Appelé par CollaborativeFightAI quand le joueur dit OUI.
    /// </summary>
    public void EnableFight()
    {
        _fightEnabled = true;
        Debug.Log($"[Wolf] {gameObject.name} — combat activé, je chasse !");
    }

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _health = GetComponent<WolfHealth>();
        _health.onDeath.AddListener(OnDied);
        _animator = GetComponentInChildren<Animator>();
    }

    private void Update()
    {
        if (_state == WolfState.Dead) return;

        switch (_state)
        {
            case WolfState.Idle:
                HandleIdle();
                break;
            case WolfState.Chase:
                HandleChase();
                break;
            case WolfState.Attack:
                HandleAttack();
                break;
        }

        ApplyGravity();
    }

    private void HandleIdle()
    {
        // Attend que le combat soit activé (joueur a dit OUI)
        if (!_fightEnabled) return;
        
        if (_animator != null) _animator.SetFloat(AnimSpeed, 0f);

        Transform nearest = FindNearestTarget();
        if (nearest != null)
        {
            _target = nearest;
            _state = WolfState.Chase;
            Debug.Log($"[Wolf] Cible détectée : {_target.name}");
        }
    }

    private void HandleChase()
    {
        if (_target == null || IsTargetDead())
        {
            _target = FindNearestTarget();
            if (_target == null) { _state = WolfState.Idle; return; }
        }

        float dist = Vector3.Distance(transform.position, _target.position);

        if (dist <= attackRange)
        {
            _state = WolfState.Attack;
            return;
        }

        MoveToward(_target.position);
        
        if (_animator != null) _animator.SetFloat(AnimSpeed, moveSpeed);
    }

    private void HandleAttack()
    {
        if (_target == null || IsTargetDead())
        {
            _target = FindNearestTarget();
            _state = _target != null ? WolfState.Chase : WolfState.Idle;
            return;
        }

        float dist = Vector3.Distance(transform.position, _target.position);
        if (dist > attackRange * 1.3f)
        {
            _state = WolfState.Chase;
            return;
        }
        
        if (_animator != null) _animator.SetFloat(AnimSpeed, 0f); // S'arrête pour attaquer

        // Regarde la cible
        Vector3 dir = (_target.position - transform.position);
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), rotationSpeed * Time.deltaTime);

        // Attaque avec cooldown
        _attackTimer -= Time.deltaTime;
        if (_attackTimer <= 0f)
        {
            _attackTimer = attackCooldown;
            DealDamage();
        }
    }

    private void DealDamage()
    {
        if (_target == null) return;

        // Déclenche l'animation de morsure
        if (_animator != null) _animator.SetTrigger(AnimAttack);

        // Cherche un composant de vie sur la cible
        var health = _target.GetComponent<CharacterHealth>();
        if (health != null)
        {
            health.TakeDamage(attackDamage);
            Debug.Log($"[Wolf] Attaque {_target.name} pour {attackDamage} dégâts");
        }
    }

    private void MoveToward(Vector3 targetPos)
    {
        Vector3 dir = (targetPos - transform.position);
        dir.y = 0f;
        dir.Normalize();

        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), rotationSpeed * Time.deltaTime);

        Vector3 move = dir * moveSpeed * Time.deltaTime;
        move.y = _verticalVelocity * Time.deltaTime;
        _controller.Move(move);
    }

    private void ApplyGravity()
    {
        if (_controller.isGrounded)
            _verticalVelocity = -2f;
        else
            _verticalVelocity += gravity * Time.deltaTime;
    }

    private Transform FindNearestTarget()
    {
        // Cherche tous les personnages avec CharacterHealth dans le rayon
        Collider[] hits = Physics.OverlapSphere(transform.position, detectionRadius, targetMask);
        Transform best = null;
        float bestDist = float.MaxValue;

        foreach (var hit in hits)
        {
            if (hit.gameObject == gameObject) continue;
            var ch = hit.GetComponent<CharacterHealth>();
            if (ch == null || ch.IsDead) continue;

            float d = Vector3.Distance(transform.position, hit.transform.position);
            if (d < bestDist)
            {
                bestDist = d;
                best = hit.transform;
            }
        }
        return best;
    }

    private bool IsTargetDead()
    {
        var ch = _target.GetComponent<CharacterHealth>();
        return ch != null && ch.IsDead;
    }

    private void OnDied()
    {
        _state = WolfState.Dead;
        _controller.enabled = false;
        if (_animator != null) _animator.SetTrigger(AnimDie);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, detectionRadius);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, attackRange);
    }
}
