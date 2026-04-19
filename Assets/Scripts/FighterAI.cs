using UnityEngine;

/// <summary>
/// Comportement de combat pour un personnage (joueur IA ou compagnon).
/// - Reçoit une cible de CollaborativeFightAI et s'en approche pour attaquer.
/// - Réagit automatiquement si attaqué (contre-attaque le loup agresseur).
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(CharacterHealth))]
public class FighterAI : MonoBehaviour
{
    [Header("Mouvement")]
    public float moveSpeed = 4f;
    public float rotationSpeed = 10f;
    public float gravity = -20f;
    public float stoppingDistance = 1.8f;

    // IDs animator (mêmes que ThirdPersonController)
    private static readonly int AnimSpeed       = Animator.StringToHash("Speed");
    private static readonly int AnimMotionSpeed = Animator.StringToHash("MotionSpeed");
    private static readonly int AnimGrounded    = Animator.StringToHash("Grounded");
    private static readonly int AnimPunch       = Animator.StringToHash("punchPlayer");

    private CharacterController _controller;
    private CharacterHealth _health;
    private Animator _animator;

    private WolfHealth _assignedWolf;
    private float _verticalVelocity = 0f;
    private bool _isActive = false;

    // Mode "rentrer à la maison" après victoire
    private Transform _houseTarget;
    private float _houseStopDist;
    private bool _goingHome = false;

    public WolfHealth AssignedWolf => _assignedWolf;
    public bool IsActive => _isActive;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _health = GetComponent<CharacterHealth>();
        _animator = GetComponent<Animator>();
        if (_animator == null)
            _animator = GetComponentInChildren<Animator>();
    }

    private void Start()
    {
        // Réagit automatiquement si on reçoit des dégâts
        _health.onDamageTaken.AddListener(OnHit);
    }

    private void Update()
    {
        if (_health.IsDead) { SetAnim(0f); return; }

        // Mode retour à la maison
        if (_goingHome)
        {
            HandleGoHome();
            return;
        }

        if (!_isActive) { SetAnim(0f); return; }

        // Cible morte ou nulle → demande une nouvelle cible
        if (_assignedWolf == null || _assignedWolf.IsDead)
        {
            _assignedWolf = null;
            SetAnim(0f);
            if (CollaborativeFightAI.Instance != null)
                CollaborativeFightAI.Instance.OnFighterNeedsTarget(this);
            return;
        }

        float dist = Vector3.Distance(transform.position, _assignedWolf.transform.position);

        if (dist <= stoppingDistance)
        {
            SetAnim(0f);
            FaceTarget(_assignedWolf.transform.position);

            // Attaque avec animation punch
            if (_health.TryAttack(_assignedWolf))
                TriggerPunch();
        }
        else
        {
            MoveToward(_assignedWolf.transform.position);
        }

        ApplyGravity();
    }

    /// <summary>
    /// Assigne un loup à combattre. Appelé par CollaborativeFightAI.
    /// </summary>
    public void AssignTarget(WolfHealth wolf)
    {
        _assignedWolf = wolf;
        _isActive = true;

        // Empêche AutoTreeChopper de reprendre pendant le combat
        var chopper = GetComponent<AutoTreeChopper>();
        if (chopper != null) chopper.autoStart = false;

        Debug.Log($"[FighterAI] {gameObject.name} → cible : {wolf?.gameObject.name}");
    }

    public void StopFighting()
    {
        _isActive = false;
        _assignedWolf = null;
        SetAnim(0f);
    }

    /// <summary>
    /// Après victoire : marche vers la maison et disparaît à l'intérieur.
    /// </summary>
    public void GoToHouse(Transform house, float stopDist)
    {
        _houseTarget = house;
        _houseStopDist = stopDist;
        _goingHome = true;
        _isActive = false;
    }

    private void HandleGoHome()
    {
        if (_houseTarget == null) { _goingHome = false; return; }

        Vector3 dir = _houseTarget.position - transform.position;
        dir.y = 0f;
        float dist = dir.magnitude;

        if (dist <= _houseStopDist)
        {
            // Arrivé à la maison → disparaît
            SetAnim(0f);
            _goingHome = false;
            gameObject.SetActive(false);
            Debug.Log($"[FighterAI] {gameObject.name} est rentré à la maison.");
            return;
        }

        MoveToward(_houseTarget.position);
        ApplyGravity();
    }

    /// <summary>
    /// Appelé automatiquement quand ce personnage reçoit des dégâts.
    /// Si pas encore de cible assignée, trouve le loup le plus proche et contre-attaque.
    /// </summary>
    private void OnHit(float remainingHealth)
    {
        if (_assignedWolf != null && !_assignedWolf.IsDead) return; // déjà une cible

        // Cherche le loup le plus proche comme cible réactive
        WolfHealth nearest = FindNearestWolf();
        if (nearest != null)
        {
            _assignedWolf = nearest;
            _isActive = true;
            Debug.Log($"[FighterAI] {gameObject.name} contre-attaque {nearest.gameObject.name} !");
        }
    }

    private WolfHealth FindNearestWolf()
    {
        if (WolfSpawner.Instance == null) return null;

        WolfHealth best = null;
        float bestDist = float.MaxValue;

        foreach (var wolfGO in WolfSpawner.Instance.SpawnedWolves)
        {
            if (wolfGO == null) continue;
            var wh = wolfGO.GetComponent<WolfHealth>();
            if (wh == null || wh.IsDead) continue;

            float d = Vector3.Distance(transform.position, wolfGO.transform.position);
            if (d < bestDist) { bestDist = d; best = wh; }
        }
        return best;
    }

    private void MoveToward(Vector3 targetPos)
    {
        Vector3 dir = (targetPos - transform.position);
        dir.y = 0f;
        dir.Normalize();

        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), rotationSpeed * Time.deltaTime);

        Vector3 move = dir * moveSpeed * Time.deltaTime;
        move.y = _verticalVelocity * Time.deltaTime;
        _controller.Move(move);

        SetAnim(moveSpeed);
    }

    private void FaceTarget(Vector3 targetPos)
    {
        Vector3 dir = (targetPos - transform.position);
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.Slerp(transform.rotation,
                Quaternion.LookRotation(dir), rotationSpeed * Time.deltaTime);
    }

    private void TriggerPunch()
    {
        if (_animator != null)
            _animator.SetTrigger(AnimPunch);
    }

    private void SetAnim(float speed)
    {
        if (_animator == null) return;
        _animator.SetFloat(AnimSpeed, speed);
        _animator.SetFloat(AnimMotionSpeed, speed > 0f ? 1f : 0f);
        _animator.SetBool(AnimGrounded, _controller.isGrounded);
    }

    private void ApplyGravity()
    {
        if (_controller.isGrounded)
            _verticalVelocity = -2f;
        else
            _verticalVelocity += gravity * Time.deltaTime;
    }
}
