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
        Rocks,
        Fish
    }

    public enum ScenarioPlan
    {
        Adaptive,
        HouseThenFire,
        FireThenHouse
    }

    [Header("Activation")]
    public bool autoStart = true;
    public bool allowManualToggle = true;

    [Header("Perception")]
    public float treeDetectionRadius = 20f;
    public float decisionInterval = 0.25f;
    public LayerMask treeLayerMask = ~0;
    public bool useTreeLayerMask = false;
    [Tooltip("Distance max depuis le point de spawn pour accepter une cible (anti fuite hors zone jouable).")]
    public float maxRoamDistanceFromSpawn = 30f;
    [Tooltip("Distance max depuis la position courante pour accepter une cible.")]
    public float maxTargetDistanceFromCurrent = 20f;

    [Header("Movement")]
    public float stoppingDistance = 1.8f;
    public float moveSpeed = 4.0f;
    public float rotationSpeed = 10.0f;

    [Header("Obstacle Avoidance")]
    public bool enableObstacleAvoidance = true;
    [Tooltip("Layers considereees comme obstacles pour l'IA.")]
    public LayerMask obstacleMask = ~0;
    [Tooltip("Ignorer automatiquement la layer de ce personnage dans la detection d'obstacles.")]
    public bool ignoreSelfLayerInObstacleMask = true;
    [Tooltip("Distance de detection devant l'agent.")]
    public float obstacleCheckDistance = 2.5f;
    [Tooltip("Angle entre chaque tentative de direction alternative.")]
    public float avoidAngleStep = 20f;
    [Tooltip("Nombre max de tentatives gauche/droite.")]
    public int avoidAngleSteps = 4;
    [Tooltip("Rayon de verification (si <= 0, derive du CharacterController).")]
    public float obstacleProbeRadius = 0f;
    [Tooltip("Utilise un CapsuleCast (plus fiable que SphereCast pour CharacterController).")]
    public bool useCapsuleCastForAvoidance = true;

    [Header("Agent Separation")]
    [Tooltip("Evite que les deux agents se poussent/bloquent entre eux.")]
    public bool enableAgentSeparation = true;
    public float separationRadius = 1.0f;
    public float separationStrength = 1.25f;

    [Header("Reactive Unblock")]
    [Tooltip("Si aucun chemin n'est libre, force une tentative de detour regulierement.")]
    public bool enableReactiveUnblock = true;
    [Tooltip("Cadence des tentatives de changement de direction en cas de blocage.")]
    public float blockedTurnCooldown = 0.35f;
    [Tooltip("Angle du detour force quand l'agent est bloque.")]
    public float blockedTurnAngle = 55f;
    [Tooltip("Plus le timer augmente, plus on elargit les tests de direction.")]
    public float blockedExtraSearchAfter = 0.8f;
    [Tooltip("Face a un rocher, applique un debloquage plus agressif (demi-tour/contournement large).")]
    public bool aggressiveRockBypass = true;
    [Tooltip("Angle principal de contournement des rochers.")]
    public float rockBypassAngle = 95f;
    [Tooltip("Temps de verrou de direction pour eviter les hesitations.")]
    public float forcedBypassDuration = 0.45f;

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
    public bool snapToRegroupIfStuck = false;
    [Tooltip("Ignore les demandes de regroupement trop lointaines (evite les sauts hors map).")]
    public bool ignoreFarMeetupPoints = true;
    [Tooltip("Distance max acceptee pour un point de regroupement depuis la position actuelle.")]
    public float maxMeetupDistance = 60f;

    [Header("Safety")]
    [Tooltip("Si l'agent tombe sous ce Y, il est replace au point de depart.")]
    public float fallRespawnY = -20f;
    [Tooltip("Bloque les teleports soudains trop grands en une frame.")]
    public bool preventLargeTeleports = true;
    [Tooltip("Distance max autorisee entre 2 frames avant rollback.")]
    public float maxFrameTeleportDistance = 35f;
    [Tooltip("Limiter l'agent a une zone XZ (anti sortie de map).")]
    public bool clampToWorldBounds = true;
    public Vector2 worldBoundsX = new Vector2(-120f, 120f);
    public Vector2 worldBoundsZ = new Vector2(-120f, 120f);

    [Header("Goals")]
    public int woodGoalAfterHouse = 0;
    public bool stopWhenNoTargetFound = false;
    public bool allowAutonomousBuild = true;
    [Tooltip("Active une machine d'etats basee sur les besoins (bois/pierre/maison/feu).")]
    public bool useNeedsDrivenStateMachine = true;
    [Tooltip("Inclure la construction du feu dans les objectifs autonomes.")]
    public bool includeCampFireGoal = true;
    [Tooltip("Inclure la construction du puits apres le feu.")]
    public bool includeWellGoal = true;
    [Tooltip("Adapter automatiquement les exigences de groupe quand il n'y a qu'un seul personnage.")]
    public bool adaptBuildPeopleRequirementForSolo = true;
    [Tooltip("Niveau de faim sous lequel l'agent va chercher à pêcher.")]
    public float hungerThresholdForFishing = 60f;
    [Tooltip("Pipeline de vie strict: Maison d'abord, puis Feu.")]
    public bool useStrictLifeFlow = true;

    [Header("Pêche IA")]
    [Tooltip("Distance (XZ) à laquelle l'IA s'arrête pour pêcher. Réduit pour forcer l'agent à marcher jusqu'à la rive.")]
    public float fishApproachDistance = 2f;
    [Tooltip("Temps minimum de marche vers le poisson avant que la détection de blocage ne démarre.")]
    public float fishMinWalkTime = 4f;
    [Tooltip("Temps (s) d'immobilité cumulée avant de considérer que l'agent est bloqué à la rive et pêche depuis là.")]
    public float fishStuckTimeout = 5f;
    [Tooltip("Point d'attache du poisson porté (ex : main droite). Si vide, le poisson suit la tête.")]
    public Transform fishCarryPoint;
    [Tooltip("Durée de cuisson du poisson sur le feu (secondes).")]
    public float cookingDuration = 3f;
    [Tooltip("Texte UI affiché quand le poisson est prêt. Optionnel.")]
    public TMPro.TextMeshProUGUI fishReadyText;

    [Header("Scenario Variation")]
    [Tooltip("Change le point de depart a chaque lancement (si des points sont definis).")]
    public bool randomizeStartPointOnPlay = true;
    [Tooltip("Points de depart possibles pour varier les scenarios.")]
    public Transform[] scenarioStartPoints;
    [Tooltip("Autorise une rotation Y aleatoire au demarrage.")]
    public bool randomizeStartYawOnPlay = true;
    [Tooltip("Choisit un plan different a chaque lancement.")]
    public bool randomizePlanOnPlay = false;
    public ScenarioPlan forcedPlan = ScenarioPlan.HouseThenFire;
    [SerializeField] private ScenarioPlan _activePlan = ScenarioPlan.HouseThenFire;

    [Header("Debug")]
    [SerializeField] private HarvestMode _harvestMode = HarvestMode.Trees;

    private enum State { Idle, Evaluating, Moving, Hitting, Regrouping, HoldingAtPoint, PreparingWell, Building, BuildingFire, BuildingWell, GoingToFish, GoingToFire, CookingFish, Done }
    [SerializeField] private State _state = State.Idle;

    private TreeHealth _targetTree;
    private RockHealth _targetRock;
    private FishSwim _targetFish;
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
    private int _animIDGrounded;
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
    private float _lastDistanceToTarget = float.MaxValue;
    private float _noProgressTimer;
    public float noProgressTimeout = 1.6f;
    public float noProgressMinDelta = 0.03f;
    private bool _houseBuiltWhenAutoStarted;
    private float _autoRestartTimer;
    private Vector3 _spawnPosition;
    private Quaternion _spawnRotation;
    private Vector3 _lastSafePosition;
    private float _blockedSteerTimer;
    private float _blockedTurnTimer;
    private int _blockedTurnSign = 1;
    private Vector3 _forcedBypassDirection;
    private float _forcedBypassUntil;
    private float _buildRetryTimer;
    private bool _hasFished;
    private bool _hasChoppedTreeAfterWell;
    private FishSwim _carriedFishSwim;
    private float _cookingTimer;
    private float _fishingStuckTimer;
    private float _fishingWalkTimer;
    private float _fishingPosCheckInterval;
    private Vector3 _fishingPosAtLastCheck;

    private enum AgentNeed
    {
        None,
        GatherWood,
        GatherRocks,
        BuildHouse,
        BuildFire,
        BuildWell,
        GatherFish,
        GoToFire,
        Complete
    }

    private enum LifePhase
    {
        BuildHouse,
        BuildFire,
        BuildWell,
        ChopTreeAfterWell,
        CatchFish,
        RestAtFire,
        Sustain
    }
    [SerializeField] private LifePhase _lifePhase = LifePhase.BuildHouse;

    public bool IsAutoRunning => IsAutoActive();
    public bool IsBuildingState => _state == State.Building || _state == State.BuildingFire || _state == State.BuildingWell;
    public HarvestMode CurrentHarvestMode => _harvestMode;

    private void Start()
    {
        EnsureCoreReferences();
        ConfigureScenarioOnPlay();
        AdaptBuildRequirementsForSoloAgent();

        // FIX : Forcer l'activation des constructions pour empêcher l'IA de sauter l'étape du feu
        includeCampFireGoal = true;
        includeWellGoal = true;
        if (_thirdPersonController != null)
        {
            _thirdPersonController.EnableCampFireBuild = true;
            _thirdPersonController.EnableWellBuild = true;
        }

        RecomputeLifePhase();
        if (moveSpeed < 0.5f) moveSpeed = 4.0f;
        if (stoppingDistance < 0.5f) stoppingDistance = 1.8f;
        if (ignoreSelfLayerInObstacleMask)
        {
            obstacleMask &= ~(1 << gameObject.layer);
        }
        AutoConfigureBoundsFromTerrain();
        _spawnPosition = transform.position;
        _spawnRotation = transform.rotation;
        _lastSafePosition = transform.position;

        _animIDSpeed = Animator.StringToHash("Speed");
        _animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
        _animIDPunch = Animator.StringToHash("punchPlayer");
        _animIDGrounded = Animator.StringToHash("Grounded");

        if (autoStart)
        {
            BeginAutoChop();
        }
    }

    private void Update()
    {
        FailSafeRespawnIfFallen();
        ValidateWorldSafety();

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
        if (_buildRetryTimer > 0f) _buildRetryTimer -= Time.deltaTime;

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
            case State.BuildingFire:
                HandleBuildingFire();
                break;
            case State.PreparingWell:
                HandlePreparingWell();
                break;
            case State.BuildingWell:
                HandleBuildingWell();
                break;
            case State.GoingToFish:
                HandleGoingToFish();
                break;
            case State.GoingToFire:
                HandleGoingToFire();
                break;
            case State.CookingFish:
                HandleCookingFish();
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

    public void EnsureAutoRunning()
    {
        EnsureCoreReferences();
        if (_state == State.Idle || _state == State.Done)
        {
            BeginAutoChop();
        }
    }

    public void SetHarvestModeTrees()
    {
        if (_harvestMode == HarvestMode.Trees) return;
        _harvestMode = HarvestMode.Trees;
        _targetRock = null;
        _targetFish = null;
        if (_state == State.Moving || _state == State.Hitting)
            _state = State.Evaluating;
    }

    public void SetHarvestModeRocks()
    {
        if (_harvestMode == HarvestMode.Rocks) return;
        _harvestMode = HarvestMode.Rocks;
        _targetTree = null;
        _targetFish = null;
        if (_state == State.Moving || _state == State.Hitting)
            _state = State.Evaluating;
    }

    public void SetHarvestModeFish()
    {
        if (_harvestMode == HarvestMode.Fish) return;
        _harvestMode = HarvestMode.Fish;
        _targetTree = null;
        _targetRock = null;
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
        if (!IsValidPoint(point)) return;

        if (ignoreFarMeetupPoints)
        {
            Vector3 a = transform.position;
            Vector3 b = point;
            a.y = 0f;
            b.y = 0f;
            if (Vector3.Distance(a, b) > Mathf.Max(5f, maxMeetupDistance))
            {
                return;
            }
        }

        if (_state == State.Idle || _state == State.Done)
            BeginAutoChop();

        _targetTree = null;
        _targetRock = null;
        _targetFish = null;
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

    public void StopAutoChop()
    {
        _state = State.Idle;
        _targetTree = null;
        _targetRock = null;
        _targetFish = null;
        RestorePlayerControl();
    }

    private void CompleteAutoGoal()
    {
        _state = State.Done;
        _targetTree = null;
        _targetRock = null;
        _targetFish = null;
        RestorePlayerControl();
    }

    private void EvaluateHighLevelGoal()
    {
        if (_thirdPersonController == null)
        {
            StopAutoChop();
            return;
        }

        if (IsBusyState()) return;

        if (!useNeedsDrivenStateMachine)
        {
            EvaluateLegacyGoal();
            return;
        }

        RecomputeLifePhase();
        AgentNeed need = useStrictLifeFlow
            ? DetermineNeedFromLifePhase()
            : DetermineNeedFromScenario();
        switch (need)
        {
            case AgentNeed.BuildHouse:
                StartBuildingStep();
                return;
            case AgentNeed.BuildFire:
                StartBuildingFireStep();
                return;
            case AgentNeed.BuildWell:
                StartBuildingWellStep();
                return;
            case AgentNeed.GatherRocks:
                // Etat dedie: preparation du puits avant la phase de construction.
                if (_lifePhase == LifePhase.BuildWell)
                {
                    StartPreparingWellStep();
                }
                else
                {
                    SetHarvestModeRocks();
                    GoToNextRock();
                }
                return;
            case AgentNeed.GatherWood:
                SetHarvestModeTrees();
                GoToNextTree();
                return;
            case AgentNeed.GatherFish:
                StartGoingToFishStep();
                return;
            case AgentNeed.GoToFire:
                StartGoingToFireStep();
                return;
            case AgentNeed.Complete:
                CompleteAutoGoal();
                return;
            default:
                _state = State.Evaluating;
                SetMoveAnim(0f, 0f);
                return;
        }
    }

    private void StartBuildingStep()
    {
        _state = State.Building;
        _targetTree = null;
        _targetRock = null;
        _targetFish = null;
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

        // Si les ressources ont change entre-temps (ex: feu priorise), revenir en evaluation
        // pour recolter ce qu'il manque au lieu de boucler indéfiniment sur Cube2maison.
        if (_thirdPersonController.TreesDestroyed < Mathf.Max(1, _thirdPersonController.HouseBuildCost))
        {
            _state = State.Evaluating;
            _decisionTimer = 0f;
            return;
        }

        // Si on est deja sur la cible, tenter la construction immediatement.
        if (_thirdPersonController.TryBuildHouseAtHomeTarget(true))
        {
            _state = State.Evaluating;
            _decisionTimer = 0f;
            return;
        }

        _thirdPersonController.StartGoHome(false);
    }

    private void StartBuildingFireStep()
    {
        if (_thirdPersonController == null) return;
        _state = State.BuildingFire;
        _targetTree = null;
        _targetRock = null;
        _targetFish = null;
        _thirdPersonController.enabled = false;
#if ENABLE_INPUT_SYSTEM
        if (_playerInput != null) _playerInput.enabled = false;
#endif
    }

    private void StartPreparingWellStep()
    {
        if (_thirdPersonController == null) return;
        _state = State.PreparingWell;
        _targetTree = null;
        _targetFish = null;
    }

    private void HandlePreparingWell()
    {
        if (_thirdPersonController == null)
        {
            StopAutoChop();
            return;
        }

        if (IsWellBuilt())
        {
            _state = State.Evaluating;
            _decisionTimer = 0f;
            return;
        }

        if (!_thirdPersonController.EnableWellBuild)
        {
            _state = State.Evaluating;
            _decisionTimer = 0f;
            return;
        }

        if (CanAffordWellNow())
        {
            StartBuildingWellStep();
            return;
        }

        SetHarvestModeRocks();
        GoToNextRock();
    }

    private void HandleBuildingFire()
    {
        if (_thirdPersonController == null)
        {
            StopAutoChop();
            return;
        }

        if (IsCampFireBuilt())
        {
            _state = State.Evaluating;
            _decisionTimer = 0f;
            SetMoveAnim(0f, 0f);
            return;
        }

        if (_buildRetryTimer > 0f) return;

        if (!CanAffordCampFireNow())
        {
            _state = State.Evaluating;
            _decisionTimer = 0f;
            return;
        }

        if (_thirdPersonController.TryBuildCampFireAtFireTarget(false))
        {
            _state = State.Evaluating;
            _decisionTimer = 0f;
            SetMoveAnim(0f, 0f);
            return;
        }

        if (!_thirdPersonController.TryGetFireTargetPosition(out Vector3 fireTargetPosition))
        {
            _state = State.Evaluating;
            _buildRetryTimer = 0.75f;
            return;
        }

        Vector3 toTarget = fireTargetPosition - transform.position;
        toTarget.y = 0f;
        float buildDistance = Mathf.Max(0.8f, _thirdPersonController.FireBuildDistance);
        if (toTarget.magnitude <= buildDistance)
        {
            _thirdPersonController.TryBuildCampFireAtFireTarget(false);
            _buildRetryTimer = 0.5f;
            return;
        }

        MoveToward(toTarget.normalized);
    }

    private void StartBuildingWellStep()
    {
        if (_thirdPersonController == null) return;
        _state = State.BuildingWell;
        _targetTree = null;
        _targetRock = null;
        _targetFish = null;
        _thirdPersonController.enabled = false;
#if ENABLE_INPUT_SYSTEM
        if (_playerInput != null) _playerInput.enabled = false;
#endif
    }

    private void StartGoingToFishStep()
    {
        if (_thirdPersonController == null) return;
        _state = State.GoingToFish;
        _harvestMode = HarvestMode.Fish;
        _targetTree = null;
        _targetRock = null;
        _targetFish = null;
        _hitTimer = firstHitDelay;
        _movingStuckTimer = 0f;
        _fishingStuckTimer = 0f;
        _fishingWalkTimer = 0f;
        _fishingPosCheckInterval = 0f;
        _fishingPosAtLastCheck = transform.position;
        _thirdPersonController.enabled = false;
#if ENABLE_INPUT_SYSTEM
        if (_playerInput != null) _playerInput.enabled = false;
#endif
    }

    private void HandleGoingToFish()
    {
        if (_thirdPersonController == null) { StopAutoChop(); return; }

        // Déjà pêché → retour évaluation (passera à RestAtFire)
        if (_hasFished)
        {
            _state = State.Evaluating;
            _decisionTimer = 0f;
            SetMoveAnim(0f, 0f);
            return;
        }

        // Trouver une cible si on n'en a pas
        if (_targetFish == null || !_targetFish.IsAvailable)
        {
            _targetFish = FindNearestFish();
            if (_targetFish == null)
            {
                    Debug.LogWarning($"[AutoTreeChopper] Aucun poisson trouvé ! On ignore la pêche pour débloquer l'IA.");
                    _hasFished = true; // Sécurité : on simule qu'il a pêché pour éviter la boucle infinie
                SetMoveAnim(0f, 0f);
                _state = State.Evaluating;
                return;
            }
            _hitTimer = firstHitDelay;
            _fishingStuckTimer = 0f;
            _fishingWalkTimer = 0f;
            _fishingPosCheckInterval = 0f;
            _fishingPosAtLastCheck = transform.position;
        }

        Vector3 flatDir = _targetFish.transform.position - transform.position;
        flatDir.y = 0f;
        float dist = flatDir.magnitude;

        // Approche : s'arrête quand à portée OU quand bloqué (rive d'un lac)
        float approachDist = Mathf.Max(stoppingDistance, fishApproachDistance);

        // Toujours incrémenter le timer de marche
        _fishingWalkTimer += Time.deltaTime;

        // Détection de blocage par fenêtre de 1s — ne démarre qu'après fishMinWalkTime (min 3s hardcodé)
        // Résistant aux micro-oscillations contre un arbre/rocher
        float effectiveMinWalk = Mathf.Max(3f, fishMinWalkTime);
        if (dist > approachDist && _fishingWalkTimer >= effectiveMinWalk)
        {
            _fishingPosCheckInterval += Time.deltaTime;
            if (_fishingPosCheckInterval >= 1f)
            {
                Vector3 delta = transform.position - _fishingPosAtLastCheck;
                delta.y = 0f;
                if (delta.magnitude < 0.4f) // moins de 0.4m en 1s = bloqué
                    _fishingStuckTimer += 1f;
                else
                    _fishingStuckTimer = 0f;
                _fishingPosAtLastCheck = transform.position;
                _fishingPosCheckInterval = 0f;
            }
        }

        bool atFishingSpot = dist <= approachDist || _fishingStuckTimer >= fishStuckTimeout;

        if (!atFishingSpot)
        {
            if (_fishingWalkTimer < Time.deltaTime * 2f)
                Debug.Log($"[Fishing] Début marche vers {_targetFish.name}. Dist={dist:F1}m minWalk={Mathf.Max(3f,fishMinWalkTime):F1}s");
            // Mouvement direct sans steering complexe — évite l'oscillation sur place
            MoveDirectly(flatDir.normalized);
            return;
        }

        Debug.Log($"[Fishing] Sur le spot! Dist={dist:F1}m approchDist={approachDist:F1}m walkTimer={_fishingWalkTimer:F1}s stuckTimer={_fishingStuckTimer:F1}s timeout={fishStuckTimeout:F1}s");

        // Sur le spot de pêche : orienter vers le poisson, appliquer animation, attraper
        if (flatDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(flatDir.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        ApplyGravity();
        _controller.Move(Vector3.up * _verticalVelocity * Time.deltaTime);
        SetMoveAnim(0f, 0f);

        _hitTimer -= Time.deltaTime;
        if (_hitTimer > 0f) return;

        _hitTimer = hitInterval;

        // Animation de frappe
        if (_hasAnimator)
            _animator.SetTrigger(_animIDPunch);

        // Capture le poisson et le porte jusqu'au feu
        if (_targetFish != null && _targetFish.IsAvailable)
        {
            GameObject fishObj = _targetFish.CatchForCarry(gameObject);
            if (fishObj != null)
            {
                // Attache le poisson au point de portage (main) ou au-dessus de la tête par défaut
                Transform attachTo = fishCarryPoint != null ? fishCarryPoint : transform;
                fishObj.transform.SetParent(attachTo);
                fishObj.transform.localPosition = fishCarryPoint != null ? Vector3.zero : new Vector3(0.3f, 1.6f, 0.4f);
                fishObj.transform.localRotation = Quaternion.Euler(0f, 90f, 20f);
                _carriedFishSwim = _targetFish;

                _hasFished = true;
                _targetFish = null;
                _state = State.Evaluating;
                _decisionTimer = 0f;
                SetMoveAnim(0f, 0f);
            }
        }
    }

    private void HandleBuildingWell()
    {
        if (_thirdPersonController == null)
        {
            StopAutoChop();
            return;
        }

        if (IsWellBuilt())
        {
            SetMoveAnim(0f, 0f);
            TransitionAfterWell();
            return;
        }

        if (_buildRetryTimer > 0f) return;

        if (!CanAffordWellNow())
        {
            _state = State.Evaluating;
            _decisionTimer = 0f;
            return;
        }

        if (_thirdPersonController.TryBuildWellAtWellTarget(false))
        {
            SetMoveAnim(0f, 0f);
            TransitionAfterWell();
            return;
        }

        if (!_thirdPersonController.TryGetWellTargetPosition(out Vector3 wellTargetPosition))
        {
            _state = State.Evaluating;
            _buildRetryTimer = 0.75f;
            return;
        }

        Vector3 toTarget = wellTargetPosition - transform.position;
        toTarget.y = 0f;
        float buildDistance = Mathf.Max(0.8f, _thirdPersonController.WellBuildDistance);
        if (toTarget.magnitude <= buildDistance)
        {
            _thirdPersonController.TryBuildWellAtWellTarget(false);
            _buildRetryTimer = 0.5f;
            return;
        }

        MoveToward(toTarget.normalized);
    }

    // Appelé dès que le puits est confirmé construit — court-circuite l'évaluation.
    private void TransitionAfterWell()
    {
        // On laisse l'IA repasser en mode Evaluation normale
        // Elle ira couper un arbre puis pêcher grâce à RecomputeLifePhase.
        _state = State.Evaluating;
        _decisionTimer = 0f;
    }

    private void StartGoingToFireStep()
    {
        if (_thirdPersonController == null) return;
        _state = State.GoingToFire;
        _targetTree = null;
        _targetRock = null;
        _targetFish = null;

        _lastMoveCheckPosition = transform.position;
        _movingStuckTimer = 0f;
        Debug.Log("[Fire] StartGoingToFireStep appelé — lifePhase=" + _lifePhase + " hasFished=" + _hasFished);
    }

    private void HandleGoingToFire()
    {
        if (_thirdPersonController == null)
        {
            StopAutoChop();
            return;
        }

        // Obtenir la position du feu ; si TryGetFireTargetPosition échoue (EnableCampFireBuild=false),
        // on tente directement l'objet CampFireToShow pour ne pas bloquer le cycle.
        if (!_thirdPersonController.TryGetFireTargetPosition(out Vector3 firePos))
        {
            if (_thirdPersonController.CampFireToShow != null
                && _thirdPersonController.CampFireToShow.activeInHierarchy)
            {
                firePos = _thirdPersonController.CampFireToShow.transform.position;
                Debug.Log("[Fire] TryGetFireTargetPosition échoué — fallback CampFireToShow utilisé.");
            }
            else
            {
                Debug.LogWarning("[Fire] Impossible de trouver le feu — CampFireToShow null ou inactif. CompleteAutoGoal.");
                CompleteAutoGoal();
                return;
            }
        }
        else
        {
            Debug.Log($"[Fire] Position feu trouvée : {firePos}  dist={Vector3.Distance(transform.position, firePos):F1}m");
        }

        Vector3 toTarget = firePos - transform.position;
        toTarget.y = 0f;

        // S'arrête à côté du feu
        if (toTarget.magnitude <= 2.5f)
        {
            SetMoveAnim(0f, 0f);
            if (_carriedFishSwim != null)
            {
                // Pose le poisson sur le feu et démarre la cuisson
                _carriedFishSwim.transform.SetParent(null);
                _carriedFishSwim.transform.position = firePos + Vector3.up * 0.25f;
                _carriedFishSwim.transform.rotation = Quaternion.Euler(0f, 0f, 90f);
                _cookingTimer = cookingDuration;
                _state = State.CookingFish;
                return;
            }
            CompleteAutoGoal();
            return;
        }

        MoveDirectly(toTarget.normalized);
    }

    private void HandleCookingFish()
    {
        _cookingTimer -= Time.deltaTime;
        if (_cookingTimer > 0f) return;

        // Cuisson terminée : le personnage mange le poisson
        if (_carriedFishSwim != null)
        {
            _carriedFishSwim.EatFish(gameObject);
            _carriedFishSwim.CookAtFire();
            _carriedFishSwim = null;
        }

        // Affiche "Poisson prêt !" si un texte UI est assigné
        if (fishReadyText != null)
        {
            fishReadyText.text = "Poisson prêt !";
            fishReadyText.gameObject.SetActive(true);
            Invoke(nameof(HideFishReadyText), 2.5f);
        }

        // Déclenche la nuit maintenant que tout est accompli
        if (DayNightCycle.Instance != null)
            DayNightCycle.Instance.TriggerNight();

        CompleteAutoGoal();
    }

    private void HideFishReadyText()
    {
        if (fishReadyText != null)
            fishReadyText.gameObject.SetActive(false);
    }

    private bool IsBusyState()
    {
        return _state == State.Moving
            || _state == State.Hitting
            || _state == State.Regrouping
            || _state == State.HoldingAtPoint
            || _state == State.PreparingWell
            || _state == State.Building
            || _state == State.BuildingFire
            || _state == State.BuildingWell
            || _state == State.GoingToFish
            || _state == State.GoingToFire
            || _state == State.CookingFish;
    }

    private void EvaluateLegacyGoal()
    {
        if (_harvestMode == HarvestMode.Rocks)
        {
            GoToNextRock();
            return;
        }

        if (!allowAutonomousBuild)
        {
            GoToNextTree();
            return;
        }

        bool houseBuilt = IsHouseBuilt();
        int currentWood = _thirdPersonController.TreesDestroyed;
        int woodNeededForHouse = Mathf.Max(1, _thirdPersonController.HouseBuildCost);

        if (!houseBuilt && currentWood >= woodNeededForHouse && _state != State.Building)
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

        GoToNextTree();
    }

    private AgentNeed DetermineNeedFromScenario()
    {
        if (_thirdPersonController == null) return AgentNeed.None;
        if (!allowAutonomousBuild)
        {
            return _harvestMode == HarvestMode.Rocks ? AgentNeed.GatherRocks : AgentNeed.GatherWood;
        }

        bool houseBuilt = IsHouseBuilt();
        bool fireEnabled = includeCampFireGoal && _thirdPersonController.EnableCampFireBuild;
        bool fireBuilt = IsCampFireBuilt();

        int wood = _thirdPersonController.TreesDestroyed;
        int rocks = _thirdPersonController.RocksDestroyed;
        int houseWoodCost = Mathf.Max(1, _thirdPersonController.HouseBuildCost);
        int fireWoodCost = Mathf.Max(0, _thirdPersonController.CampFireBuildCost);
        int fireRockCost = Mathf.Max(0, _thirdPersonController.CampFireRockCost);

        bool needHouse = allowAutonomousBuild && !houseBuilt;
        bool needFire = allowAutonomousBuild && fireEnabled && !fireBuilt;
        if (needFire && !_thirdPersonController.TryGetFireTargetPosition(out _))
        {
            needFire = false;
        }

        if (_activePlan == ScenarioPlan.HouseThenFire)
        {
            if (needHouse)
            {
                if (wood >= houseWoodCost) return AgentNeed.BuildHouse;
                return AgentNeed.GatherWood;
            }

            if (needFire)
            {
                if (wood < fireWoodCost) return AgentNeed.GatherWood;
                if (rocks < fireRockCost) return AgentNeed.GatherRocks;
                return AgentNeed.BuildFire;
            }
        }
        else if (_activePlan == ScenarioPlan.FireThenHouse)
        {
            if (needFire)
            {
                if (wood < fireWoodCost) return AgentNeed.GatherWood;
                if (rocks < fireRockCost) return AgentNeed.GatherRocks;
                return AgentNeed.BuildFire;
            }

            if (needHouse)
            {
                if (wood >= houseWoodCost) return AgentNeed.BuildHouse;
                return AgentNeed.GatherWood;
            }
        }
        else
        {
            if (needHouse && wood >= houseWoodCost)
            {
                return AgentNeed.BuildHouse;
            }

            if (needFire && wood >= fireWoodCost && rocks >= fireRockCost)
            {
                return AgentNeed.BuildFire;
            }

            int woodShortage = 0;
            int rockShortage = 0;
            if (needHouse) woodShortage = Mathf.Max(woodShortage, houseWoodCost - wood);
            if (needFire)
            {
                woodShortage = Mathf.Max(woodShortage, fireWoodCost - wood);
                rockShortage = Mathf.Max(rockShortage, fireRockCost - rocks);
            }

            if (woodShortage <= 0 && rockShortage <= 0)
            {
                if (needHouse) return AgentNeed.BuildHouse;
                if (needFire) return AgentNeed.BuildFire;
            }

            if (woodShortage > rockShortage) return AgentNeed.GatherWood;
            if (rockShortage > 0) return AgentNeed.GatherRocks;
            if (woodShortage > 0) return AgentNeed.GatherWood;
        }

        bool canCompleteBecauseHouseBuilt = houseBuilt && !_houseBuiltWhenAutoStarted;
        if (canCompleteBecauseHouseBuilt && wood >= Mathf.Max(0, woodGoalAfterHouse))
        {
            return AgentNeed.Complete;
        }

        if (!needHouse && !needFire)
        {
            return stopWhenNoTargetFound ? AgentNeed.Complete : AgentNeed.GatherWood;
        }

        if (needFire && rocks < fireRockCost) return AgentNeed.GatherRocks;
        return AgentNeed.GatherWood;
    }

    private void RecomputeLifePhase()
    {
        if (_thirdPersonController == null)
        {
            _lifePhase = LifePhase.Sustain;
            return;
        }

        bool houseBuilt = IsHouseBuilt();
        bool fireGoalEnabled = includeCampFireGoal && _thirdPersonController.EnableCampFireBuild;
        bool fireBuilt = IsCampFireBuilt();
        bool wellGoalEnabled = includeWellGoal && _thirdPersonController.EnableWellBuild;
        bool wellBuilt = IsWellBuilt();

        if (!houseBuilt)
        {
            _lifePhase = LifePhase.BuildHouse;
            return;
        }

        if (fireGoalEnabled && !fireBuilt)
        {
            _lifePhase = LifePhase.BuildFire;
            return;
        }

        if (wellGoalEnabled && !wellBuilt)
        {
            _lifePhase = LifePhase.BuildWell;
            return;
        }

        if (!_hasChoppedTreeAfterWell)
        {
            _lifePhase = LifePhase.ChopTreeAfterWell;
            return;
        }

        if (!_hasFished)
        {
            _lifePhase = LifePhase.CatchFish;
            return;
        }

        _lifePhase = LifePhase.RestAtFire;
    }

    private AgentNeed DetermineNeedFromLifePhase()
    {
        if (_thirdPersonController == null) return AgentNeed.None;

        int wood = _thirdPersonController.TreesDestroyed;
        int rocks = _thirdPersonController.RocksDestroyed;
        int houseWoodCost = Mathf.Max(1, _thirdPersonController.HouseBuildCost);
        int fireWoodCost = Mathf.Max(0, _thirdPersonController.CampFireBuildCost);
        int fireRockCost = Mathf.Max(0, _thirdPersonController.CampFireRockCost);
        int wellWoodCost = Mathf.Max(0, _thirdPersonController.WellWoodCost);
        int wellRockCost = Mathf.Max(0, _thirdPersonController.WellBuildCost);
        switch (_lifePhase)
        {
            case LifePhase.BuildHouse:
                if (!_thirdPersonController.EnableHouseBuild) return AgentNeed.GatherWood;
                if (wood >= houseWoodCost) return AgentNeed.BuildHouse;
                return AgentNeed.GatherWood;

            case LifePhase.BuildFire:
                if (!_thirdPersonController.EnableCampFireBuild) return AgentNeed.Complete;
                if (wood < fireWoodCost) return AgentNeed.GatherWood;
                if (rocks < fireRockCost) return AgentNeed.GatherRocks;
                return AgentNeed.BuildFire;

            case LifePhase.BuildWell:
                if (!_thirdPersonController.EnableWellBuild) return AgentNeed.Complete;
                if (wood < wellWoodCost) return AgentNeed.GatherWood;
                if (rocks < wellRockCost) return AgentNeed.GatherRocks;
                return AgentNeed.BuildWell;

            case LifePhase.ChopTreeAfterWell:
                return AgentNeed.GatherWood;

            case LifePhase.CatchFish:
                return AgentNeed.GatherFish;

            case LifePhase.RestAtFire:
                return AgentNeed.GoToFire;

            default:
                if (_thirdPersonController.CurrentHunger < hungerThresholdForFishing) return AgentNeed.GatherFish;
                if (stopWhenNoTargetFound) return AgentNeed.Complete;
                return AgentNeed.GatherWood;
        }
    }

    private bool CanAffordCampFireNow()
    {
        if (_thirdPersonController == null) return false;
        if (!_thirdPersonController.EnableCampFireBuild) return false;
        return _thirdPersonController.TreesDestroyed >= Mathf.Max(0, _thirdPersonController.CampFireBuildCost)
            && _thirdPersonController.RocksDestroyed >= Mathf.Max(0, _thirdPersonController.CampFireRockCost);
    }

    private bool IsCampFireBuilt()
    {
        if (_thirdPersonController == null) return false;
        return _thirdPersonController.IsCampFireBuilt;
    }

    private bool CanAffordWellNow()
    {
        if (_thirdPersonController == null) return false;
        if (!_thirdPersonController.EnableWellBuild) return false;
        return _thirdPersonController.TreesDestroyed >= Mathf.Max(0, _thirdPersonController.WellWoodCost)
            && _thirdPersonController.RocksDestroyed >= Mathf.Max(0, _thirdPersonController.WellBuildCost);
    }

    private bool IsWellBuilt()
    {
        if (_thirdPersonController == null) return false;
        return _thirdPersonController.IsWellBuilt;
    }

    private void ConfigureScenarioOnPlay()
    {
        if (randomizePlanOnPlay)
        {
            _activePlan = (ScenarioPlan)Random.Range(0, 3);
        }
        else
        {
            _activePlan = forcedPlan;
        }

        if (!randomizeStartPointOnPlay || scenarioStartPoints == null || scenarioStartPoints.Length == 0)
        {
            return;
        }

        int index = Random.Range(0, scenarioStartPoints.Length);
        Transform point = scenarioStartPoints[index];
        if (point == null) return;

        Quaternion targetRotation = point.rotation;
        if (randomizeStartYawOnPlay)
        {
            float randomYaw = Random.Range(0f, 360f);
            targetRotation = Quaternion.Euler(0f, randomYaw, 0f);
        }

        if (_controller != null) _controller.enabled = false;
        transform.SetPositionAndRotation(point.position, targetRotation);
        if (_controller != null) _controller.enabled = true;
    }

    private void AdaptBuildRequirementsForSoloAgent()
    {
        if (!adaptBuildPeopleRequirementForSolo || _thirdPersonController == null) return;
        _thirdPersonController.MinPeopleAtHomeToBuildHouse = 1;
        _thirdPersonController.MinPeopleAtFireToBuildCampFire = 1;
    }

    private void HandleRegrouping()
    {
        if (_thirdPersonController != null && _thirdPersonController.enabled)
            _thirdPersonController.enabled = false;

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
        if (_thirdPersonController != null && _thirdPersonController.enabled)
            _thirdPersonController.enabled = false;

        if (!HasValidCurrentTarget())
        {
            _state = State.Evaluating;
            _lastDistanceToTarget = float.MaxValue;
            _noProgressTimer = 0f;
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

        // La pêche est gérée exclusivement par HandleGoingToFish — jamais depuis PerformHit
        if (_harvestMode == HarvestMode.Fish)
        {
            Debug.LogWarning("[AutoTreeChopper] PerformHit appelé en mode Fish — ça ne devrait pas arriver. State=" + _state);
            return;
        }

        if (_targetTree != null)
        {
            bool destroyed = _targetTree.TakeDamage(treeDamagePerHit, gameObject);
            if (destroyed && _lifePhase == LifePhase.ChopTreeAfterWell)
            {
                _hasChoppedTreeAfterWell = true;
                _targetTree = null; // Force une réévaluation immédiate
                _state = State.Evaluating;
                _decisionTimer = 0f;
            }
        }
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
        _targetFish = null;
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
        _targetFish = null;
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

        TreeHealth[] all = FindObjectsByType<TreeHealth>(FindObjectsSortMode.None);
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
            if (!IsTargetReachableForRoam(tree.transform.position)) continue;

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
            if (!IsTargetReachableForRoam(tree.transform.position)) continue;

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
        RockHealth[] all = FindObjectsByType<RockHealth>(FindObjectsSortMode.None);
        RockHealth nearest = null;
        float minDist = float.MaxValue;

        for (int i = 0; i < all.Length; i++)
        {
            RockHealth rock = all[i];
            if (!IsRockAvailable(rock)) continue;
            if (!IsTargetReachableForRoam(rock.transform.position)) continue;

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

    private FishSwim FindNearestFish()
    {
        FishSwim[] all = FindObjectsByType<FishSwim>(FindObjectsSortMode.None);

        // AUTO-SETUP : si aucun FishSwim actif, cherche des objets nommés "fish/poisson/saumon"
        if (all == null || all.Length == 0)
        {
            GameObject[] allObjects = FindObjectsByType<GameObject>(FindObjectsSortMode.None);
            int setupCount = 0;
            for (int i = 0; i < allObjects.Length; i++)
            {
                GameObject go = allObjects[i];
                if (go == null || !go.activeInHierarchy) continue;

                string lowerName = go.name.ToLowerInvariant();
                // Parent "zone" contenant des poissons → tous ses enfants directs
                if (lowerName.Contains("zone") && (lowerName.Contains("fish") || lowerName.Contains("poisson") || lowerName.Contains("lac")))
                {
                    foreach (Transform child in go.transform)
                    {
                        SetupFishObject(child.gameObject);
                        setupCount++;
                    }
                }
                // Objet individuel nommé fish/poisson/saumon/clownfish…
                else if (lowerName.Contains("fish") || lowerName.Contains("poisson") || lowerName.Contains("saumon"))
                {
                    SetupFishObject(go);
                    setupCount++;
                }
            }

            all = FindObjectsByType<FishSwim>(FindObjectsSortMode.None);
            if (setupCount > 0)
                Debug.Log($"[AutoTreeChopper] Auto-setup : {setupCount} objet(s) configuré(s) comme poisson. FishSwim trouvés après setup : {all.Length}");
            else
                Debug.LogWarning("[AutoTreeChopper] Aucun objet 'fish/poisson/saumon' trouvé dans la scène. Ajoute le composant FishSwim manuellement à tes poissons, ou nomme-les 'fish01', 'fish02', etc.");
        }

        FishSwim nearest = null;
        float minDist = float.MaxValue;

        for (int i = 0; i < all.Length; i++)
        {
            FishSwim fish = all[i];
            if (!fish.IsAvailable) continue;

            float d = Vector3.Distance(transform.position, fish.transform.position);
            if (d < minDist)
            {
                minDist = d;
                nearest = fish;
            }
        }

        if (nearest != null)
            Debug.Log($"[AutoTreeChopper] Poisson cible trouvé : {nearest.name} à {minDist:F1}m");

        return nearest;
    }

    private void SetupFishObject(GameObject go)
    {
        if (go.GetComponent<FishSwim>() == null)
        {
            FishSwim fs = go.AddComponent<FishSwim>();
            fs.distance = 0.5f; // Petite nage
        }
        if (go.GetComponent<Collider>() == null)
        {
            SphereCollider sc = go.AddComponent<SphereCollider>();
            sc.isTrigger = true;
            sc.radius = 1.5f; // Hitbox plus généreuse pour garantir la pêche
        }
    }

    private bool HasValidCurrentTarget()
    {
        if (_harvestMode == HarvestMode.Rocks)
            return IsRockAvailable(_targetRock);
        if (_harvestMode == HarvestMode.Fish)
            return _targetFish != null && _targetFish.IsAvailable;
        return _targetTree != null && _targetTree.IsAvailable;
    }

    private Vector3 GetCurrentTargetPosition()
    {
        if (_harvestMode == HarvestMode.Rocks && _targetRock != null)
            return _targetRock.transform.position;

        if (_harvestMode == HarvestMode.Fish && _targetFish != null)
            return _targetFish.transform.position;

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

        if (!_hasAnimator || _animator == null)
        {
            _hasAnimator = TryGetComponent(out _animator);
            if (!_hasAnimator || _animator == null)
            {
                _animator = GetComponentInChildren<Animator>();
                _hasAnimator = _animator != null;
            }
            if (!_hasAnimator || _animator == null)
            {
                _animator = GetComponentInParent<Animator>();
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

        Vector3 steeredDirection = GetSteeredDirection(direction.normalized);
        steeredDirection = ApplyAgentSeparation(steeredDirection);

        if (Time.time < _forcedBypassUntil && _forcedBypassDirection.sqrMagnitude > 0.0001f)
        {
            steeredDirection = _forcedBypassDirection;
        }

        if (steeredDirection.sqrMagnitude < 0.0001f)
        {
            if (!TryReactiveUnblock(direction.normalized, out steeredDirection))
            {
                SetMoveAnim(0f, 0f);
                return;
            }
        }
        else
        {
            _blockedSteerTimer = 0f;
        }

        Quaternion targetRot = Quaternion.LookRotation(steeredDirection);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);

        ApplyGravity();
        Vector3 move = steeredDirection * moveSpeed * Time.deltaTime + Vector3.up * _verticalVelocity * Time.deltaTime;
        _controller.Move(move);
        SetMoveAnim(moveSpeed, 1f);
    }

    // Mouvement direct vers une direction — sans GetSteeredDirection ni ApplyAgentSeparation.
    // Utilisé pour la pêche afin d'éviter l'oscillation qui empêche d'atteindre la rive.
    private void MoveDirectly(Vector3 direction)
    {
        if (direction.sqrMagnitude < 0.0001f) { SetMoveAnim(0f, 0f); return; }
        Quaternion targetRot = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        ApplyGravity();
        Vector3 move = direction * moveSpeed * Time.deltaTime + Vector3.up * _verticalVelocity * Time.deltaTime;
        _controller.Move(move);
        SetMoveAnim(moveSpeed, 1f);
    }

    private void SetMoveAnim(float speed, float motion)
    {
        if (!_hasAnimator || _animator == null)
        {
            Debug.LogWarning($"[ATC:{gameObject.name}] SetMoveAnim SKIP speed={speed} hasAnim={_hasAnimator} anim={(_animator != null ? _animator.name : "NULL")}");
            return;
        }
        _animator.SetFloat(_animIDSpeed, speed);
        _animator.SetFloat(_animIDMotionSpeed, motion);
        _animator.SetBool(_animIDGrounded, true);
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

        if (_harvestMode == HarvestMode.Fish && _targetFish != null)
        {
            Collider col = GetBestCollider(_targetFish.gameObject);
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

        if (_harvestMode == HarvestMode.Fish)
        {
            return Mathf.Max(1.8f, _thirdPersonController.FishCatchRange);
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
        if (_state != State.Moving && _state != State.GoingToFire) return;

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
        _targetFish = null;
        _state = State.Evaluating;
        SetMoveAnim(0f, 0f);
        _lastDistanceToTarget = float.MaxValue;
        _noProgressTimer = 0f;
    }

    private void TrackTargetProgress(float currentDistanceToTarget)
    {
        if (_state != State.Moving) return;
        if (currentDistanceToTarget >= float.MaxValue * 0.5f) return;

        if (_lastDistanceToTarget == float.MaxValue)
        {
            _lastDistanceToTarget = currentDistanceToTarget;
            _noProgressTimer = 0f;
            return;
        }

        float improvement = _lastDistanceToTarget - currentDistanceToTarget;
        if (improvement >= Mathf.Max(0.001f, noProgressMinDelta))
        {
            _noProgressTimer = 0f;
            _lastDistanceToTarget = currentDistanceToTarget;
            return;
        }

        _noProgressTimer += Time.deltaTime;
        _lastDistanceToTarget = currentDistanceToTarget;
        if (_noProgressTimer < Mathf.Max(0.4f, noProgressTimeout)) return;

        // Meme effet que "Y" mais auto: on relance proprement la boucle IA.
        _noProgressTimer = 0f;
        _lastDistanceToTarget = float.MaxValue;
        _targetTree = null;
        _targetRock = null;
        _targetFish = null;
        _state = State.Evaluating;
        _decisionTimer = 0f;
        SetMoveAnim(0f, 0f);
    }

    private void LateUpdate()
    {
        if (_state == State.Moving)
        {
            TrackTargetProgress(GetDistanceToCurrentTarget());
        }
        else
        {
            _lastDistanceToTarget = float.MaxValue;
            _noProgressTimer = 0f;
        }
    }

    private bool IsValidPoint(Vector3 point)
    {
        return !(float.IsNaN(point.x) || float.IsNaN(point.y) || float.IsNaN(point.z)
            || float.IsInfinity(point.x) || float.IsInfinity(point.y) || float.IsInfinity(point.z));
    }

    private void FailSafeRespawnIfFallen()
    {
        if (transform.position.y >= fallRespawnY) return;

        Vector3 respawn = _spawnPosition;
        respawn.y = Mathf.Max(respawn.y, 0.5f);

        if (_controller != null) _controller.enabled = false;
        transform.SetPositionAndRotation(respawn, _spawnRotation);
        if (_controller != null) _controller.enabled = true;

        _verticalVelocity = 0f;
        _targetTree = null;
        _targetRock = null;
        _targetFish = null;
        _state = State.Evaluating;
        _decisionTimer = 0f;
        SetMoveAnim(0f, 0f);
    }

    private void ValidateWorldSafety()
    {
        Vector3 current = transform.position;
        Vector3 flatCurrent = current;
        Vector3 flatLast = _lastSafePosition;
        flatCurrent.y = 0f;
        flatLast.y = 0f;

        if (preventLargeTeleports)
        {
            float maxDist = Mathf.Max(1f, Mathf.Min(maxFrameTeleportDistance, 12f));
            if (Vector3.Distance(flatLast, flatCurrent) > maxDist)
            {
                if (_controller != null) _controller.enabled = false;
                transform.SetPositionAndRotation(_lastSafePosition, transform.rotation);
                if (_controller != null) _controller.enabled = true;

                _targetTree = null;
                _targetRock = null;
                _targetFish = null;
                _state = State.Evaluating;
                _decisionTimer = 0f;
                SetMoveAnim(0f, 0f);
                return;
            }
        }

        if (clampToWorldBounds)
        {
            float minX = Mathf.Min(worldBoundsX.x, worldBoundsX.y);
            float maxX = Mathf.Max(worldBoundsX.x, worldBoundsX.y);
            float minZ = Mathf.Min(worldBoundsZ.x, worldBoundsZ.y);
            float maxZ = Mathf.Max(worldBoundsZ.x, worldBoundsZ.y);
            float clampedX = Mathf.Clamp(current.x, minX, maxX);
            float clampedZ = Mathf.Clamp(current.z, minZ, maxZ);

            if (!Mathf.Approximately(clampedX, current.x) || !Mathf.Approximately(clampedZ, current.z))
            {
                Vector3 clamped = current;
                clamped.x = clampedX;
                clamped.z = clampedZ;
                if (_controller != null) _controller.enabled = false;
                transform.SetPositionAndRotation(clamped, transform.rotation);
                if (_controller != null) _controller.enabled = true;
            }
        }

        _lastSafePosition = transform.position;
    }

    private Vector3 GetSteeredDirection(Vector3 desiredDirection)
    {
        if (!enableObstacleAvoidance || desiredDirection.sqrMagnitude < 0.0001f)
            return desiredDirection;

        if (!IsPathBlocked(desiredDirection))
            return desiredDirection;

        int steps = Mathf.Clamp(avoidAngleSteps, 1, 12);
        if (_blockedSteerTimer >= Mathf.Max(0.1f, blockedExtraSearchAfter))
            steps = Mathf.Clamp(steps + 3, 1, 16);
        float stepAngle = Mathf.Clamp(avoidAngleStep, 5f, 60f);

        for (int i = 1; i <= steps; i++)
        {
            float a = stepAngle * i;
            Vector3 left = Quaternion.AngleAxis(-a, Vector3.up) * desiredDirection;
            if (!IsPathBlocked(left))
                return left.normalized;

            Vector3 right = Quaternion.AngleAxis(a, Vector3.up) * desiredDirection;
            if (!IsPathBlocked(right))
                return right.normalized;
        }

        return Vector3.zero;
    }

    private bool TryReactiveUnblock(Vector3 desiredDirection, out Vector3 steerOut)
    {
        steerOut = Vector3.zero;
        _blockedSteerTimer += Time.deltaTime;
        if (!enableReactiveUnblock) return false;

        _blockedTurnTimer -= Time.deltaTime;
        if (_blockedTurnTimer > 0f) return false;
        _blockedTurnTimer = Mathf.Max(0.05f, blockedTurnCooldown);

        bool blockedByRock = TryGetBlockingHit(desiredDirection, out RaycastHit hit) && IsRockLikeObstacle(hit.collider);
        if (blockedByRock && aggressiveRockBypass)
        {
            if (TryPickBestBypassDirection(desiredDirection, Mathf.Clamp(rockBypassAngle, 45f, 140f), out Vector3 rockBypassDir))
            {
                steerOut = rockBypassDir;
                _forcedBypassDirection = steerOut;
                _forcedBypassUntil = Time.time + Mathf.Max(0.15f, forcedBypassDuration);
                return true;
            }
        }

        _blockedTurnSign *= -1;
        float angle = Mathf.Clamp(blockedTurnAngle, 20f, 120f);
        Vector3[] tries = new Vector3[3];
        tries[0] = Quaternion.AngleAxis(angle * _blockedTurnSign, Vector3.up) * desiredDirection;
        tries[1] = Quaternion.AngleAxis(-angle * _blockedTurnSign, Vector3.up) * desiredDirection;
        tries[2] = -transform.forward;

        for (int i = 0; i < tries.Length; i++)
        {
            Vector3 c = tries[i];
            c.y = 0f;
            if (c.sqrMagnitude < 0.0001f) continue;
            c.Normalize();
            if (IsPathBlocked(c)) continue;
            steerOut = c;
            _forcedBypassDirection = steerOut;
            _forcedBypassUntil = Time.time + Mathf.Max(0.1f, forcedBypassDuration * 0.6f);
            return true;
        }

        return false;
    }

    private bool IsPathBlocked(Vector3 direction)
    {
        return TryGetBlockingHit(direction, out _);
    }

    private bool TryGetBlockingHit(Vector3 direction, out RaycastHit blockingHit)
    {
        blockingHit = default;
        if (_controller == null) return false;
        if (direction.sqrMagnitude < 0.0001f) return false;

        Vector3 dir = direction.normalized;
        float radius = obstacleProbeRadius > 0f
            ? obstacleProbeRadius
            : Mathf.Max(0.1f, _controller.radius * 0.85f);
        float castDistance = Mathf.Max(0.5f, obstacleCheckDistance);
        Vector3 center = transform.position + _controller.center;
        float half = Mathf.Max(radius + 0.05f, (_controller.height * 0.5f) - radius);
        Vector3 point1 = center + Vector3.up * half;
        Vector3 point2 = center - Vector3.up * half;

        RaycastHit[] hits = useCapsuleCastForAvoidance
            ? Physics.CapsuleCastAll(point1, point2, radius, dir, castDistance, obstacleMask, QueryTriggerInteraction.Ignore)
            : Physics.SphereCastAll(transform.position + Vector3.up * Mathf.Max(0.25f, _controller.height * 0.45f), radius, dir, castDistance, obstacleMask, QueryTriggerInteraction.Ignore);

        if (hits == null || hits.Length == 0) return false;

        float best = float.MaxValue;
        bool found = false;
        for (int i = 0; i < hits.Length; i++)
        {
            RaycastHit h = hits[i];
            if (h.collider == null) continue;
            if (ShouldIgnoreHit(h.collider)) continue;
            if (h.distance >= best) continue;
            best = h.distance;
            blockingHit = h;
            found = true;
        }

        return found;
    }

    private bool IsRockLikeObstacle(Collider col)
    {
        if (col == null) return false;
        if (col.GetComponentInParent<RockHealth>() != null) return true;
        string n = col.gameObject.name;
        return !string.IsNullOrEmpty(n) && n.ToLowerInvariant().Contains("rock");
    }

    private bool TryPickBestBypassDirection(Vector3 desiredDirection, float baseAngle, out Vector3 bestDir)
    {
        bestDir = Vector3.zero;

        Vector3[] candidates = new Vector3[7];
        candidates[0] = Quaternion.AngleAxis(baseAngle, Vector3.up) * desiredDirection;
        candidates[1] = Quaternion.AngleAxis(-baseAngle, Vector3.up) * desiredDirection;
        candidates[2] = Quaternion.AngleAxis(Mathf.Min(175f, baseAngle + 25f), Vector3.up) * desiredDirection;
        candidates[3] = Quaternion.AngleAxis(-Mathf.Min(175f, baseAngle + 25f), Vector3.up) * desiredDirection;
        candidates[4] = -transform.forward;
        candidates[5] = Quaternion.AngleAxis(140f, Vector3.up) * desiredDirection;
        candidates[6] = Quaternion.AngleAxis(-140f, Vector3.up) * desiredDirection;

        float bestScore = -1f;
        for (int i = 0; i < candidates.Length; i++)
        {
            Vector3 c = candidates[i];
            c.y = 0f;
            if (c.sqrMagnitude < 0.0001f) continue;
            c.Normalize();
            float score = ComputeDirectionClearance(c);
            if (score <= bestScore) continue;
            bestScore = score;
            bestDir = c;
        }

        return bestDir.sqrMagnitude > 0.0001f && bestScore > 0.3f;
    }

    private float ComputeDirectionClearance(Vector3 direction)
    {
        if (TryGetBlockingHit(direction, out RaycastHit hit))
        {
            return Mathf.Clamp01(hit.distance / Mathf.Max(0.5f, obstacleCheckDistance));
        }

        return 1f;
    }

    private bool ShouldIgnoreHit(Collider col)
    {
        if (col == null) return true;
        Transform t = col.transform;
        if (t.IsChildOf(transform)) return true;
        if (_targetTree != null && t.IsChildOf(_targetTree.transform)) return true;
        if (_targetRock != null && t.IsChildOf(_targetRock.transform)) return true;
        if (_targetFish != null && t.IsChildOf(_targetFish.transform)) return true;
        return false;
    }

    private Vector3 ApplyAgentSeparation(Vector3 desiredDirection)
    {
        if (!enableAgentSeparation) return desiredDirection;
        if (desiredDirection.sqrMagnitude < 0.0001f) return desiredDirection;
        float radius = Mathf.Max(0.4f, separationRadius);

        Collider[] hits = Physics.OverlapSphere(transform.position, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        Vector3 push = Vector3.zero;
        for (int i = 0; i < hits.Length; i++)
        {
            Collider c = hits[i];
            if (c == null) continue;
            ThirdPersonController otherController = c.GetComponentInParent<ThirdPersonController>();
            if (otherController == null || otherController.gameObject == gameObject) continue;

            Vector3 away = transform.position - otherController.transform.position;
            away.y = 0f;
            float d = away.magnitude;
            if (d < 0.001f || d > radius) continue;
            float w = 1f - (d / radius);
            push += away.normalized * w;
        }

        if (push.sqrMagnitude < 0.0001f) return desiredDirection;
        Vector3 mixed = (desiredDirection + push.normalized * Mathf.Max(0f, separationStrength)).normalized;
        return mixed.sqrMagnitude < 0.0001f ? desiredDirection : mixed;
    }

    private void AutoConfigureBoundsFromTerrain()
    {
        if (!clampToWorldBounds) return;
        Terrain terrain = Terrain.activeTerrain;
        if (terrain == null || terrain.terrainData == null) return;

        Vector3 origin = terrain.transform.position;
        Vector3 size = terrain.terrainData.size;
        float margin = 1f;
        worldBoundsX = new Vector2(origin.x + margin, origin.x + size.x - margin);
        worldBoundsZ = new Vector2(origin.z + margin, origin.z + size.z - margin);
    }

    private bool IsTargetReachableForRoam(Vector3 targetPos)
    {
        Vector3 a = transform.position;
        Vector3 b = targetPos;
        a.y = 0f;
        b.y = 0f;
        float fromCurrent = Vector3.Distance(a, b);
        if (fromCurrent > Mathf.Max(5f, maxTargetDistanceFromCurrent)) return false;

        Vector3 s = _spawnPosition;
        s.y = 0f;
        float fromSpawn = Vector3.Distance(s, b);
        if (fromSpawn > Mathf.Max(10f, maxRoamDistanceFromSpawn)) return false;

        return true;
    }

}
