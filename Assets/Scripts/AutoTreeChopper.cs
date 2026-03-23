using UnityEngine;
using StarterAssets;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class AutoTreeChopper : MonoBehaviour
{
    public enum HarvestMode
    {
        Trees,
        Rocks
    }

    [Header("Activation")]
    public bool autoStart = true;
    public bool allowManualToggle = true;

    [Header("Perception")]
    public float treeDetectionRadius = 20f;
    public float decisionInterval = 0.25f;
    public LayerMask treeLayerMask = ~0;
    public bool useTreeLayerMask = false;

    [Header("Movement")]
    public float stoppingDistance = 1.8f;
    public float moveSpeed = 4.0f;
    public float rotationSpeed = 10.0f;

    [Header("Hit")]
    public float firstHitDelay = 0.3f;
    public float hitInterval = 0.5f;
    public int treeDamagePerHit = 1;
    public int rockDamagePerHit = 1;
    [Tooltip("Portee max de frappe. <= 0 => utilise les portees du ThirdPersonController.")]
    public float maxHitRangeOverride = 0f;

    [Header("Anti-Stuck")]
    [Tooltip("Si l'agent est bloque trop longtemps en regroupement, on force une sortie.")]
    public float regroupStuckTimeout = 2.5f;
    [Tooltip("Distance mini de deplacement pour considerer qu'il avance.")]
    public float stuckMinMoveDistance = 0.02f;
    [Tooltip("Teleporter sur le point de regroupement si bloque.")]
    public bool snapToRegroupIfStuck = true;

    [Header("Goals")]
    public int woodGoalAfterHouse = 0;
    public bool stopWhenNoTargetFound = false;
    public bool allowAutonomousBuild = true;

    [Header("Debug")]
    [SerializeField] private HarvestMode _harvestMode = HarvestMode.Trees;

    private enum State { Idle, Evaluating, Moving, Hitting, Regrouping, HoldingAtPoint, Building, Done }
    [SerializeField] private State _state = State.Idle;

    private TreeHealth _targetTree;
    private RockHealth _targetRock;
    private CharacterController _controller;
    private ThirdPersonController _thirdPersonController;
    private Animator _animator;
    private bool _hasAnimator;

#if ENABLE_INPUT_SYSTEM
    private PlayerInput _playerInput;
#endif

    private float _hitTimer;
    private float _verticalVelocity;
    private const float _gravity = -15.0f;

    private int _animIDSpeed;
    private int _animIDMotionSpeed;
    private int _animIDPunch;
    private float _decisionTimer;
    private readonly Collider[] _sensorHits = new Collider[64];

    private Vector3 _regroupPoint;
    private float _regroupStoppingDistance = 1.5f;
    private bool _holdAfterRegroup;
    private Vector3 _lastPositionForStuck;
    private float _regroupStuckTimer;
    private Vector3 _lastMoveCheckPosition;
    private float _movingStuckTimer;
    public float movingStuckTimeout = 2.0f;
    private bool _houseBuiltWhenAutoStarted;
    private float _autoRestartTimer;

    public bool IsAutoRunning => IsAutoActive();
    public bool IsBuildingState => _state == State.Building;
    public HarvestMode CurrentHarvestMode => _harvestMode;

    private void Start()
    {
        EnsureCoreReferences();
        if (moveSpeed < 0.5f) moveSpeed = 4.0f;
        if (stoppingDistance < 0.5f) stoppingDistance = 1.8f;

        _animIDSpeed = Animator.StringToHash("Speed");
        _animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
        _animIDPunch = Animator.StringToHash("punchPlayer");

        if (autoStart)
        {
            BeginAutoChop();
        }
    }

    private void Update()
    {
        if (allowManualToggle && WasTogglePressedThisFrame())
        {
            if (_state == State.Idle || _state == State.Done)
                BeginAutoChop();
            else
                StopAutoChop();
        }

        if ((_state == State.Idle || _state == State.Done) && autoStart)
        {
            _autoRestartTimer += Time.deltaTime;
            if (_autoRestartTimer >= 1.0f)
            {
                _autoRestartTimer = 0f;
                BeginAutoChop();
            }
            return;
        }
        if (!IsAutoActive()) return;
        _autoRestartTimer = 0f;

        _decisionTimer -= Time.deltaTime;
        if (_decisionTimer <= 0f)
        {
            _decisionTimer = decisionInterval;
            EvaluateHighLevelGoal();
        }

        switch (_state)
        {
            case State.Moving:
                HandleMoving();
                break;
            case State.Hitting:
                HandleHitting();
                break;
            case State.Regrouping:
                HandleRegrouping();
                break;
            case State.HoldingAtPoint:
                HandleHoldingAtPoint();
                break;
            case State.Building:
                HandleBuilding();
                break;
        }
    }

    private bool WasTogglePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.yKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Y);
