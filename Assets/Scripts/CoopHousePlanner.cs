using UnityEngine;
using StarterAssets;

public class CoopHousePlanner : MonoBehaviour
{
    [Header("Agents")]
    public AgentSocialAI agentA;
    public AgentSocialAI agentB;

    [Header("Controllers")]
    public ThirdPersonController controllerA;
    public ThirdPersonController controllerB;
    public AutoTreeChopper chopperA;
    public AutoTreeChopper chopperB;

    [Header("Coop Decision")]
    public float sharedThinkingRadius = 8f;
    public float sharedThinkingDuration = 2f;
    public bool stopChoppersAfterHouseBuilt = true;
    [Tooltip("Si assez de bois est collecte, priorise une vraie sequence sociale: rencontre, discussion, puis construction.")]
    public bool forceBuildWhenResourcesReady = true;

    [Header("Forced Meetup")]
    public bool enableForcedMeetup = true;
    public float noAllianceTimeout = 12f;
    public Transform forcedMeetingPoint;
    public bool useHomeMarkerAsFallbackMeetingPoint = true;
    public float meetupStoppingDistance = 1.8f;

    [Header("Talk Before Work")]
    public bool forceCloseTalkBeforeWork = true;
    public float talkStoppingDistance = 1.1f;
    public float talkDuration = 2.0f;
    public bool requireInitialTalkBeforeHarvest = true;
    public bool enablePeriodicTalkMeetup = true;
    public float periodicTalkInterval = 18f;
    public bool enforceMandatoryMeetupTimer = true;
    public float mandatoryMeetupInterval = 10f;
    public float idleRecoveryTimeout = 6f;
    public float idleMoveThreshold = 0.2f;

    [Header("Build On Home Cube")]
    public bool requireBothAlliesOnHomeCubeForBuild = true;
    public float homeCubeBuildRadius = 0.9f;

    [Header("Coop Fire Build")]
    public bool enableCoopFireBuild = true;
    public bool requireBothAlliesOnFireCubeForBuild = true;
    public float fireCubeBuildRadius = 1.0f;
    public int fireWoodCost = 2;
    public int fireRockCost = 2;
    public float forceFireAfterHouseTimeout = 15f;
    [Tooltip("Apres la maison, les agents se retrouvent et discutent avant la phase feu.")]
    public bool requireTalkBeforeFirePlan = true;

    [Header("Debug")]
    [SerializeField] private float _thinkingTimer;
    [SerializeField] private bool _buildRequested;
    [SerializeField] private float _noAllianceTimer;
    [SerializeField] private bool _meetupActive;
    [SerializeField] private Vector3 _currentMeetupPoint;
    [SerializeField] private bool _talkPhaseActive;
    [SerializeField] private bool _talkPhaseCompleted;
    [SerializeField] private float _talkTimer;
    [SerializeField] private bool _waitingForBothOnHomeCube;
    [SerializeField] private bool _fireBuildRequested;
    [SerializeField] private bool _waitingForBothOnFireCube;
    [SerializeField] private bool _firePlanAgreed;
    [SerializeField] private bool _initialTalkDone;
    [SerializeField] private float _periodicTalkTimer;
    [SerializeField] private float _idleTimer;
    [SerializeField] private bool _fireTalkInitialized;
    [SerializeField] private float _mandatoryMeetTimer;
    [SerializeField] private bool _fireWorkerLocked;
    [SerializeField] private bool _fireWorkerIsA;
    [SerializeField] private float _fireAfterHouseTimer;

    // FIX: flags pour Ã©viter le spam de RequestMeetAt chaque frame
    private bool _talkMeetSent = false;
    private bool _forcedMeetupSent = false;
    private bool _homeCubeMeetSent = false;
    private bool _fireCubeMeetSent = false;

    private ThirdPersonController _activeBuilder;
    private ThirdPersonController _activeHelper;
    private AutoTreeChopper _activeBuilderChopper;
    private AutoTreeChopper _activeHelperChopper;
    private Vector3 _lastAgentAPos;
    private Vector3 _lastAgentBPos;

    private void Awake()
    {
        // Ne pas ecraser le choix Inspector: on laisse la phase feu activable.
        AutoResolveReferences();
        DisableAutonomousBuildIfNeeded();
        ApplyNavigationSafetyDefaults();
        enablePeriodicTalkMeetup = true;
        periodicTalkInterval = 10f;
        enforceMandatoryMeetupTimer = true;
        mandatoryMeetupInterval = 10f;
        requireInitialTalkBeforeHarvest = true;
        useHomeMarkerAsFallbackMeetingPoint = false;
        forceCloseTalkBeforeWork = true;
        enableCoopFireBuild = true;
        requireBothAlliesOnFireCubeForBuild = true;
        fireWoodCost = 2;
        fireRockCost = 2;
        forceFireAfterHouseTimeout = 15f;
        requireTalkBeforeFirePlan = true;
        if (agentA != null) _lastAgentAPos = agentA.transform.position;
        if (agentB != null) _lastAgentBPos = agentB.transform.position;
    }

