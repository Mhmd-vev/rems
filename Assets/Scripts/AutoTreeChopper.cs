using UnityEngine;
using StarterAssets;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Appuyez sur Y pour démarrer / arrêter la coupe automatique.
/// Séquence:
/// 1) Coupe automatique des arbres
/// 2) A 3 arbres détruits: aller construire (Cube2maison / House A)
/// 3) Puis reprendre la coupe jusqu'à 6 arbres détruits au total
/// </summary>
public class AutoTreeChopper : MonoBehaviour
{
    [Header("Déplacement")]
    [Tooltip("Distance d'arrêt avant l'arbre (doit être <= PunchRange du ThirdPersonController)")]
    public float stoppingDistance = 1.8f;

    [Tooltip("Vitesse de déplacement automatique vers l'arbre")]
    public float moveSpeed = 4.0f;

    [Tooltip("Vitesse de rotation vers la cible")]
    public float rotationSpeed = 10.0f;

    [Header("Coupe")]
    [Tooltip("Délai avant le premier coup après l'arrêt (secondes)")]
    public float firstChopDelay = 0.3f;

    [Tooltip("Intervalle entre chaque coup (secondes)")]
    public float chopInterval = 0.5f;

    [Header("Objectifs")]
    [Tooltip("Nombre total d'arbres à détruire dans la séquence auto")]
    public int totalTreesTarget = 6;

    [Tooltip("Nombre d'arbres détruits avant l'étape construction maison")]
    public int treesBeforeBuilding = 3;

    private enum State { Idle, Moving, Chopping, PausedForBuilding, Done }
    private State _state = State.Idle;

    private TreeHealth _targetTree;
    private CharacterController _controller;
    private ThirdPersonController _thirdPersonController;
    private Animator _animator;
    private bool _hasAnimator;

    private float _chopTimer;
    private float _verticalVelocity;
    private const float _gravity = -15.0f;

    private int _animIDSpeed;
    private int _animIDPunch;

    private bool _buildingStepStarted;

    private void Start()
    {
        _controller = GetComponent<CharacterController>();
        _thirdPersonController = GetComponent<ThirdPersonController>();
        _hasAnimator = TryGetComponent(out _animator);

        _animIDSpeed = Animator.StringToHash("Speed");
        _animIDPunch = Animator.StringToHash("punchPlayer");
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        bool yPressedThisFrame = Keyboard.current != null && Keyboard.current.yKey.wasPressedThisFrame;
#else
        bool yPressedThisFrame = Input.GetKeyDown(KeyCode.Y);
#endif
        if (yPressedThisFrame)
        {
            if (_state == State.Idle || _state == State.Done)
            {
                BeginAutoChop();
            }
            else
            {
                StopAutoChop();
            }
        }

        if (!IsAutoActive())
        {
            return;
        }

        if (_thirdPersonController != null && _thirdPersonController.TreesDestroyed >= totalTreesTarget)
        {
            CompleteAutoGoal();
            return;
        }

        if (ShouldStartBuildingStep())
        {
            StartBuildingStep();
            return;
        }

        if (_state == State.PausedForBuilding)
        {
            HandlePausedForBuilding();
            return;
        }

        switch (_state)
        {
            case State.Moving:
                HandleMoving();
                break;
            case State.Chopping:
                HandleChopping();
                break;
        }
    }

    public void ForceStop()
    {
        StopAutoChop();
    }

    private bool IsAutoActive()
    {
        return _state != State.Idle && _state != State.Done;
    }

    private bool ShouldStartBuildingStep()
    {
        if (_buildingStepStarted || _thirdPersonController == null)
        {
            return false;
        }

        if (_thirdPersonController.TreesDestroyed < treesBeforeBuilding)
        {
            return false;
        }

        return !_thirdPersonController.HasReachedHome;
    }

    private void BeginAutoChop()
    {
        if (_thirdPersonController != null && _thirdPersonController.TreesDestroyed >= totalTreesTarget)
        {
            Debug.Log("[AutoTreeChopper] Objectif deja atteint.");
            _state = State.Done;
            return;
        }

        _buildingStepStarted = _thirdPersonController != null && _thirdPersonController.HasReachedHome;

        TreeHealth nearest = FindNearestTree();
        if (nearest == null)
        {
            Debug.Log("[AutoTreeChopper] Aucun arbre trouve dans la scene.");
            return;
        }

        _targetTree = nearest;
        _state = State.Moving;

        if (_thirdPersonController != null)
        {
            _thirdPersonController.enabled = false;
        }

        Debug.Log("[AutoTreeChopper] Demarrage auto-chop.");
    }