#endif
    }

    public void ForceStop()
    {
        StopAutoChop();
    }

    public void SetHarvestModeTrees()
    {
        if (_harvestMode == HarvestMode.Trees) return;
        _harvestMode = HarvestMode.Trees;
        _targetRock = null;
        if (_state == State.Moving || _state == State.Hitting)
            _state = State.Evaluating;
    }

    public void SetHarvestModeRocks()
    {
        if (_harvestMode == HarvestMode.Rocks) return;
        _harvestMode = HarvestMode.Rocks;
        _targetTree = null;
        if (_state == State.Moving || _state == State.Hitting)
            _state = State.Evaluating;
    }

    public void RequestBuildNow()
    {
        EnsureCoreReferences();
        if (_thirdPersonController == null) return;

        if (_state == State.Idle || _state == State.Done)
            BeginAutoChop();

        StartBuildingStep();
    }

    public void RequestMeetAt(Vector3 point, float stoppingDist = 1.5f, bool holdAfterArrival = true)
    {
        EnsureCoreReferences();
        if (_thirdPersonController == null || _controller == null) return;

        if (_state == State.Idle || _state == State.Done)
            BeginAutoChop();

        _targetTree = null;
        _targetRock = null;
        _regroupPoint = point;
        _regroupStoppingDistance = Mathf.Max(0.5f, stoppingDist);
        _holdAfterRegroup = holdAfterArrival;
        _thirdPersonController.enabled = false;
        _state = State.Regrouping;
    }

    public void ReleaseHoldAndResume()
    {
        if (_state == State.HoldingAtPoint || _state == State.Regrouping)
        {
            _holdAfterRegroup = false;
            _state = State.Evaluating;
            _decisionTimer = 0f;
        }
    }

    private bool IsAutoActive()
    {
        return _state != State.Idle && _state != State.Done;
    }

    private void BeginAutoChop()
    {
        EnsureCoreReferences();
        if (_thirdPersonController == null || _controller == null)
        {
            _state = State.Idle;
            return;
        }

        _state = State.Evaluating;
        _decisionTimer = 0f;
        _houseBuiltWhenAutoStarted = IsHouseBuilt();
        _thirdPersonController.enabled = false;
        _lastPositionForStuck = transform.position;
        _regroupStuckTimer = 0f;
        _lastMoveCheckPosition = transform.position;
        _movingStuckTimer = 0f;

        // FIX : désactiver le PlayerInput pour qu'il n'écrase pas les mouvements de l'IA
#if ENABLE_INPUT_SYSTEM
        if (_playerInput != null) _playerInput.enabled = false;
#endif
    }

    private void StopAutoChop()
    {
        _state = State.Idle;
        _targetTree = null;
        _targetRock = null;
        RestorePlayerControl();
    }

    private void CompleteAutoGoal()
    {
        _state = State.Done;
        _targetTree = null;
        _targetRock = null;
        RestorePlayerControl();
    }

    private void EvaluateHighLevelGoal()
    {
        if (_thirdPersonController == null)
        {
            StopAutoChop();
            return;
        }

        if (_harvestMode == HarvestMode.Rocks)
        {
            if (_state == State.Moving || _state == State.Hitting || _state == State.Regrouping || _state == State.HoldingAtPoint || _state == State.Building)
                return;

            GoToNextRock();
            return;
        }

        if (!allowAutonomousBuild)
        {
            if (_state == State.Moving || _state == State.Hitting || _state == State.Regrouping || _state == State.HoldingAtPoint || _state == State.Building)
                return;

            GoToNextTree();
            return;
        }

        bool houseBuilt = IsHouseBuilt();
        int currentWood = _thirdPersonController.TreesDestroyed;
        int woodNeededForHouse = Mathf.Max(1, _thirdPersonController.HouseBuildCost);

        if (allowAutonomousBuild && !houseBuilt && currentWood >= woodNeededForHouse && _state != State.Building)
        {
            StartBuildingStep();
            return;
        }

        bool canCompleteBecauseHouseBuilt = houseBuilt && !_houseBuiltWhenAutoStarted;
        if (canCompleteBecauseHouseBuilt && currentWood >= Mathf.Max(0, woodGoalAfterHouse))
        {
            CompleteAutoGoal();
            return;
        }

        if (_state == State.Moving || _state == State.Hitting || _state == State.Regrouping || _state == State.HoldingAtPoint || _state == State.Building)
            return;

        GoToNextTree();
    }

    private void StartBuildingStep()
    {
        _state = State.Building;
        _targetTree = null;
        _targetRock = null;
        RestorePlayerControl();
        _thirdPersonController.StartGoHome(false);
    }

    private void HandleBuilding()
    {
        if (_thirdPersonController == null)
        {
            StopAutoChop();
            return;
        }

        if (_thirdPersonController.IsGoingHome || _thirdPersonController.IsReturningToStart) return;

        if (IsHouseBuilt())
        {
            _thirdPersonController.enabled = false;

            // FIX : re-désactiver le PlayerInput si on reprend le contrôle IA
#if ENABLE_INPUT_SYSTEM
            if (_playerInput != null) _playerInput.enabled = false;
#endif
            _state = State.Evaluating;
            return;
        }

        _thirdPersonController.StartGoHome(false);
    }

    private void HandleRegrouping()
    {
        Vector3 flatDir = _regroupPoint - transform.position;
        flatDir.y = 0f;
        float distance = flatDir.magnitude;

        if (distance <= _regroupStoppingDistance)
        {
            SetMoveAnim(0f, 0f);
            _state = _holdAfterRegroup ? State.HoldingAtPoint : State.Evaluating;
            return;
        }

        MoveToward(flatDir.normalized);
        TrackRegroupStuck(distance);
    }

    private void HandleHoldingAtPoint()
    {
        ApplyGravity();
        _controller.Move(Vector3.up * _verticalVelocity * Time.deltaTime);
        SetMoveAnim(0f, 0f);
    }

    private void RestorePlayerControl()
    {
        if (_thirdPersonController != null)
            _thirdPersonController.enabled = true;

        // FIX : réactiver le PlayerInput quand le joueur reprend la main
#if ENABLE_INPUT_SYSTEM
        if (_playerInput != null) _playerInput.enabled = true;
#endif

        SetMoveAnim(0f, 0f);
    }

    private void HandleMoving()
    {
        if (!HasValidCurrentTarget())
        {
            _state = State.Evaluating;
            return;
        }

        Vector3 flatDir = GetCurrentTargetPosition() - transform.position;
        flatDir.y = 0f;
        float distance = GetDistanceToCurrentTarget();

        if (distance <= stoppingDistance)
        {
            EnterHittingState();
            return;
        }

        MoveToward(flatDir.normalized);
        TrackMovingStuck();
    }

    private void HandleHitting()
    {
        if (!HasValidCurrentTarget())
        {
            _state = State.Evaluating;
            return;
        }

        float distance = GetDistanceToCurrentTarget();
        float hitRange = GetEffectiveHitRange();
        if (distance > hitRange + 0.2f)
        {
            _state = State.Moving;
            return;
        }

        Vector3 dir = GetCurrentTargetPosition() - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        ApplyGravity();
        _controller.Move(Vector3.up * _verticalVelocity * Time.deltaTime);
        SetMoveAnim(0f, 0f);

        _hitTimer -= Time.deltaTime;
        if (_hitTimer <= 0f)
        {
            _hitTimer = hitInterval;
            PerformHit();
        }
    }

    private void EnterHittingState()
    {
        _state = State.Hitting;
        _hitTimer = firstHitDelay;
        SetMoveAnim(0f, 0f);
        _movingStuckTimer = 0f;

        Vector3 dir = GetCurrentTargetPosition() - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(dir.normalized);
    }

    private void PerformHit()
    {
        float distance = GetDistanceToCurrentTarget();
        if (distance > GetEffectiveHitRange() + 0.2f)
        {
            _state = State.Moving;
            return;
        }

        if (_hasAnimator)
            _animator.SetTrigger(_animIDPunch);

        if (_harvestMode == HarvestMode.Rocks)
        {
            if (_targetRock != null)
                _targetRock.TakeDamage(rockDamagePerHit, gameObject);
            return;
        }

        if (_targetTree != null)
            _targetTree.TakeDamage(treeDamagePerHit, gameObject);
    }

    private void GoToNextTree()
    {
        TreeHealth next = FindBestTreeTarget();
        if (next == null)
        {
            HandleNoTargetFound();
            return;
        }

        _targetTree = next;
        _targetRock = null;
        _state = State.Moving;
    }

    private void GoToNextRock()
    {
        RockHealth next = FindNearestRock();
        if (next == null)
        {
            HandleNoTargetFound();
            return;
        }

        _targetRock = next;
        _targetTree = null;
        _state = State.Moving;
    }

    private void HandleNoTargetFound()
    {
        if (stopWhenNoTargetFound)
        {
            _state = State.Done;
            RestorePlayerControl();
        }
        else
        {
            _state = State.Evaluating;
            SetMoveAnim(0f, 0f);
        }
    }

    private TreeHealth FindBestTreeTarget()
    {
        TreeHealth nearest = FindNearestTreeInRadius();
        if (nearest != null) return nearest;

        TreeHealth[] all = FindObjectsOfType<TreeHealth>();
        return FindNearestTreeFromList(all);
    }

    private TreeHealth FindNearestTreeInRadius()
    {
        int hitCount = useTreeLayerMask
            ? Physics.OverlapSphereNonAlloc(transform.position, treeDetectionRadius, _sensorHits, treeLayerMask)
            : Physics.OverlapSphereNonAlloc(transform.position, treeDetectionRadius, _sensorHits);

        TreeHealth nearest = null;
        float minDist = float.MaxValue;

        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _sensorHits[i];
            if (col == null) continue;

            TreeHealth tree = col.GetComponentInParent<TreeHealth>();
            if (tree == null || !tree.IsAvailable) continue;

            float d = Vector3.Distance(transform.position, tree.transform.position);
            if (d < minDist)
            {
                minDist = d;
                nearest = tree;
            }
        }

        return nearest;
    }

    private TreeHealth FindNearestTreeFromList(TreeHealth[] all)
    {
        TreeHealth nearest = null;
        float minDist = float.MaxValue;

        foreach (TreeHealth tree in all)
        {
            if (!tree.IsAvailable) continue;

            float d = Vector3.Distance(transform.position, tree.transform.position);
            if (d < minDist)
            {
                minDist = d;
                nearest = tree;
            }
        }

        return nearest;
    }

    private RockHealth FindNearestRock()
    {
        RockHealth[] all = FindObjectsOfType<RockHealth>();
        RockHealth nearest = null;
        float minDist = float.MaxValue;

        for (int i = 0; i < all.Length; i++)
        {
            RockHealth rock = all[i];
            if (!IsRockAvailable(rock)) continue;

            float d = Vector3.Distance(transform.position, rock.transform.position);
            if (d < minDist)
            {
                minDist = d;
                nearest = rock;
            }
        }

        return nearest;
    }

    private bool IsRockAvailable(RockHealth rock)
    {
        if (rock == null) return false;
        Collider[] cols = rock.GetComponentsInChildren<Collider>();
        for (int i = 0; i < cols.Length; i++)
        {
            if (cols[i] != null && cols[i].enabled)
                return true;
        }
        return false;
    }

    private bool HasValidCurrentTarget()
    {
        if (_harvestMode == HarvestMode.Rocks)
            return IsRockAvailable(_targetRock);

        return _targetTree != null && _targetTree.IsAvailable;
    }

    private Vector3 GetCurrentTargetPosition()
    {
        if (_harvestMode == HarvestMode.Rocks && _targetRock != null)
            return _targetRock.transform.position;

        if (_targetTree != null)
            return _targetTree.transform.position;

        return transform.position;
    }

    private bool IsHouseBuilt()
    {
        if (_thirdPersonController == null) return false;
        return _thirdPersonController.HouseAToShow != null
            && _thirdPersonController.HouseAToShow.activeInHierarchy;
    }

    private void EnsureCoreReferences()
    {
        if (_controller == null)
        {
            _controller = GetComponent<CharacterController>();
            if (_controller == null)
                _controller = GetComponentInChildren<CharacterController>();
            if (_controller == null)
                _controller = GetComponentInParent<CharacterController>();
        }

        if (_thirdPersonController == null)
        {
            _thirdPersonController = GetComponent<ThirdPersonController>();
            if (_thirdPersonController == null)
                _thirdPersonController = GetComponentInChildren<ThirdPersonController>();
            if (_thirdPersonController == null)
                _thirdPersonController = GetComponentInParent<ThirdPersonController>();
        }

#if ENABLE_INPUT_SYSTEM
        if (_playerInput == null)
        {
            _playerInput = GetComponent<PlayerInput>();
            if (_playerInput == null)
                _playerInput = GetComponentInChildren<PlayerInput>();
            if (_playerInput == null)
                _playerInput = GetComponentInParent<PlayerInput>();
        }
#endif

        if (!_hasAnimator)
        {
            _hasAnimator = TryGetComponent(out _animator);
            if (!_hasAnimator)
            {
                _animator = GetComponentInChildren<Animator>();
                _hasAnimator = _animator != null;
            }
        }
    }

    private void MoveToward(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.0001f)
        {
            SetMoveAnim(0f, 0f);
            return;
        }

        Quaternion targetRot = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);

        ApplyGravity();
        Vector3 move = direction * moveSpeed * Time.deltaTime + Vector3.up * _verticalVelocity * Time.deltaTime;
        _controller.Move(move);
        SetMoveAnim(moveSpeed, 1f);
    }

    private void SetMoveAnim(float speed, float motion)
    {
        if (!_hasAnimator) return;
        _animator.SetFloat(_animIDSpeed, speed);
        _animator.SetFloat(_animIDMotionSpeed, motion);
    }

    private void ApplyGravity()
    {
        if (_controller.isGrounded && _verticalVelocity < 0f)
            _verticalVelocity = -2f;
        else
            _verticalVelocity += _gravity * Time.deltaTime;
    }

    private float GetDistanceToCurrentTarget()
    {
        Vector3 from = transform.position;
        from.y = 0f;

        if (_harvestMode == HarvestMode.Rocks && _targetRock != null)
        {
            Collider col = GetBestCollider(_targetRock.gameObject);
            if (col != null)
            {
                Vector3 to = GetClosestPointSafe(col, transform.position);
                to.y = 0f;
                return Vector3.Distance(from, to);
            }
        }

        if (_targetTree != null)
        {
            Collider col = GetBestCollider(_targetTree.gameObject);
            if (col != null)
            {
                Vector3 to = GetClosestPointSafe(col, transform.position);
                to.y = 0f;
                return Vector3.Distance(from, to);
            }
        }

        Vector3 fallback = GetCurrentTargetPosition();
        fallback.y = 0f;
        return Vector3.Distance(from, fallback);
    }

    private Collider GetBestCollider(GameObject target)
    {
        if (target == null) return null;

        Collider[] cols = target.GetComponentsInChildren<Collider>();
        Vector3 from = transform.position;
        Collider nearestNonTrigger = null;
        Collider nearestAny = null;
        float nearestNonTriggerDist = float.MaxValue;
        float nearestAnyDist = float.MaxValue;

        for (int i = 0; i < cols.Length; i++)
        {
            Collider c = cols[i];
            if (c == null || !c.enabled) continue;

            Vector3 p = GetClosestPointSafe(c, from);
            float d = Vector3.SqrMagnitude(p - from);
            if (d < nearestAnyDist)
            {
                nearestAnyDist = d;
                nearestAny = c;
            }

            if (!c.isTrigger && d < nearestNonTriggerDist)
            {
                nearestNonTriggerDist = d;
                nearestNonTrigger = c;
            }
        }

        return nearestNonTrigger != null ? nearestNonTrigger : nearestAny;
    }

    private Vector3 GetClosestPointSafe(Collider col, Vector3 from)
    {
        if (col == null) return from;

        // Physics.ClosestPoint/Collider.ClosestPoint ne supporte que:
        // BoxCollider, SphereCollider, CapsuleCollider, MeshCollider convex.
        // Fallback bounds pour eviter warnings + blocages IA.
        if (col is BoxCollider || col is SphereCollider || col is CapsuleCollider)
        {
            return col.ClosestPoint(from);
        }

        MeshCollider mesh = col as MeshCollider;
        if (mesh != null)
        {
            if (mesh.convex) return col.ClosestPoint(from);
            return col.bounds.ClosestPoint(from);
        }

        return col.bounds.ClosestPoint(from);
    }

    private float GetEffectiveHitRange()
    {
        if (maxHitRangeOverride > 0f)
        {
            return maxHitRangeOverride;
        }

        if (_thirdPersonController == null)
        {
            return Mathf.Max(1.8f, stoppingDistance);
        }

        if (_harvestMode == HarvestMode.Rocks)
        {
            return Mathf.Max(1.8f, _thirdPersonController.RockBreakRange);
        }

        return Mathf.Max(1.8f, _thirdPersonController.PunchRange);
    }

    private void TrackRegroupStuck(float distanceToPoint)
    {
        if (_state != State.Regrouping) return;

        Vector3 current = transform.position;
        Vector3 delta = current - _lastPositionForStuck;
        delta.y = 0f;
        _lastPositionForStuck = current;

        if (delta.magnitude > Mathf.Max(0.001f, stuckMinMoveDistance))
        {
            _regroupStuckTimer = 0f;
            return;
        }

        _regroupStuckTimer += Time.deltaTime;
        if (_regroupStuckTimer < Mathf.Max(0.2f, regroupStuckTimeout))
        {
            return;
        }

        _regroupStuckTimer = 0f;
        if (snapToRegroupIfStuck)
        {
            Vector3 snapped = transform.position;
            snapped.x = _regroupPoint.x;
            snapped.z = _regroupPoint.z;
            if (_controller != null) _controller.enabled = false;
            transform.position = snapped;
            if (_controller != null) _controller.enabled = true;
        }

        _state = _holdAfterRegroup ? State.HoldingAtPoint : State.Evaluating;
        SetMoveAnim(0f, 0f);
    }

    private void TrackMovingStuck()
    {
        if (_state != State.Moving) return;

        Vector3 current = transform.position;
        Vector3 delta = current - _lastMoveCheckPosition;
        delta.y = 0f;
        _lastMoveCheckPosition = current;

        if (delta.magnitude > Mathf.Max(0.001f, stuckMinMoveDistance))
        {
            _movingStuckTimer = 0f;
            return;
        }

        _movingStuckTimer += Time.deltaTime;
        if (_movingStuckTimer < Mathf.Max(0.2f, movingStuckTimeout))
            return;

        _movingStuckTimer = 0f;
        _targetTree = null;
        _targetRock = null;
        _state = State.Evaluating;
        SetMoveAnim(0f, 0f);
    }
}