    private void Update()
    {
        if (!HasCoreReferences())
        {
            AutoResolveReferences();
            return;
        }

        EnsureAgentsAutoRunning();

        if (IsHouseBuilt() && enableCoopFireBuild && !IsCampFireBuilt())
        {
            _fireAfterHouseTimer += Time.deltaTime;
            if (_fireAfterHouseTimer >= Mathf.Max(3f, forceFireAfterHouseTimeout))
            {
                ForceFinalizeCampFireNow();
                UpdateIdleTracking();
                return;
            }
        }

        if (!IsHouseBuilt() && !_meetupActive && !_talkPhaseActive && !_buildRequested && !_fireBuildRequested)
        {
            SetHarvestModeForBoth(AutoTreeChopper.HarvestMode.Trees, false);
        }

        if (!IsHouseBuilt() && requireInitialTalkBeforeHarvest && !_initialTalkDone)
        {
            if (HandleMandatoryInitialTalk())
            {
                UpdateIdleTracking();
                return;
            }
        }

        if (_buildRequested && !IsHouseBuilt())
        {
            KeepAgentsOnHomeCubeDuringBuild();
            UpdateIdleTracking();
            return;
        }

        if (enforceMandatoryMeetupTimer && !_buildRequested && !_fireBuildRequested && !_meetupActive && !_talkPhaseActive)
        {
            _mandatoryMeetTimer += Time.deltaTime;
            if (_mandatoryMeetTimer >= Mathf.Max(3f, mandatoryMeetupInterval))
            {
                _mandatoryMeetTimer = 0f;
                ForceMandatoryMeetupNow();
                UpdateIdleTracking();
                return;
            }
        }

        // Important: finalise proprement la phase maison (release des holds, reset refs)
        // avant d'entrer dans la phase feu.
        if (IsHouseBuilt() && ShouldFinalizeBuiltFlow())
        {
            HandleHouseBuiltState();
        }

        if (enableCoopFireBuild && CanRunCoopFireBuild() && IsHouseBuilt() && !IsCampFireBuilt())
        {
            if (requireTalkBeforeFirePlan && !_firePlanAgreed)
            {
                if (HandleFirePlanningTalk())
                {
                    UpdateIdleTracking();
                    return;
                }
            }

            HandleCoopFireBuild();
            UpdateIdleTracking();
            return;
        }

        if (IsHouseBuilt()
            && (!enableCoopFireBuild || !CanRunCoopFireBuild() || IsCampFireBuilt())
            && ShouldFinalizeBuiltFlow())
        {
            HandleHouseBuiltState();
            UpdateIdleTracking();
            return;
        }

        bool inSharedPerimeter = Vector3.Distance(agentA.transform.position, agentB.transform.position) <= sharedThinkingRadius;
        bool bothAllied = agentA.IsAllied && agentB.IsAllied;
        int houseCost = Mathf.Max(1, controllerA.HouseBuildCost);
        int totalWood = controllerA.TreesDestroyed + controllerB.TreesDestroyed;

        if (!IsHouseBuilt() && forceBuildWhenResourcesReady && totalWood >= houseCost)
        {
            // Priorite stricte objectif: assez de bois => rendez-vous maison immediat.
            _meetupActive = false;
            _forcedMeetupSent = false;
            _talkPhaseActive = false;
            _talkPhaseCompleted = false;
            _talkTimer = 0f;

            if (requireBothAlliesOnHomeCubeForBuild && !AreBothAlliesOnHomeCube())
            {
                _waitingForBothOnHomeCube = true;
                SendBothAlliesToHomeCube();
                _thinkingTimer = 0f;
                UpdateIdleTracking();
                return;
            }

            _waitingForBothOnHomeCube = false;
            _homeCubeMeetSent = false;
            TriggerSharedHouseBuild(houseCost);
            UpdateIdleTracking();
            return;
        }

        HandleForcedMeetup(bothAllied);

        // FIX: on ne passe dans HandleTalkPhase que si les agents ne sont pas encore bloquÃ©s
        // par le forced meetup, pour Ã©viter les conflits d'Ã©tats
        if (!_meetupActive)
        {
            if (HandleTalkPhase(bothAllied))
            {
                _thinkingTimer = 0f;
                UpdateIdleTracking();
                return;
            }
        }

        HandlePeriodicTalkAndIdleRecovery();

        if (!inSharedPerimeter || !bothAllied)
        {
            _thinkingTimer = 0f;
            UpdateIdleTracking();
            return;
        }

        _thinkingTimer += Time.deltaTime;
        if (_thinkingTimer < sharedThinkingDuration)
        {
            UpdateIdleTracking();
            return;
        }

        if (totalWood < houseCost)
        {
            UpdateIdleTracking();
            return;
        }

        if (requireBothAlliesOnHomeCubeForBuild && !AreBothAlliesOnHomeCube())
        {
            _waitingForBothOnHomeCube = true;
            SendBothAlliesToHomeCube();
            _thinkingTimer = 0f;
            return;
        }

        _waitingForBothOnHomeCube = false;
        _homeCubeMeetSent = false;
        TriggerSharedHouseBuild(houseCost);
        UpdateIdleTracking();
    }