    private void StopAutoChop()
    {
        _state = State.Idle;
        _targetTree = null;
        RestorePlayerControl();
        Debug.Log("[AutoTreeChopper] Coupe automatique arretee.");
    }

    private void CompleteAutoGoal()
    {
        _state = State.Done;
        _targetTree = null;
        RestorePlayerControl();
        Debug.Log($"[AutoTreeChopper] Objectif atteint: {totalTreesTarget} arbres detruits.");
    }

    private void StartBuildingStep()
    {
        _buildingStepStarted = true;
        _state = State.PausedForBuilding;
        _targetTree = null;
        RestorePlayerControl();

        if (_thirdPersonController != null)
        {
            _thirdPersonController.StartGoHome(false);
        }

        Debug.Log("[AutoTreeChopper] 3 arbres detruits: etape construction maison.");
    }

    private void HandlePausedForBuilding()
    {
        if (_thirdPersonController == null)
        {
            StopAutoChop();
            return;
        }

        if (_thirdPersonController.IsGoingHome || _thirdPersonController.IsReturningToStart)
        {
            return;
        }

        if (!_thirdPersonController.HasReachedHome)
        {
            return;
        }

        if (_thirdPersonController.TreesDestroyed >= totalTreesTarget)
        {
            CompleteAutoGoal();
            return;
        }

        _thirdPersonController.enabled = false;
        GoToNextTree();
        Debug.Log("[AutoTreeChopper] Construction terminee, reprise de la coupe.");
    }

    private void RestorePlayerControl()
    {
        if (_thirdPersonController != null)
        {
            _thirdPersonController.enabled = true;
        }

        if (_hasAnimator)
        {
            _animator.SetFloat(_animIDSpeed, 0f);
        }
    }

    private void HandleMoving()
    {
        if (_targetTree == null || !_targetTree.IsAvailable)
        {
            GoToNextTree();
            return;
        }

        Vector3 flatDir = _targetTree.transform.position - transform.position;
        flatDir.y = 0f;
        float distance = flatDir.magnitude;

        if (distance <= stoppingDistance)
        {
            EnterChoppingState();
            return;
        }

        Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);

        ApplyGravity();
        Vector3 move = flatDir.normalized * moveSpeed * Time.deltaTime
                     + Vector3.up * _verticalVelocity * Time.deltaTime;
        _controller.Move(move);

        if (_hasAnimator)
        {
            _animator.SetFloat(_animIDSpeed, moveSpeed);
        }
    }

    private void HandleChopping()
    {
        if (_targetTree == null || !_targetTree.IsAvailable)
        {
            GoToNextTree();
            return;
        }

        Vector3 dir = _targetTree.transform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        ApplyGravity();
        _controller.Move(Vector3.up * _verticalVelocity * Time.deltaTime);

        _chopTimer -= Time.deltaTime;
        if (_chopTimer <= 0f)
        {
            _chopTimer = chopInterval;
            PerformChop();
        }
    }

    private void EnterChoppingState()
    {
        _state = State.Chopping;
        _chopTimer = firstChopDelay;

        if (_hasAnimator)
        {
            _animator.SetFloat(_animIDSpeed, 0f);
        }

        Vector3 dir = _targetTree.transform.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            transform.rotation = Quaternion.LookRotation(dir.normalized);
        }
    }

    private void PerformChop()
    {
        if (_targetTree == null)
        {
            return;
        }

        if (_hasAnimator)
        {
            _animator.SetTrigger(_animIDPunch);
        }

        _targetTree.TakeDamage(1, gameObject);
    }

    private void GoToNextTree()
    {
        TreeHealth next = FindNearestTree();
        if (next == null)
        {
            _state = State.Done;
            RestorePlayerControl();
            Debug.Log("[AutoTreeChopper] Aucun arbre disponible.");
            return;
        }

        _targetTree = next;
        _state = State.Moving;
    }

    private TreeHealth FindNearestTree()
    {
        TreeHealth[] all = FindObjectsOfType<TreeHealth>();
        TreeHealth nearest = null;
        float minDist = float.MaxValue;

        foreach (TreeHealth tree in all)
        {
            if (!tree.IsAvailable)
            {
                continue;
            }

            float d = Vector3.Distance(transform.position, tree.transform.position);
            if (d < minDist)
            {
                minDist = d;
                nearest = tree;
            }
        }

        return nearest;
    }

    private void ApplyGravity()
    {
        if (_controller.isGrounded && _verticalVelocity < 0f)
        {
            _verticalVelocity = -2f;
        }
        else
        {
            _verticalVelocity += _gravity * Time.deltaTime;
        }
    }
}
