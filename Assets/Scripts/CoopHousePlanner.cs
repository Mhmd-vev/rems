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

    [Header("Build On Home Cube")]
    public bool requireBothAlliesOnHomeCubeForBuild = true;
    public float homeCubeBuildRadius = 0.9f;

    [Header("Coop Fire Build")]
    public bool enableCoopFireBuild = false;
    public bool requireBothAlliesOnFireCubeForBuild = true;
    public float fireCubeBuildRadius = 1.0f;
    public int fireWoodCost = 2;
    public int fireRockCost = 2;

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

    // FIX: flags pour éviter le spam de RequestMeetAt chaque frame
    private bool _talkMeetSent = false;
    private bool _forcedMeetupSent = false;
    private bool _homeCubeMeetSent = false;
    private bool _fireCubeMeetSent = false;

    private ThirdPersonController _activeBuilder;
    private ThirdPersonController _activeHelper;
    private AutoTreeChopper _activeBuilderChopper;
    private AutoTreeChopper _activeHelperChopper;

    private void Awake()
    {
        // Retour au comportement "maison uniquement" (avant la phase feu coop).
        enableCoopFireBuild = false;
        AutoResolveReferences();
        DisableAutonomousBuildIfNeeded();
    }

    private void Update()
    {
        if (!HasCoreReferences())
        {
            AutoResolveReferences();
            return;
        }

        if (!IsHouseBuilt())
        {
            SetHarvestModeForBoth(AutoTreeChopper.HarvestMode.Trees);
        }

        if (_buildRequested && !IsHouseBuilt())
        {
            KeepAgentsOnHomeCubeDuringBuild();
            return;
        }

        if (enableCoopFireBuild && CanRunCoopFireBuild() && IsHouseBuilt() && !IsCampFireBuilt())
        {
            HandleCoopFireBuild();
            return;
        }

        if (IsHouseBuilt()
            && (!enableCoopFireBuild || !CanRunCoopFireBuild() || IsCampFireBuilt())
            && ShouldFinalizeBuiltFlow())
        {
            HandleHouseBuiltState();
            return;
        }

        bool inSharedPerimeter = Vector3.Distance(agentA.transform.position, agentB.transform.position) <= sharedThinkingRadius;
        bool bothAllied = agentA.IsAllied && agentB.IsAllied;

        HandleForcedMeetup(bothAllied);

        // FIX: on ne passe dans HandleTalkPhase que si les agents ne sont pas encore bloqués
        // par le forced meetup, pour éviter les conflits d'états
        if (!_meetupActive)
        {
            if (HandleTalkPhase(bothAllied))
            {
                _thinkingTimer = 0f;
                return;
            }
        }

        if (!inSharedPerimeter || !bothAllied)
        {
            _thinkingTimer = 0f;
            return;
        }

        _thinkingTimer += Time.deltaTime;
        if (_thinkingTimer < sharedThinkingDuration) return;

        int houseCost = Mathf.Max(1, controllerA.HouseBuildCost);
        int totalWood = controllerA.TreesDestroyed + controllerB.TreesDestroyed;
        if (totalWood < houseCost) return;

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

        // Discussion terminée : libérer les agents
        _talkPhaseActive = false;
        _talkPhaseCompleted = true;
        _talkTimer = 0f;

        // FIX: ReleaseHoldAndResume ne doit être appelé qu'une fois
        if (chopperA != null) chopperA.ReleaseHoldAndResume();
        if (chopperB != null) chopperB.ReleaseHoldAndResume();

        return false;
    }

    // FIX : ne pas spammer RequestMeetAt si le meetup est déjà en cours
    private void HandleForcedMeetup(bool bothAllied)
    {
        if (!enableForcedMeetup) return;

        if (bothAllied)
        {
            _noAllianceTimer = 0f;
            if (_meetupActive)
            {
                _meetupActive = false;
                _forcedMeetupSent = false;

                // FIX: ne libérer que si la talk phase n'a pas encore pris la main
                if (!_talkPhaseActive && !_talkPhaseCompleted)
                {
                    if (chopperA != null) chopperA.ReleaseHoldAndResume();
                    if (chopperB != null) chopperB.ReleaseHoldAndResume();
                }
            }
            return;
        }

        _noAllianceTimer += Time.deltaTime;
        if (!_meetupActive && _noAllianceTimer >= noAllianceTimeout)
        {
            _currentMeetupPoint = ResolveMeetupPoint();
            _meetupActive = true;
            _forcedMeetupSent = false;
            _noAllianceTimer = 0f;
        }

        // FIX: envoyer une seule fois, pas chaque frame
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

        float radius = Mathf.Max(0.2f, homeCubeBuildRadius);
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

    // FIX: ne pas renvoyer si déjà en route
    private void SendBothAlliesToHomeCube()
    {
        if (_homeCubeMeetSent) return;

        GameObject homeCube = ResolveHomeCubeObject();
        if (homeCube == null) return;

        Vector3 p = homeCube.transform.position;
        if (chopperA != null) chopperA.RequestMeetAt(p, homeCubeBuildRadius, true);
        if (chopperB != null) chopperB.RequestMeetAt(p, homeCubeBuildRadius, true);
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
        if (_fireBuildRequested)
        {
            KeepAgentsOnFireCubeDuringBuild();
            return;
        }

        bool bothAllied = agentA.IsAllied && agentB.IsAllied;
        if (!bothAllied) return;

        int totalWood = controllerA.TreesDestroyed + controllerB.TreesDestroyed;
        int totalRock = controllerA.RocksDestroyed + controllerB.RocksDestroyed;
        int needWood = Mathf.Max(0, fireWoodCost);
        int needRock = Mathf.Max(0, fireRockCost);

        if (totalRock < needRock)
        {
            if (!HasAnyRockAvailable())
            {
                _fireBuildRequested = false;
                return;
            }
            SetHarvestModeForBoth(AutoTreeChopper.HarvestMode.Rocks);
            return;
        }

        if (totalWood < needWood)
        {
            SetHarvestModeForBoth(AutoTreeChopper.HarvestMode.Trees);
            return;
        }

        SetHarvestModeForBoth(AutoTreeChopper.HarvestMode.Trees);

        if (requireBothAlliesOnFireCubeForBuild && !AreBothAlliesOnFireCube())
        {
            _waitingForBothOnFireCube = true;
            SendBothAlliesToFireCube();
            return;
        }

        _waitingForBothOnFireCube = false;
        _fireCubeMeetSent = false;
        TriggerSharedFireBuild(needWood, needRock);
    }

    private void TriggerSharedFireBuild(int needWood, int needRock)
    {
        ThirdPersonController builder = PickFireBuilder();
        ThirdPersonController helper = builder == controllerA ? controllerB : controllerA;
        AutoTreeChopper builderChopper = builder == controllerA ? chopperA : chopperB;
        AutoTreeChopper helperChopper = builder == controllerA ? chopperB : chopperA;

        int missingWood = needWood - builder.TreesDestroyed;
        if (missingWood > 0)
        {
            int movedWood = helper.RemoveWood(missingWood);
            builder.AddWood(movedWood);
        }

        int missingRock = needRock - builder.RocksDestroyed;
        if (missingRock > 0)
        {
            int movedRock = helper.RemoveRock(missingRock);
            builder.AddRock(movedRock);
        }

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

        // FIX: envoyer une seule fois
        if (!_fireCubeMeetSent)
        {
            _fireCubeMeetSent = true;
            if (_activeHelperChopper != null)
                _activeHelperChopper.RequestMeetAt(p, fireCubeBuildRadius, true);
            if (_activeBuilderChopper != null)
                _activeBuilderChopper.RequestMeetAt(p, fireCubeBuildRadius, true);
        }

        if (_activeBuilder != null)
        {
            bool built = _activeBuilder.TryBuildCampFireAtFireTarget(true);
            if (built)
            {
                _fireBuildRequested = false;
                _fireCubeMeetSent = false;
            }
        }
    }

    private bool CanRunCoopFireBuild()
    {
        if (controllerA == null || controllerB == null) return false;
        if (!controllerA.EnableCampFireBuild || !controllerB.EnableCampFireBuild) return false;
        return ResolveFireCubeObject() != null;
    }

    private bool HasAnyRockAvailable()
    {
        RockHealth[] all = FindObjectsOfType<RockHealth>();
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

        // FIX: envoyer une seule fois
        if (!_homeCubeMeetSent)
        {
            _homeCubeMeetSent = true;
            if (_activeHelperChopper != null)
                _activeHelperChopper.RequestMeetAt(p, homeCubeBuildRadius, true);
        }

        if (_activeBuilderChopper == null && _activeBuilder != null)
        {
            _activeBuilder.StartGoHome(false);
        }

        if (_activeBuilder != null)
        {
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
            if (chopperA != null && chopperA.IsAutoRunning) chopperA.ForceStop();
            if (chopperB != null && chopperB.IsAutoRunning) chopperB.ForceStop();
        }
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

    private void SetHarvestModeForBoth(AutoTreeChopper.HarvestMode mode)
    {
        if (chopperA != null)
        {
            if (mode == AutoTreeChopper.HarvestMode.Rocks) chopperA.SetHarvestModeRocks();
            else chopperA.SetHarvestModeTrees();
        }

        if (chopperB != null)
        {
            if (mode == AutoTreeChopper.HarvestMode.Rocks) chopperB.SetHarvestModeRocks();
            else chopperB.SetHarvestModeTrees();
        }
    }

    private bool HasCoreReferences()
    {
        return agentA != null && agentB != null && controllerA != null && controllerB != null;
    }

    private void AutoResolveReferences()
    {
        if (agentA == null || agentB == null)
        {
            AgentSocialAI[] agents = FindObjectsOfType<AgentSocialAI>();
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

        DisableAutonomousBuildIfNeeded();
    }
}