    private bool HandleMandatoryInitialTalk()
    {
        if (agentA == null || agentB == null) return false;

        Vector3 midpoint = (agentA.transform.position + agentB.transform.position) * 0.5f;

        if (!_talkPhaseActive)
        {
            _talkPhaseActive = true;
            _talkPhaseCompleted = false;
            _talkTimer = 0f;
            _talkMeetSent = false;
        }

        float distA = Vector3.Distance(agentA.transform.position, midpoint);
        float distB = Vector3.Distance(agentB.transform.position, midpoint);
        bool bothClose = distA <= talkStoppingDistance && distB <= talkStoppingDistance;

        if (!bothClose)
        {
            if (!_talkMeetSent)
            {
                _talkMeetSent = true;
                if (chopperA != null) chopperA.RequestMeetAt(midpoint, talkStoppingDistance, true);
                if (chopperB != null) chopperB.RequestMeetAt(midpoint, talkStoppingDistance, true);
            }
            return true;
        }

        _talkTimer += Time.deltaTime;
        if (_talkTimer < talkDuration) return true;

        _talkPhaseActive = false;
        _talkPhaseCompleted = true;
        _talkTimer = 0f;
        _talkMeetSent = false;
        _initialTalkDone = true;
        _periodicTalkTimer = 0f;
        _mandatoryMeetTimer = 0f;

        if (chopperA != null) chopperA.ReleaseHoldAndResume();
        if (chopperB != null) chopperB.ReleaseHoldAndResume();
        return false;
    }

    private void HandlePeriodicTalkAndIdleRecovery()
    {
        if (_buildRequested || _fireBuildRequested) return;
        if (agentA == null || agentB == null || chopperA == null || chopperB == null) return;

        if (enablePeriodicTalkMeetup && _initialTalkDone)
        {
            _periodicTalkTimer += Time.deltaTime;
            if (_periodicTalkTimer >= Mathf.Max(3f, periodicTalkInterval))
            {
                _periodicTalkTimer = 0f;
                ForceMandatoryMeetupNow();
                return;
            }
        }

        if (_meetupActive || _talkPhaseActive) return;

        Vector3 aNow = agentA.transform.position;
        Vector3 bNow = agentB.transform.position;
        float movedA = Vector3.Distance(aNow, _lastAgentAPos);
        float movedB = Vector3.Distance(bNow, _lastAgentBPos);

        if (movedA <= idleMoveThreshold && movedB <= idleMoveThreshold)
        {
            _idleTimer += Time.deltaTime;
            if (_idleTimer >= Mathf.Max(2f, idleRecoveryTimeout))
            {
                _idleTimer = 0f;
                ForceMandatoryMeetupNow();
            }
        }
        else
        {
            _idleTimer = 0f;
        }
    }

    private void UpdateIdleTracking()
    {
        if (agentA != null) _lastAgentAPos = agentA.transform.position;
        if (agentB != null) _lastAgentBPos = agentB.transform.position;
    }

    private void ForceMandatoryMeetupNow()
    {
        _talkPhaseCompleted = false;
        _talkPhaseActive = false;
        _talkMeetSent = false;
        _talkTimer = 0f;
        _currentMeetupPoint = ResolveMeetupPoint();
        _meetupActive = true;
        _forcedMeetupSent = false;
        _noAllianceTimer = 0f;
        _mandatoryMeetTimer = 0f;
        if (chopperA != null) chopperA.RequestMeetAt(_currentMeetupPoint, meetupStoppingDistance, true);
        if (chopperB != null) chopperB.RequestMeetAt(_currentMeetupPoint, meetupStoppingDistance, true);
        _forcedMeetupSent = true;
    }

    // FIX PRINCIPAL : ne pas spammer RequestMeetAt chaque frame
    private bool HandleTalkPhase(bool bothAllied)
    {
        if (!forceCloseTalkBeforeWork)
        {
            _talkPhaseActive = false;
            _talkPhaseCompleted = true;
            _talkTimer = 0f;
            _talkMeetSent = false;
            return false;
        }

        if (!bothAllied)
        {
            _talkPhaseActive = false;
            _talkPhaseCompleted = false;
            _talkTimer = 0f;
            _talkMeetSent = false;
            return false;
        }

        if (_talkPhaseCompleted) return false;

        Vector3 midpoint = (agentA.transform.position + agentB.transform.position) * 0.5f;

        if (!_talkPhaseActive)
        {
            _talkPhaseActive = true;
            _talkTimer = 0f;
            _talkMeetSent = false;
        }

        float distA = Vector3.Distance(agentA.transform.position, midpoint);
        float distB = Vector3.Distance(agentB.transform.position, midpoint);
        bool bothClose = distA <= talkStoppingDistance && distB <= talkStoppingDistance;

        if (!bothClose)
        {
            // FIX: envoyer RequestMeetAt UNE SEULE FOIS, pas chaque frame
            if (!_talkMeetSent)
            {
                _talkMeetSent = true;
                if (chopperA != null) chopperA.RequestMeetAt(midpoint, talkStoppingDistance, true);
                if (chopperB != null) chopperB.RequestMeetAt(midpoint, talkStoppingDistance, true);
            }
            return true;
        }

        // Les deux sont proches : on commence le timer de discussion
        _talkMeetSent = false;
        _talkTimer += Time.deltaTime;
        if (_talkTimer < talkDuration) return true;

        // Discussion terminÃ©e : libÃ©rer les agents
        _talkPhaseActive = false;
        _talkPhaseCompleted = true;
        _talkTimer = 0f;
        _mandatoryMeetTimer = 0f;

        // FIX: ReleaseHoldAndResume ne doit Ãªtre appelÃ© qu'une fois
        if (chopperA != null) chopperA.ReleaseHoldAndResume();
        if (chopperB != null) chopperB.ReleaseHoldAndResume();

        return false;
    }

    private bool HandleFirePlanningTalk()
    {
        if (agentA == null || agentB == null) return false;

        if (!_fireTalkInitialized)
        {
            _fireTalkInitialized = true;
            _talkPhaseCompleted = false;
            _talkPhaseActive = false;
            _talkTimer = 0f;
            _talkMeetSent = false;
        }

        bool bothAllied = agentA.IsAllied && agentB.IsAllied;
        if (!bothAllied)
        {
            HandleForcedMeetup(false);
            return true;
        }

        if (HandleTalkPhase(true))
        {
            return true;
        }

        _firePlanAgreed = true;
        _fireTalkInitialized = false;
        return false;
    }

    // Rencontre forcee: tant que les 2 agents ne sont pas arrives au point, la recolte ne reprend pas.
    private void HandleForcedMeetup(bool bothAllied)
    {
        if (!enableForcedMeetup) return;

        if (_meetupActive)
        {
            float radius = Mathf.Max(0.8f, meetupStoppingDistance);
            bool aArrived = IsOnHomeCube(agentA, _currentMeetupPoint, radius);
            bool bArrived = IsOnHomeCube(agentB, _currentMeetupPoint, radius);

            if (!aArrived || !bArrived)
            {
                if (!_forcedMeetupSent)
                {
                    _forcedMeetupSent = true;
                    if (chopperA != null) chopperA.RequestMeetAt(_currentMeetupPoint, meetupStoppingDistance, true);
                    if (chopperB != null) chopperB.RequestMeetAt(_currentMeetupPoint, meetupStoppingDistance, true);
                }
                return;
            }

            _meetupActive = false;
            _forcedMeetupSent = false;
            _noAllianceTimer = 0f;
            _talkPhaseCompleted = false;
            _talkPhaseActive = false;
            _talkTimer = 0f;
            return;
        }

        if (bothAllied)
        {
            _noAllianceTimer = 0f;
            return;
        }

        _noAllianceTimer += Time.deltaTime;
        if (_noAllianceTimer >= noAllianceTimeout)
        {
            _currentMeetupPoint = ResolveMeetupPoint();
            _meetupActive = true;
            _forcedMeetupSent = false;
            _noAllianceTimer = 0f;
        }

        if (_meetupActive && !_forcedMeetupSent)
        {
            _forcedMeetupSent = true;
            if (chopperA != null) chopperA.RequestMeetAt(_currentMeetupPoint, meetupStoppingDistance, true);
            if (chopperB != null) chopperB.RequestMeetAt(_currentMeetupPoint, meetupStoppingDistance, true);
        }
    }

    private Vector3 ResolveMeetupPoint()
    {
        if (forcedMeetingPoint != null) return forcedMeetingPoint.position;

        if (useHomeMarkerAsFallbackMeetingPoint && controllerA != null)
        {
            GameObject marker = GameObject.Find(controllerA.HomeTargetName);
            if (marker != null) return marker.transform.position;
        }

        return (agentA.transform.position + agentB.transform.position) * 0.5f;
    }

    private bool AreBothAlliesOnHomeCube()
    {
        GameObject homeCube = ResolveHomeCubeObject();
        if (homeCube == null) return false;

        float radius = Mathf.Max(1.5f, homeCubeBuildRadius);
        bool aOnCube = IsOnHomeCube(agentA, homeCube.transform.position, radius);
        bool bOnCube = IsOnHomeCube(agentB, homeCube.transform.position, radius);
        return aOnCube && bOnCube;
    }

    private bool IsOnHomeCube(AgentSocialAI agent, Vector3 homePos, float radius)
    {
        if (agent == null) return false;
        Vector3 delta = agent.transform.position - homePos;
        delta.y = 0f;
        return delta.magnitude <= radius;
    }

    // FIX: ne pas renvoyer si dÃ©jÃ  en route
    private void SendBothAlliesToHomeCube()
    {
        if (_homeCubeMeetSent) return;

        GameObject homeCube = ResolveHomeCubeObject();
        if (homeCube == null) return;

        Vector3 p = homeCube.transform.position;
        float radius = Mathf.Max(1.5f, homeCubeBuildRadius);
        if (chopperA != null) chopperA.RequestMeetAt(p, radius, true);
        if (chopperB != null) chopperB.RequestMeetAt(p, radius, true);
        _homeCubeMeetSent = true;
    }

    private GameObject ResolveHomeCubeObject()
    {
        if (controllerA == null) return null;
        if (string.IsNullOrWhiteSpace(controllerA.HomeTargetName)) return null;
        return GameObject.Find(controllerA.HomeTargetName);
    }

    private void TriggerSharedHouseBuild(int houseCost)
    {
        ThirdPersonController builder = PickBuilder();
        ThirdPersonController helper = builder == controllerA ? controllerB : controllerA;
        AutoTreeChopper builderChopper = builder == controllerA ? chopperA : chopperB;
        AutoTreeChopper helperChopper = builder == controllerA ? chopperB : chopperA;

        _meetupActive = false;
        _forcedMeetupSent = false;

        int missing = houseCost - builder.TreesDestroyed;
        if (missing > 0)
        {
            int moved = helper.RemoveWood(missing);
            builder.AddWood(moved);
        }

        _activeBuilder = builder;
        _activeHelper = helper;
        _activeBuilderChopper = builderChopper;
        _activeHelperChopper = helperChopper;
        _buildRequested = true;
        _homeCubeMeetSent = false;

        GameObject homeCube = ResolveHomeCubeObject();
        if (homeCube != null && _activeHelperChopper != null)
        {
            _activeHelperChopper.RequestMeetAt(homeCube.transform.position, homeCubeBuildRadius, true);
        }

        if (builderChopper != null)
        {
            builderChopper.RequestBuildNow();
        }
        else
        {
            builder.StartGoHome(false);
        }
    }

    private void HandleCoopFireBuild()
    {
        _fireAfterHouseTimer += Time.deltaTime;

        if (_fireBuildRequested)
        {
            KeepAgentsOnFireCubeDuringBuild();
            if (_fireAfterHouseTimer >= Mathf.Max(3f, forceFireAfterHouseTimeout))
            {
                ForceFinalizeCampFireNow();
            }
            return;
        }

        bool bothAllied = agentA.IsAllied && agentB.IsAllied;
        if (!bothAllied) return;

        if (!_fireWorkerLocked)
        {
            ThirdPersonController picked = PickFireBuilder();
            _fireWorkerIsA = picked == controllerA;
            _fireWorkerLocked = true;
        }

        ThirdPersonController builder = _fireWorkerIsA ? controllerA : controllerB;
        ThirdPersonController helper = builder == controllerA ? controllerB : controllerA;
        AutoTreeChopper builderChopper = builder == controllerA ? chopperA : chopperB;
        AutoTreeChopper helperChopper = builder == controllerA ? chopperB : chopperA;

        int pooledWood = controllerA.TreesDestroyed + controllerB.TreesDestroyed;
        int pooledRock = controllerA.RocksDestroyed + controllerB.RocksDestroyed;
        int needWood = Mathf.Max(0, fireWoodCost);
        int needRock = Mathf.Max(0, fireRockCost);

        bool needsWood = pooledWood < needWood;
        bool needsRock = pooledRock < needRock;

        if (needsWood || needsRock)
        {
            _fireCubeMeetSent = false;
            HoldHelperAtHomeDuringFire(helperChopper);
            if (builderChopper != null)
            {
                builderChopper.ReleaseHoldAndResume();
                if (needsWood) builderChopper.SetHarvestModeTrees();
                else if (needsRock) builderChopper.SetHarvestModeRocks();
            }
        }

        if (needsRock)
        {
            if (!HasAnyRockAvailable())
            {
                _fireBuildRequested = false;
                return;
            }
            return;
        }

        if (needsWood)
        {
            return;
        }

        GameObject fireCube = ResolveFireCubeObject();
        MoveResourcesToBuilderForFire(builder, helper, needWood, needRock);
        if (helperChopper != null) helperChopper.ReleaseHoldAndResume();
        if (builderChopper != null && fireCube != null)
        {
            builderChopper.RequestMeetAt(fireCube.transform.position, fireCubeBuildRadius, true);
        }

        if (requireBothAlliesOnFireCubeForBuild && !AreBothAlliesOnFireCube())
        {
            _waitingForBothOnFireCube = true;
            SendBothAlliesToFireCube();
            if (_fireAfterHouseTimer >= Mathf.Max(3f, forceFireAfterHouseTimeout))
            {
                ForceFinalizeCampFireNow();
            }
            return;
        }

        _waitingForBothOnFireCube = false;
        _fireCubeMeetSent = false;
        TriggerSharedFireBuild(needWood, needRock);
    }

    private void TriggerSharedFireBuild(int needWood, int needRock)
    {
        ThirdPersonController builder = _fireWorkerIsA ? controllerA : controllerB;
        ThirdPersonController helper = builder == controllerA ? controllerB : controllerA;
        AutoTreeChopper builderChopper = builder == controllerA ? chopperA : chopperB;
        AutoTreeChopper helperChopper = builder == controllerA ? chopperB : chopperA;

        MoveResourcesToBuilderForFire(builder, helper, needWood, needRock);

        _activeBuilder = builder;
        _activeHelper = helper;
        _activeBuilderChopper = builderChopper;
        _activeHelperChopper = helperChopper;
        _fireBuildRequested = true;
        _fireCubeMeetSent = false;

        KeepAgentsOnFireCubeDuringBuild();
        bool builtNow = builder.TryBuildCampFireAtFireTarget(true);
        if (builtNow)
        {
            _fireBuildRequested = false;
        }
    }

    private void KeepAgentsOnFireCubeDuringBuild()
    {
        GameObject fireCube = ResolveFireCubeObject();
        if (fireCube == null) return;

        Vector3 p = fireCube.transform.position;

        // Envoyer les deux allies sur Cube2feu pour valider la construction.
        if (!_fireCubeMeetSent)
        {
            _fireCubeMeetSent = true;
            if (_activeHelperChopper != null)
                _activeHelperChopper.RequestMeetAt(p, fireCubeBuildRadius, true);
            if (_activeBuilderChopper != null)
                _activeBuilderChopper.RequestMeetAt(p, fireCubeBuildRadius, true);
        }

        if (requireBothAlliesOnFireCubeForBuild && !AreBothAlliesOnFireCube())
        {
            return;
        }

        if (_activeBuilder != null)
        {
            bool built = _activeBuilder.TryBuildCampFireAtFireTarget(true);
            if (built)
            {
                _fireBuildRequested = false;
                _fireCubeMeetSent = false;
                _fireAfterHouseTimer = 0f;
            }
        }
    }

    private bool CanRunCoopFireBuild()
    {
        if (controllerA == null || controllerB == null) return false;
        if (controllerA != null) controllerA.EnableCampFireBuild = true;
        if (controllerB != null) controllerB.EnableCampFireBuild = true;
        if (!controllerA.EnableCampFireBuild || !controllerB.EnableCampFireBuild) return false;
        return ResolveFireCubeObject() != null;
    }

    private bool HasAnyRockAvailable()
    {
        RockHealth[] all = FindObjectsByType<RockHealth>(FindObjectsSortMode.None);
        for (int i = 0; i < all.Length; i++)
        {
            RockHealth rock = all[i];
            if (rock == null) continue;
            Collider[] cols = rock.GetComponentsInChildren<Collider>();
            for (int j = 0; j < cols.Length; j++)
            {
                if (cols[j] != null && cols[j].enabled)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private bool AreBothAlliesOnFireCube()
    {
        GameObject fireCube = ResolveFireCubeObject();
        if (fireCube == null) return false;

        float radius = Mathf.Max(0.2f, fireCubeBuildRadius);
        bool aOnCube = IsOnHomeCube(agentA, fireCube.transform.position, radius);
        bool bOnCube = IsOnHomeCube(agentB, fireCube.transform.position, radius);
        return aOnCube && bOnCube;
    }

    // FIX: envoyer une seule fois
    private void SendBothAlliesToFireCube()
    {
        if (_fireCubeMeetSent) return;

        GameObject fireCube = ResolveFireCubeObject();
        if (fireCube == null) return;

        Vector3 p = fireCube.transform.position;
        if (chopperA != null) chopperA.RequestMeetAt(p, fireCubeBuildRadius, true);
        if (chopperB != null) chopperB.RequestMeetAt(p, fireCubeBuildRadius, true);
        _fireCubeMeetSent = true;
    }

    private GameObject ResolveFireCubeObject()
    {
        if (controllerA == null) return null;
        if (string.IsNullOrWhiteSpace(controllerA.FireTargetName)) return null;
        return GameObject.Find(controllerA.FireTargetName);
    }

    private ThirdPersonController PickFireBuilder()
    {
        float distA = DistanceToFireTarget(controllerA);
        float distB = DistanceToFireTarget(controllerB);
        return distA <= distB ? controllerA : controllerB;
    }

    private float DistanceToFireTarget(ThirdPersonController controller)
    {
        if (controller == null) return float.MaxValue;
        GameObject target = GameObject.Find(controller.FireTargetName);
        if (target == null) return float.MaxValue;
        return Vector3.Distance(controller.transform.position, target.transform.position);
    }

    private void KeepAgentsOnHomeCubeDuringBuild()
    {
        GameObject homeCube = ResolveHomeCubeObject();
        if (homeCube == null) return;

        Vector3 p = homeCube.transform.position;
        int houseCost = Mathf.Max(1, _activeBuilder != null ? _activeBuilder.HouseBuildCost : controllerA.HouseBuildCost);
        float radius = Mathf.Max(1.5f, homeCubeBuildRadius);

        // FIX: envoyer une seule fois
        if (!_homeCubeMeetSent)
        {
            _homeCubeMeetSent = true;
            if (_activeHelperChopper != null)
                _activeHelperChopper.RequestMeetAt(p, radius, true);
            if (_activeBuilderChopper != null)
                _activeBuilderChopper.RequestMeetAt(p, radius, true);
        }

        if (_activeBuilderChopper == null && _activeBuilder != null)
        {
            _activeBuilder.StartGoHome(false);
        }

        if (_activeBuilder != null)
        {
            // Repartit le bois juste avant de tenter la construction.
            if (_activeBuilder.TreesDestroyed < houseCost && _activeHelper != null)
            {
                int missing = houseCost - _activeBuilder.TreesDestroyed;
                int moved = _activeHelper.RemoveWood(missing);
                _activeBuilder.AddWood(moved);
            }

            // Ne tente pas de construire si le total n'est pas encore suffisant.
            if (_activeBuilder.TreesDestroyed < houseCost)
            {
                int totalWood = _activeBuilder.TreesDestroyed + (_activeHelper != null ? _activeHelper.TreesDestroyed : 0);
                if (totalWood < houseCost)
                {
                    _buildRequested = false;
                    _homeCubeMeetSent = false;
                    if (_activeBuilderChopper != null) _activeBuilderChopper.ReleaseHoldAndResume();
                    if (_activeHelperChopper != null) _activeHelperChopper.ReleaseHoldAndResume();
                }
                return;
            }

            bool built = _activeBuilder.TryBuildHouseAtHomeTarget(true);
            if (built)
            {
                _buildRequested = false;
                _homeCubeMeetSent = false;
            }
        }
    }

    private ThirdPersonController PickBuilder()
    {
        float distA = DistanceToHomeTarget(controllerA);
        float distB = DistanceToHomeTarget(controllerB);
        return distA <= distB ? controllerA : controllerB;
    }

    private float DistanceToHomeTarget(ThirdPersonController controller)
    {
        if (controller == null) return float.MaxValue;
        GameObject target = GameObject.Find(controller.HomeTargetName);
        if (target == null) return float.MaxValue;
        return Vector3.Distance(controller.transform.position, target.transform.position);
    }

    private bool IsHouseBuilt()
    {
        bool aBuilt = controllerA != null
            && controllerA.HouseAToShow != null
            && controllerA.HouseAToShow.activeInHierarchy;

        bool bBuilt = controllerB != null
            && controllerB.HouseAToShow != null
            && controllerB.HouseAToShow.activeInHierarchy;

        return aBuilt || bBuilt;
    }

    private bool IsCampFireBuilt()
    {
        bool aBuilt = controllerA != null
            && controllerA.CampFireToShow != null
            && controllerA.CampFireToShow.activeInHierarchy;

        bool bBuilt = controllerB != null
            && controllerB.CampFireToShow != null
            && controllerB.CampFireToShow.activeInHierarchy;

        return aBuilt || bBuilt;
    }

    private void HandleHouseBuiltState()
    {
        _buildRequested = false;
        _fireBuildRequested = false;
        _homeCubeMeetSent = false;
        _fireCubeMeetSent = false;
        _waitingForBothOnHomeCube = false;
        _waitingForBothOnFireCube = false;
        _firePlanAgreed = false;
        _fireTalkInitialized = false;
        _fireWorkerLocked = false;
        _fireWorkerIsA = false;
        _fireAfterHouseTimer = 0f;
        _activeBuilder = null;
        _activeHelper = null;
        _activeBuilderChopper = null;
        _activeHelperChopper = null;

        if (agentA != null) agentA.BecomeFriends();
        if (agentB != null) agentB.BecomeFriends();

        if (chopperA != null) chopperA.ReleaseHoldAndResume();
        if (chopperB != null) chopperB.ReleaseHoldAndResume();

        if (stopChoppersAfterHouseBuilt)
        {
            // Si la phase feu est active et pas encore construite, on ne stoppe pas les IA.
            bool keepRunningForFire = enableCoopFireBuild && CanRunCoopFireBuild() && !IsCampFireBuilt();
            if (!keepRunningForFire)
            {
                if (chopperA != null && chopperA.IsAutoRunning) chopperA.ForceStop();
                if (chopperB != null && chopperB.IsAutoRunning) chopperB.ForceStop();
            }
        }
    }

    private void HoldHelperAtHomeDuringFire(AutoTreeChopper helperChopper)
    {
        if (helperChopper == null) return;
        GameObject homeCube = ResolveHomeCubeObject();
        if (homeCube != null)
        {
            helperChopper.RequestMeetAt(homeCube.transform.position, Mathf.Max(1.2f, homeCubeBuildRadius), true);
            return;
        }

        helperChopper.RequestMeetAt(helperChopper.transform.position, 0.8f, true);
    }

    private void MoveResourcesToBuilderForFire(ThirdPersonController builder, ThirdPersonController helper, int needWood, int needRock)
    {
        if (builder == null || helper == null) return;

        int missingWood = Mathf.Max(0, needWood - builder.TreesDestroyed);
        if (missingWood > 0)
        {
            int movedWood = helper.RemoveWood(missingWood);
            builder.AddWood(movedWood);
        }

        int missingRock = Mathf.Max(0, needRock - builder.RocksDestroyed);
        if (missingRock > 0)
        {
            int movedRock = helper.RemoveRock(missingRock);
            builder.AddRock(movedRock);
        }
    }

    private void ForceFinalizeCampFireNow()
    {
        if (IsCampFireBuilt()) return;

        ThirdPersonController builder = _fireWorkerIsA ? controllerA : controllerB;
        ThirdPersonController helper = builder == controllerA ? controllerB : controllerA;
        AutoTreeChopper builderChopper = builder == controllerA ? chopperA : chopperB;
        AutoTreeChopper helperChopper = builder == controllerA ? chopperB : chopperA;
        GameObject fireCube = ResolveFireCubeObject();
        if (builder == null || helper == null || fireCube == null) return;

        _firePlanAgreed = true;
        _fireTalkInitialized = false;
        _waitingForBothOnFireCube = true;

        MoveResourcesToBuilderForFire(builder, helper, Mathf.Max(0, fireWoodCost), Mathf.Max(0, fireRockCost));
        if (builder.TreesDestroyed < fireWoodCost) builder.AddWood(fireWoodCost - builder.TreesDestroyed);
        if (builder.RocksDestroyed < fireRockCost) builder.AddRock(fireRockCost - builder.RocksDestroyed);

        if (builderChopper != null) builderChopper.RequestMeetAt(fireCube.transform.position, fireCubeBuildRadius, true);
        if (helperChopper != null) helperChopper.RequestMeetAt(fireCube.transform.position, fireCubeBuildRadius, true);

        SnapControllerToPoint(builder, fireCube.transform.position);
        SnapControllerToPoint(helper, fireCube.transform.position);

        bool built = builder.TryBuildCampFireAtFireTarget(true);
        if (!built)
        {
            if (builder.CampFireToShow == null && !string.IsNullOrWhiteSpace(builder.CampFireName))
                builder.CampFireToShow = GameObject.Find(builder.CampFireName);
            if (helper.CampFireToShow == null && !string.IsNullOrWhiteSpace(helper.CampFireName))
                helper.CampFireToShow = GameObject.Find(helper.CampFireName);

            if (builder.CampFireToShow != null) builder.CampFireToShow.SetActive(true);
            if (helper.CampFireToShow != null) helper.CampFireToShow.SetActive(true);
            if (builder.FireMarkerToHide != null) builder.FireMarkerToHide.SetActive(false);
            if (helper.FireMarkerToHide != null) helper.FireMarkerToHide.SetActive(false);
        }

        _fireBuildRequested = false;
        _waitingForBothOnFireCube = false;
        _fireCubeMeetSent = false;
        _fireAfterHouseTimer = 0f;
    }

    private void SnapControllerToPoint(ThirdPersonController controller, Vector3 point)
    {
        if (controller == null) return;
        CharacterController cc = controller.GetComponent<CharacterController>();
        if (cc != null) cc.enabled = false;
        Vector3 p = controller.transform.position;
        p.x = point.x;
        p.z = point.z;
        controller.transform.position = p;
        if (cc != null) cc.enabled = true;
    }

    private bool ShouldFinalizeBuiltFlow()
    {
        // Evite de stopper les IA si la maison est deja active au demarrage de la scene.
        return _buildRequested
            || _fireBuildRequested
            || _waitingForBothOnHomeCube
            || _waitingForBothOnFireCube
            || _activeBuilder != null
            || _activeHelper != null;
    }

    private void DisableAutonomousBuildIfNeeded()
    {
        if (chopperA != null) chopperA.allowAutonomousBuild = false;
        if (chopperB != null) chopperB.allowAutonomousBuild = false;
    }

    private void ApplyNavigationSafetyDefaults()
    {
        ApplyNavigationSafetyTo(chopperA);
        ApplyNavigationSafetyTo(chopperB);
    }

    private void ApplyNavigationSafetyTo(AutoTreeChopper chopper)
    {
        if (chopper == null) return;
        chopper.autoStart = true;
        chopper.allowManualToggle = false;
        chopper.enableObstacleAvoidance = true;
        chopper.enableReactiveUnblock = true;
        chopper.aggressiveRockBypass = true;
        chopper.ignoreFarMeetupPoints = false;
        chopper.maxTargetDistanceFromCurrent = Mathf.Min(chopper.maxTargetDistanceFromCurrent, 16f);
        chopper.maxRoamDistanceFromSpawn = Mathf.Min(chopper.maxRoamDistanceFromSpawn, 26f);
        chopper.maxMeetupDistance = Mathf.Max(chopper.maxMeetupDistance, 120f);
        if (chopper.blockedTurnAngle < 80f) chopper.blockedTurnAngle = 80f;
        if (chopper.rockBypassAngle < 110f) chopper.rockBypassAngle = 110f;
        if (chopper.blockedTurnCooldown > 0.25f) chopper.blockedTurnCooldown = 0.25f;
    }

    private void EnsureAgentsAutoRunning()
    {
        if (chopperA != null) chopperA.EnsureAutoRunning();
        if (chopperB != null) chopperB.EnsureAutoRunning();
    }

    private void SetHarvestModeForBoth(AutoTreeChopper.HarvestMode mode, bool releaseHold = true)
    {
        if (chopperA != null)
        {
            if (releaseHold) chopperA.ReleaseHoldAndResume();
            if (mode == AutoTreeChopper.HarvestMode.Rocks) chopperA.SetHarvestModeRocks();
            else chopperA.SetHarvestModeTrees();
        }

        if (chopperB != null)
        {
            if (releaseHold) chopperB.ReleaseHoldAndResume();
            if (mode == AutoTreeChopper.HarvestMode.Rocks) chopperB.SetHarvestModeRocks();
            else chopperB.SetHarvestModeTrees();
        }
    }

    private void SetHarvestRolesForFire(bool needsWood, bool needsRock)
    {
        if (chopperA != null) chopperA.ReleaseHoldAndResume();
        if (chopperB != null) chopperB.ReleaseHoldAndResume();

        if (needsWood && needsRock)
        {
            // Repartition stable: A = bois, B = pierres.
            if (chopperA != null) chopperA.SetHarvestModeTrees();
            if (chopperB != null) chopperB.SetHarvestModeRocks();
            return;
        }

        if (needsWood)
        {
            SetHarvestModeForBoth(AutoTreeChopper.HarvestMode.Trees);
            return;
        }

        if (needsRock)
        {
            SetHarvestModeForBoth(AutoTreeChopper.HarvestMode.Rocks);
        }
    }

    private bool HasCoreReferences()
    {
        return agentA != null && agentB != null
            && controllerA != null && controllerB != null
            && chopperA != null && chopperB != null;
    }

    private void AutoResolveReferences()
    {
        if (agentA == null || agentB == null)
        {
            AgentSocialAI[] agents = FindObjectsByType<AgentSocialAI>(FindObjectsSortMode.None);
            if (agents.Length >= 2)
            {
                if (agentA == null) agentA = agents[0];
                if (agentB == null) agentB = agents[1];
            }
        }

        if (controllerA == null && agentA != null) controllerA = agentA.GetComponent<ThirdPersonController>();
        if (controllerB == null && agentB != null) controllerB = agentB.GetComponent<ThirdPersonController>();
        if (chopperA == null && agentA != null) chopperA = agentA.GetComponent<AutoTreeChopper>();
        if (chopperB == null && agentB != null) chopperB = agentB.GetComponent<AutoTreeChopper>();

        if (agentA != null && agentB != null)
        {
            agentA.partner = agentB;
            agentB.partner = agentA;
            agentA.autoFindPartner = false;
            agentB.autoFindPartner = false;
        }

        DisableAutonomousBuildIfNeeded();
        ApplyNavigationSafetyDefaults();
    }
}

