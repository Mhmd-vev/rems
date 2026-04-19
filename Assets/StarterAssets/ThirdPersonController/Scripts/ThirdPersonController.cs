﻿ using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM 
using UnityEngine.InputSystem;
#endif

/* Note: animations are called via the controller for both the character and capsule using animator null checks
 */

namespace StarterAssets
{
    [RequireComponent(typeof(CharacterController))]
#if ENABLE_INPUT_SYSTEM 
    [RequireComponent(typeof(PlayerInput))]
#endif
    public class ThirdPersonController : MonoBehaviour
    {
        [Header("Player")]
        [Tooltip("Move speed of the character in m/s")]
        public float MoveSpeed = 2.0f;

        [Tooltip("Sprint speed of the character in m/s")]
        public float SprintSpeed = 5.335f;

        [Tooltip("How fast the character turns to face movement direction")]
        [Range(0.0f, 0.3f)]
        public float RotationSmoothTime = 0.12f;

        [Tooltip("Acceleration and deceleration")]
        public float SpeedChangeRate = 10.0f;

        public AudioClip LandingAudioClip;
        public AudioClip[] FootstepAudioClips;
        [Range(0, 1)] public float FootstepAudioVolume = 0.5f;

        [Space(10)]
        [Tooltip("The height the player can jump")]
        public float JumpHeight = 1.2f;

        [Tooltip("The character uses its own gravity value. The engine default is -9.81f")]
        public float Gravity = -15.0f;

        [Space(10)]
        [Tooltip("Time required to pass before being able to jump again. Set to 0f to instantly jump again")]
        public float JumpTimeout = 0.50f;

        [Tooltip("Time required to pass before entering the fall state. Useful for walking down stairs")]
        public float FallTimeout = 0.15f;

        [Header("Attack")]
        [Tooltip("Portée du coup de poing")]
        public float PunchRange = 2.0f; // doit correspondre au highlightRange des arbres
        [Tooltip("Dégâts infligés par coup")]
        public int PunchDamage = 1;
        [Tooltip("Portée pour casser un rocher avec E")]
        public float RockBreakRange = 2.5f;
        [Tooltip("Dégâts infligés au rocher avec E")]
        public int RockDamage = 1;

        [Header("Hunger & Fishing")]
        [Tooltip("Niveau maximum de faim")]
        public float MaxHunger = 100f;
        [Tooltip("Vitesse à laquelle la faim baisse par seconde")]
        public float HungerDepletionRate = 1f;
        [Tooltip("Portée pour attraper un poisson")]
        public float FishCatchRange = 2.5f;
        
        [SerializeField] private float _currentHunger;
        public float CurrentHunger => _currentHunger;
        [SerializeField] private int _fishesCaught;
        public int FishesCaught => _fishesCaught;

        [Header("Stats")]
        [Tooltip("Nombre d'arbres détruits par ce personnage")]
        [SerializeField] private int _treesDestroyed;
        public int TreesDestroyed => _treesDestroyed;
        [Tooltip("Nombre de rochers détruits par ce personnage")]
        [SerializeField] private int _rocksDestroyed;
        public int RocksDestroyed => _rocksDestroyed;
        [Tooltip("Total d'arbres recoltes depuis le debut de la partie (ne diminue pas).")]
        [SerializeField] private int _totalTreesCollected;
        public int TotalTreesCollected => _totalTreesCollected;
        [Tooltip("Total de rochers recoltes depuis le debut de la partie (ne diminue pas).")]
        [SerializeField] private int _totalRocksCollected;
        public int TotalRocksCollected => _totalRocksCollected;
        public bool IsGoingHome => _isGoingHome;
        public bool HasReachedHome => _hasReachedHome;
        public bool IsReturningToStart => _isReturningToStart;
        public bool IsHouseBuilt => HouseAToShow != null && HouseAToShow.activeInHierarchy;
        public bool IsCampFireBuilt => CampFireToShow != null && CampFireToShow.activeInHierarchy;
        public bool IsWellBuilt => WellToShow != null && WellToShow.activeInHierarchy;

        [Header("Retour Maison")]
        [Tooltip("Nombre d'arbres à détruire avant d'aller vers Cube2maison")]
        public int TreesToGoHome = 3;
        [Tooltip("Nom de l'objet cible dans la scène")]
        public string HomeTargetName = "Cube2maison";
        [Tooltip("Reference directe de la cible maison (recommande).")]
        public Transform HomeTargetTransform;
        [Tooltip("Objet Cube2maison à masquer quand House A apparaît")]
        public GameObject HomeMarkerToHide;
        [Tooltip("Distance d'arrêt autour de la cible")]
        public float HomeStoppingDistance = 1.5f;
        [Tooltip("Quand le perso arrive, le replacer exactement sur le centre XZ de Cube2maison")]
        public bool SnapToHomeTargetOnArrival = true;
        [Tooltip("Distance max autorisee vers la cible maison (securite anti sortie de map).")]
        public float MaxAllowedHomeTargetDistance = 120f;
        [Tooltip("Distance max d'un snap instantane (anti teleports anormaux).")]
        public float MaxSnapDistance = 25f;

        [Header("House A")]
        [Tooltip("Objet House A à afficher quand le perso atteint Cube2maison")]
        public GameObject HouseAToShow;
        [Tooltip("Nombre de branches utilisées pour construire House A")]
        public int HouseBuildCost = 3;
        [Tooltip("Nom de House A si la référence directe n'est pas assignée")]
        public string HouseAName = "House A";
        [Tooltip("Masquer House A au démarrage")]
        public bool HideHouseAAtStart = true;
        [Tooltip("Mode solo: toujours 1 personnage requis")]
        public int MinPeopleAtHomeToBuildHouse = 1;
        [Tooltip("Rayon autour de Cube2maison pour compter les personnages")]
        public float HousePeopleCheckRadius = 1.8f;

        [Header("Feature Toggles")]
        [Tooltip("Force le masquage de toutes les constructions au demarrage")]
        public bool ForceHideBuildingsAtStart = true;
        [Tooltip("Activer la logique de construction de la maison")]
        public bool EnableHouseBuild = true;
        [Tooltip("Activer la logique de construction du feu")]
        public bool EnableCampFireBuild = false;
        [Tooltip("Activer la logique de construction du puits")]
        public bool EnableWellBuild = false;

        [Header("CampFire")]
        [Tooltip("Nom du marqueur pour construire le feu")]
        public string FireTargetName = "Cube2feu";
        [Tooltip("Objet Cube2feu à masquer quand le feu apparaît")]
        public GameObject FireMarkerToHide;
        [Tooltip("Distance d'activation autour de Cube2feu")]
        public float FireBuildDistance = 1.5f;
        [Tooltip("Objet CampFire à afficher quand le perso arrive sur Cube2feu")]
        public GameObject CampFireToShow;
        [Tooltip("Nombre de branches utilisées pour construire CampFire")]
        public int CampFireBuildCost = 2;
        [Tooltip("Nombre de rochers utilises pour construire CampFire")]
        public int CampFireRockCost = 2;
        [Tooltip("Nom de CampFire si la référence directe n'est pas assignée")]
        public string CampFireName = "CampFire";
        [Tooltip("Masquer CampFire au démarrage")]
        public bool HideCampFireAtStart = true;
        [Tooltip("Mode solo: toujours 1 personnage requis")]
        public int MinPeopleAtFireToBuildCampFire = 1;
        [Tooltip("Rayon autour de Cube2feu pour compter les personnages")]
        public float FirePeopleCheckRadius = 1.8f;
        [Tooltip("Replacer exactement sur Cube2feu avant de tenter la construction")]
        public bool SnapToFireTargetOnBuild = true;

        [Header("Well")]
        [Tooltip("Nom du marqueur pour construire le puits")]
        public string WellTargetName = "Cube2puits";
        [Tooltip("Objet Cube2puits à masquer quand le puits apparaît")]
        public GameObject WellMarkerToHide;
        [Tooltip("Distance d'activation autour de Cube2puits")]
        public float WellBuildDistance = 1.5f;
        [Tooltip("Objet well à afficher quand le perso arrive sur Cube2puits")]
        public GameObject WellToShow;
        [Tooltip("Nombre de rocks utilisés pour construire le puits")]
        public int WellBuildCost = 2;
        [Tooltip("Nombre de branches utilisees pour construire le puits")]
        public int WellWoodCost = 0;
        [Tooltip("Nom de well si la référence directe n'est pas assignée")]
        public string WellName = "well";
        [Tooltip("Masquer well au démarrage")]
        public bool HideWellAtStart = true;

        [Header("Player Grounded")]
        [Tooltip("If the character is grounded or not. Not part of the CharacterController built in grounded check")]
        public bool Grounded = true;

        [Tooltip("Useful for rough ground")]
        public float GroundedOffset = -0.14f;

        [Tooltip("The radius of the grounded check. Should match the radius of the CharacterController")]
        public float GroundedRadius = 0.28f;

        [Tooltip("What layers the character uses as ground")]
        public LayerMask GroundLayers;

        [Header("Cinemachine")]
        [Tooltip("The follow target set in the Cinemachine Virtual Camera that the camera will follow")]
        public GameObject CinemachineCameraTarget;

        [Tooltip("How far in degrees can you move the camera up")]
        public float TopClamp = 70.0f;

        [Tooltip("How far in degrees can you move the camera down")]
        public float BottomClamp = -30.0f;

        [Tooltip("Additional degress to override the camera. Useful for fine tuning camera position when locked")]
        public float CameraAngleOverride = 0.0f;

        [Tooltip("For locking the camera position on all axis")]
        public bool LockCameraPosition = false;

        // cinemachine
        private float _cinemachineTargetYaw;
        private float _cinemachineTargetPitch;

        // player
        private float _speed;
        private float _animationBlend;
        private float _targetRotation = 0.0f;
        private float _rotationVelocity;
        private float _verticalVelocity;
        private float _terminalVelocity = 53.0f;

        // timeout deltatime
        private float _jumpTimeoutDelta;
        private float _fallTimeoutDelta;

        // animation IDs
        private int _animIDSpeed;
        private int _animIDGrounded;
        private int _animIDJump;
        private int _animIDFreeFall;
        private int _animIDMotionSpeed;
        private int _animIDPunch;

#if ENABLE_INPUT_SYSTEM 
        private PlayerInput _playerInput;
#endif
        private Animator _animator;
        private CharacterController _controller;
        private StarterAssetsInputs _input;
        private GameObject _mainCamera;

        private const float _threshold = 0.01f;

        private bool _hasAnimator;
        private bool _isGoingHome;
        private bool _hasReachedHome;
        private bool _isReturningToStart;
        private Transform _homeTarget;
        private Transform _fireTarget;
        private Transform _wellTarget;
        private AutoTreeChopper _autoTreeChopper;
        private bool _houseShown;
        private bool _campFireShown;
        private bool _wellShown;
        private Vector3 _startPosition;
        private Quaternion _startRotation;

        private bool IsCurrentDeviceMouse
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return _playerInput.currentControlScheme == "KeyboardMouse";
#else
				return false;
#endif
            }
        }


        private void Awake()
        {
            // get a reference to our main camera
            if (_mainCamera == null)
            {
                _mainCamera = GameObject.FindGameObjectWithTag("MainCamera");
            }

            // Important: ce bloc doit tourner avant que d'autres scripts ne desactivent ce composant.
            ResolveHouseAReference();
            ResolveCampFireReference();
            ResolveWellReference();
            ForceHideBuildablesOnStart();

            _currentHunger = MaxHunger;
        }

        private void Start()
        {
            _cinemachineTargetYaw = CinemachineCameraTarget.transform.rotation.eulerAngles.y;
            
            _animator = GetComponentInChildren<Animator>();
            _hasAnimator = _animator != null;
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<StarterAssetsInputs>();
            _autoTreeChopper = GetComponent<AutoTreeChopper>();
#if ENABLE_INPUT_SYSTEM 
            _playerInput = GetComponent<PlayerInput>();
#else
			Debug.LogError( "Starter Assets package is missing dependencies. Please use Tools/Starter Assets/Reinstall Dependencies to fix it");
#endif

            AssignAnimationIDs();
            ResolveHouseAReference();
            ResolveCampFireReference();
            ResolveWellReference();
            ForceHideBuildablesOnStart();

            _startPosition = transform.position;
            _startRotation = transform.rotation;

            // reset our timeouts on start
            _jumpTimeoutDelta = JumpTimeout;
            _fallTimeoutDelta = FallTimeout;
        }

        private void ForceHideBuildablesOnStart()
        {
            if (ForceHideBuildingsAtStart)
            {
                // Repart d'un etat propre au lancement Play.
                _treesDestroyed = 0;
                _rocksDestroyed = 0;
                _totalTreesCollected = 0;
                _totalRocksCollected = 0;
            }

            if ((HouseAToShow == null || !HouseAToShow.scene.IsValid()) && !string.IsNullOrWhiteSpace(HouseAName))
            {
                GameObject sceneHouse = GameObject.Find(HouseAName);
                if (sceneHouse != null) HouseAToShow = sceneHouse;
            }
            if ((CampFireToShow == null || !CampFireToShow.scene.IsValid()) && !string.IsNullOrWhiteSpace(CampFireName))
            {
                GameObject sceneCampFire = GameObject.Find(CampFireName);
                if (sceneCampFire != null) CampFireToShow = sceneCampFire;
            }
            if ((WellToShow == null || !WellToShow.scene.IsValid()) && !string.IsNullOrWhiteSpace(WellName))
            {
                GameObject sceneWell = GameObject.Find(WellName);
                if (sceneWell != null) WellToShow = sceneWell;
            }

            if (HouseAToShow != null && (ForceHideBuildingsAtStart || HideHouseAAtStart || !EnableHouseBuild))
            {
                HouseAToShow.SetActive(false);
                _houseShown = false;
            }

            if (CampFireToShow != null && (ForceHideBuildingsAtStart || HideCampFireAtStart || !EnableCampFireBuild))
            {
                CampFireToShow.SetActive(false);
                _campFireShown = false;
            }

            if (WellToShow != null && (ForceHideBuildingsAtStart || HideWellAtStart || !EnableWellBuild))
            {
                WellToShow.SetActive(false);
                _wellShown = false;
            }
        }

        private void Update()
        {
            if (_animator == null) { _animator = GetComponentInChildren<Animator>(); _hasAnimator = _animator != null; }
            if (_input == null)
            {
                _input = GetComponent<StarterAssetsInputs>();
                if (_input == null)
                {
                    return;
                }
            }
            if (EnableHouseBuild)
            {
                CheckHouseBuildTrigger();
            }
            if (EnableCampFireBuild)
            {
                CheckCampFireBuildTrigger();
            }
            if (EnableWellBuild)
            {
                CheckWellBuildTrigger();
            }

            if (_currentHunger > 0f)
            {
                _currentHunger -= HungerDepletionRate * Time.deltaTime;
            }

            if (_isGoingHome)
            {
                GroundedCheck();
                JumpAndGravity();
                MoveToHomeTarget();
                return;
            }

            if (_isReturningToStart)
            {
                // Si le joueur bouge, on annule le retour automatique
                if (_input != null && _input.move != Vector2.zero)
                {
                    _isReturningToStart = false;
                }
                else
                {
                    GroundedCheck();
                    JumpAndGravity();
                    MoveBackToStartPoint();
                    return;
                }
            }

            JumpAndGravity();
            GroundedCheck();
            BreakRockInput();
            Move();
            Punch();
        }

        private void LateUpdate()
        {
            CameraRotation();
        }

        private void AssignAnimationIDs()
        {
            _animIDSpeed = Animator.StringToHash("Speed");
            _animIDGrounded = Animator.StringToHash("Grounded");
            _animIDJump = Animator.StringToHash("Jump");
            _animIDFreeFall = Animator.StringToHash("FreeFall");
            _animIDMotionSpeed = Animator.StringToHash("MotionSpeed");
            _animIDPunch = Animator.StringToHash("punchPlayer");
        }

        private void GroundedCheck()
        {
            // set sphere position, with offset
            Vector3 spherePosition = new Vector3(transform.position.x, transform.position.y - GroundedOffset,
                transform.position.z);
            Grounded = Physics.CheckSphere(spherePosition, GroundedRadius, GroundLayers,
                QueryTriggerInteraction.Ignore);

            // update animator if using character
            if (_hasAnimator)
            {
                _animator.SetBool(_animIDGrounded, Grounded);
            }
        }

        private void CameraRotation()
        {
            // if there is an input and camera position is not fixed
            if (_input.look.sqrMagnitude >= _threshold && !LockCameraPosition)
            {
                //Don't multiply mouse input by Time.deltaTime;
                float deltaTimeMultiplier = IsCurrentDeviceMouse ? 1.0f : Time.deltaTime;

                _cinemachineTargetYaw += _input.look.x * deltaTimeMultiplier;
                _cinemachineTargetPitch += _input.look.y * deltaTimeMultiplier;
            }

            // clamp our rotations so our values are limited 360 degrees
            _cinemachineTargetYaw = ClampAngle(_cinemachineTargetYaw, float.MinValue, float.MaxValue);
            _cinemachineTargetPitch = ClampAngle(_cinemachineTargetPitch, BottomClamp, TopClamp);

            // Cinemachine will follow this target
            CinemachineCameraTarget.transform.rotation = Quaternion.Euler(_cinemachineTargetPitch + CameraAngleOverride,
                _cinemachineTargetYaw, 0.0f);
        }

        private void Move()
        {
            // set target speed based on move speed, sprint speed and if sprint is pressed
            float targetSpeed = _input.sprint ? SprintSpeed : MoveSpeed;

            // a simplistic acceleration and deceleration designed to be easy to remove, replace, or iterate upon

            // note: Vector2's == operator uses approximation so is not floating point error prone, and is cheaper than magnitude
            // if there is no input, set the target speed to 0
            if (_input.move == Vector2.zero) targetSpeed = 0.0f;

            // a reference to the players current horizontal velocity
            float currentHorizontalSpeed = new Vector3(_controller.velocity.x, 0.0f, _controller.velocity.z).magnitude;

            float speedOffset = 0.1f;
            float inputMagnitude = _input.analogMovement ? _input.move.magnitude : 1f;

            // accelerate or decelerate to target speed
            if (currentHorizontalSpeed < targetSpeed - speedOffset ||
                currentHorizontalSpeed > targetSpeed + speedOffset)
            {
                // creates curved result rather than a linear one giving a more organic speed change
                // note T in Lerp is clamped, so we don't need to clamp our speed
                _speed = Mathf.Lerp(currentHorizontalSpeed, targetSpeed * inputMagnitude,
                    Time.deltaTime * SpeedChangeRate);

                // round speed to 3 decimal places
                _speed = Mathf.Round(_speed * 1000f) / 1000f;
            }
            else
            {
                _speed = targetSpeed;
            }

            _animationBlend = Mathf.Lerp(_animationBlend, targetSpeed, Time.deltaTime * SpeedChangeRate);
            if (_animationBlend < 0.01f) _animationBlend = 0f;

            // normalise input direction
            Vector3 inputDirection = new Vector3(_input.move.x, 0.0f, _input.move.y).normalized;

            // note: Vector2's != operator uses approximation so is not floating point error prone, and is cheaper than magnitude
            // if there is a move input rotate player when the player is moving
            if (_input.move != Vector2.zero)
            {
                _targetRotation = Mathf.Atan2(inputDirection.x, inputDirection.z) * Mathf.Rad2Deg +
                                  _mainCamera.transform.eulerAngles.y;
                float rotation = Mathf.SmoothDampAngle(transform.eulerAngles.y, _targetRotation, ref _rotationVelocity,
                    RotationSmoothTime);

                // rotate to face input direction relative to camera position
                transform.rotation = Quaternion.Euler(0.0f, rotation, 0.0f);
            }


            Vector3 targetDirection = Quaternion.Euler(0.0f, _targetRotation, 0.0f) * Vector3.forward;

            // move the player
            _controller.Move(targetDirection.normalized * (_speed * Time.deltaTime) +
                             new Vector3(0.0f, _verticalVelocity, 0.0f) * Time.deltaTime);

            // update animator if using character
            if (_hasAnimator)
            {
                _animator.SetFloat(_animIDSpeed, _animationBlend);
                _animator.SetFloat(_animIDMotionSpeed, inputMagnitude);
            }
        }

        private void JumpAndGravity()
        {
            if (Grounded)
            {
                // reset the fall timeout timer
                _fallTimeoutDelta = FallTimeout;

                // update animator if using character
                if (_hasAnimator)
                {
                    _animator.SetBool(_animIDJump, false);
                    _animator.SetBool(_animIDFreeFall, false);
                }

                // stop our velocity dropping infinitely when grounded
                if (_verticalVelocity < 0.0f)
                {
                    _verticalVelocity = -2f;
                }

                // Jump
                if (_input.jump && _jumpTimeoutDelta <= 0.0f)
                {
                    // the square root of H * -2 * G = how much velocity needed to reach desired height
                    _verticalVelocity = Mathf.Sqrt(JumpHeight * -2f * Gravity);

                    // update animator if using character
                    if (_hasAnimator)
                    {
                        _animator.SetBool(_animIDJump, true);
                    }
                }

                // jump timeout
                if (_jumpTimeoutDelta >= 0.0f)
                {
                    _jumpTimeoutDelta -= Time.deltaTime;
                }
            }
            else
            {
                // reset the jump timeout timer
                _jumpTimeoutDelta = JumpTimeout;

                // fall timeout
                if (_fallTimeoutDelta >= 0.0f)
                {
                    _fallTimeoutDelta -= Time.deltaTime;
                }
                else
                {
                    // update animator if using character
                    if (_hasAnimator)
                    {
                        _animator.SetBool(_animIDFreeFall, true);
                    }
                }

                // if we are not grounded, do not jump
                _input.jump = false;
            }

            // apply gravity over time if under terminal (multiply by delta time twice to linearly speed up over time)
            if (_verticalVelocity < _terminalVelocity)
            {
                _verticalVelocity += Gravity * Time.deltaTime;
            }
        }

        private void Punch()
        {
            if (_input.punch)
            {
                _input.punch = false;
                if (_hasAnimator)
                {
                    _animator.SetTrigger(_animIDPunch);
                }

                // Détection de l'arbre le plus proche dans le rayon PunchRange
                Collider[] hits = Physics.OverlapSphere(transform.position, PunchRange);
                float closestDist = float.MaxValue;
                TreeHealth closestTree = null;
                foreach (Collider col in hits)
                {
                    TreeHealth tree = col.GetComponentInParent<TreeHealth>();
                    if (tree != null)
                    {
                        float dist = Vector3.Distance(transform.position, tree.transform.position);
                        if (dist < closestDist)
                        {
                            closestDist = dist;
                            closestTree = tree;
                        }
                    }
                }
                if (closestTree != null)
                {
                    closestTree.TakeDamage(PunchDamage, gameObject);
                }
            }
        }

        public void OnTreeDestroyedByPlayer()
        {
            _treesDestroyed++;
            _totalTreesCollected++;
        }

        public void AddWood(int amount)
        {
            if (amount <= 0) return;
            _treesDestroyed += amount;
        }

        public int RemoveWood(int amount)
        {
            if (amount <= 0) return 0;
            int removed = Mathf.Min(_treesDestroyed, amount);
            _treesDestroyed -= removed;
            return removed;
        }

        public void OnRockDestroyedByPlayer()
        {
            _rocksDestroyed++;
            _totalRocksCollected++;
        }

        public void AddRock(int amount)
        {
            if (amount <= 0) return;
            _rocksDestroyed += amount;
        }

        public int RemoveRock(int amount)
        {
            if (amount <= 0) return 0;
            int removed = Mathf.Min(_rocksDestroyed, amount);
            _rocksDestroyed -= removed;
            return removed;
        }

        public void OnFishCaught()
        {
            _fishesCaught++;
            _currentHunger = Mathf.Min(MaxHunger, _currentHunger + 50f);
            Debug.Log($"[ThirdPersonController] Poisson attrapé ! Faim restaurée à {_currentHunger:F0}/{MaxHunger}.");
        }

        public bool TryBuildCampFireAtFireTarget(bool snapToTarget = true)
        {
            if (!EnableCampFireBuild) return false;

            if (_fireTarget == null)
            {
                GameObject fireTargetObject = GameObject.Find(FireTargetName);
                if (fireTargetObject != null)
                {
                    _fireTarget = fireTargetObject.transform;
                    if (FireMarkerToHide == null)
                    {
                        FireMarkerToHide = fireTargetObject;
                    }
                }
            }

            if (_fireTarget == null) return false;

            if (snapToTarget && SnapToFireTargetOnBuild)
            {
                TrySnapToTargetXZ(_fireTarget.position);
            }

            Vector3 toTarget = _fireTarget.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude > FireBuildDistance)
            {
                return false;
            }

            ShowCampFire();
            return _campFireShown;
        }

        public bool TryGetFireTargetPosition(out Vector3 worldPosition)
        {
            worldPosition = transform.position;
            if (!EnableCampFireBuild) return false;

            if (_fireTarget == null)
            {
                GameObject fireTargetObject = GameObject.Find(FireTargetName);
                if (fireTargetObject != null)
                {
                    _fireTarget = fireTargetObject.transform;
                    if (FireMarkerToHide == null)
                    {
                        FireMarkerToHide = fireTargetObject;
                    }
                }
            }

            if (_fireTarget == null) return false;
            worldPosition = _fireTarget.position;
            return true;
        }

        public bool TryBuildHouseAtHomeTarget(bool snapToTarget = true)
        {
            if (!EnableHouseBuild) return false;
            ResolveHomeTarget();

            if (_homeTarget == null) return false;

            if (snapToTarget && SnapToHomeTargetOnArrival)
            {
                TrySnapToTargetXZ(_homeTarget.position);
            }

            Vector3 toHome = _homeTarget.position - transform.position;
            toHome.y = 0f;
            if (toHome.magnitude > HomeStoppingDistance)
            {
                return false;
            }

            ShowHouseA();
            return _houseShown;
        }

        public bool TryGetWellTargetPosition(out Vector3 worldPosition)
        {
            worldPosition = transform.position;
            if (!EnableWellBuild) return false;

            if (_wellTarget == null)
            {
                GameObject wellTargetObject = GameObject.Find(WellTargetName);
                if (wellTargetObject != null)
                {
                    _wellTarget = wellTargetObject.transform;
                    if (WellMarkerToHide == null)
                    {
                        WellMarkerToHide = wellTargetObject;
                    }
                }
            }

            if (_wellTarget == null) return false;
            worldPosition = _wellTarget.position;
            return true;
        }

        public bool TryBuildWellAtWellTarget(bool snapToTarget = true)
        {
            if (!EnableWellBuild) return false;

            if (_wellTarget == null)
            {
                GameObject wellTargetObject = GameObject.Find(WellTargetName);
                if (wellTargetObject != null)
                {
                    _wellTarget = wellTargetObject.transform;
                    if (WellMarkerToHide == null)
                    {
                        WellMarkerToHide = wellTargetObject;
                    }
                }
            }

            if (_wellTarget == null) return false;

            if (snapToTarget)
            {
                TrySnapToTargetXZ(_wellTarget.position);
            }

            Vector3 toTarget = _wellTarget.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude > WellBuildDistance)
            {
                return false;
            }

            ShowWell();
            return _wellShown;
        }

        private void BreakRockInput()
        {
#if ENABLE_INPUT_SYSTEM
            bool ePressedThisFrame = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
            bool ePressedThisFrame = Input.GetKeyDown(KeyCode.E);
#endif
            if (!ePressedThisFrame) return;

            Collider[] hits = Physics.OverlapSphere(transform.position, RockBreakRange);
            float closestDist = float.MaxValue;
            RockHealth closestRock = null;
            foreach (Collider col in hits)
            {
                RockHealth rock = col.GetComponentInParent<RockHealth>();
                if (rock != null)
                {
                    float dist = Vector3.Distance(transform.position, rock.transform.position);
                    if (dist < closestDist)
                    {
                        closestDist = dist;
                        closestRock = rock;
                    }
                }
            }

            if (closestRock != null)
            {
                if (_hasAnimator)
                {
                    _animator.SetTrigger(_animIDPunch);
                }
                closestRock.TakeDamage(RockDamage, gameObject);
            }
        }

        public void StartGoHome(bool stopAutoChopper = true)
        {
            BeginGoHome(stopAutoChopper);
        }

        private void BeginGoHome(bool stopAutoChopper)
        {
            if (_input == null)
            {
                _input = GetComponent<StarterAssetsInputs>();
            }

            ResolveHomeTarget();

            if (_homeTarget == null)
            {
                Debug.LogWarning($"[ThirdPersonController] Cible '{HomeTargetName}' introuvable.");
                return;
            }

            if (!IsHomeTargetReachable())
            {
                Debug.LogWarning($"[ThirdPersonController] Cible maison trop loin pour '{name}'. Verifie HomeTargetTransform/HomeTargetName.");
                return;
            }

            if (stopAutoChopper && _autoTreeChopper != null && _autoTreeChopper.enabled)
            {
                _autoTreeChopper.ForceStop();
            }

            enabled = true;
            _isGoingHome = true;
            _isReturningToStart = false;
            _hasReachedHome = false;
            if (_input != null)
            {
                _input.move = Vector2.zero;
                _input.sprint = false;
                _input.punch = false;
            }
            Debug.Log("[ThirdPersonController] 3 arbres détruits: déplacement vers Cube2maison.");
        }

        private void MoveToHomeTarget()
        {
            if (_homeTarget == null)
            {
                _isGoingHome = false;
                return;
            }

            Vector3 toTarget = _homeTarget.position - transform.position;
            toTarget.y = 0f;
            float distance = toTarget.magnitude;

            if (distance > Mathf.Max(10f, MaxAllowedHomeTargetDistance * 1.25f))
            {
                _isGoingHome = false;
                if (_hasAnimator)
                {
                    _animator.SetFloat(_animIDSpeed, 0f);
                    _animator.SetFloat(_animIDMotionSpeed, 0f);
                }
                Debug.LogWarning($"[ThirdPersonController] Deplacement maison annule pour '{name}' (distance excessive: {distance:F1}).");
                return;
            }

            if (distance <= HomeStoppingDistance)
            {
                if (SnapToHomeTargetOnArrival)
                {
                    TrySnapToTargetXZ(_homeTarget.position);
                }

                _isGoingHome = false;
                _hasReachedHome = true;
                if (_treesDestroyed >= HouseBuildCost)
                {
                    ShowHouseA();
                }
                if (_hasAnimator)
                {
                    _animator.SetFloat(_animIDSpeed, 0f);
                    _animator.SetFloat(_animIDMotionSpeed, 0f);
                }
                return;
            }

            Vector3 direction = toTarget.normalized;
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 10f);

            Vector3 move = direction * (MoveSpeed * Time.deltaTime)
                         + Vector3.up * _verticalVelocity * Time.deltaTime;
            _controller.Move(move);

            if (_hasAnimator)
            {
                _animator.SetFloat(_animIDSpeed, MoveSpeed);
                _animator.SetFloat(_animIDMotionSpeed, 1f);
            }
        }

        private void ShowHouseA()
        {
            if (!EnableHouseBuild) return;
            if (_houseShown) return;
            if (_treesDestroyed < HouseBuildCost)
            {
                Debug.LogWarning("[ThirdPersonController] Pas assez de branches pour construire House A.");
                return;
            }

            // Si la reference pointe vers un prefab (hors scene), on l'instancie sur la cible maison.
            if (HouseAToShow != null && !HouseAToShow.scene.IsValid())
            {
                ResolveHomeTarget();
                Vector3 spawnPos = _homeTarget != null ? _homeTarget.position : transform.position;
                Quaternion spawnRot = HouseAToShow.transform.rotation;
                GameObject prefabRef = HouseAToShow;
                HouseAToShow = Instantiate(prefabRef, spawnPos, spawnRot);
                HouseAToShow.name = prefabRef.name;
            }

            ResolveHouseAReference();
            if (HouseAToShow == null)
            {
                Debug.LogWarning($"[ThirdPersonController] Objet '{HouseAName}' introuvable pour affichage.");
                return;
            }

            HouseAToShow.SetActive(true);
            if (HomeMarkerToHide == null && _homeTarget != null)
            {
                HomeMarkerToHide = _homeTarget.gameObject;
            }
            if (HomeMarkerToHide != null)
            {
                HomeMarkerToHide.SetActive(false);
            }
            _treesDestroyed = Mathf.Max(0, _treesDestroyed - HouseBuildCost);
            _houseShown = true;
            _isGoingHome = false;
            _isReturningToStart = true;
            Debug.Log("[ThirdPersonController] House A affichée.");
        }

        private void MoveBackToStartPoint()
        {
            Vector3 toStart = _startPosition - transform.position;
            toStart.y = 0f;
            float distance = toStart.magnitude;

            if (distance <= HomeStoppingDistance)
            {
                _isReturningToStart = false;
                _verticalVelocity = -2f;
                transform.rotation = _startRotation;
                if (_hasAnimator)
                {
                    _animator.SetFloat(_animIDSpeed, 0f);
                    _animator.SetFloat(_animIDMotionSpeed, 0f);
                }
                Debug.Log("[ThirdPersonController] Retour au point de depart termine.");
                return;
            }

            Vector3 direction = toStart.normalized;
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, Time.deltaTime * 10f);

            Vector3 move = direction * (MoveSpeed * Time.deltaTime)
                         + Vector3.up * _verticalVelocity * Time.deltaTime;
            _controller.Move(move);

            if (_hasAnimator)
            {
                _animator.SetFloat(_animIDSpeed, MoveSpeed);
                _animator.SetFloat(_animIDMotionSpeed, 1f);
            }
        }

        private void ResolveHouseAReference()
        {
            if (HouseAToShow != null && HouseAToShow.scene.IsValid()) return;

            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindChildRecursiveByName(roots[i].transform, HouseAName);
                if (found != null)
                {
                    HouseAToShow = found.gameObject;
                    return;
                }
            }

            // Fallback: retrouve aussi les objets inactifs de la scene.
            Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                if (t.name != HouseAName) continue;
                if (!t.gameObject.scene.IsValid()) continue;
                HouseAToShow = t.gameObject;
                return;
            }
        }

        private void CheckHouseBuildTrigger()
        {
            if (_houseShown) return;
            if (_treesDestroyed < HouseBuildCost) return;
            ResolveHomeTarget();

            if (_homeTarget == null) return;

            Vector3 toHome = _homeTarget.position - transform.position;
            toHome.y = 0f;
            if (toHome.magnitude <= HomeStoppingDistance)
            {
                _hasReachedHome = true;
                ShowHouseA();
            }
        }

        private void CheckCampFireBuildTrigger()
        {
            if (_campFireShown) return;

            if (_fireTarget == null)
            {
                GameObject fireTargetObject = GameObject.Find(FireTargetName);
                if (fireTargetObject != null)
                {
                    _fireTarget = fireTargetObject.transform;
                    if (FireMarkerToHide == null)
                    {
                        FireMarkerToHide = fireTargetObject;
                    }
                }
            }

            if (_fireTarget == null) return;

            Vector3 toTarget = _fireTarget.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude <= FireBuildDistance)
            {
                ShowCampFire();
            }
        }

        private void ShowCampFire()
        {
            if (!EnableCampFireBuild) return;
            if (_campFireShown) return;
            // Priorite maison: ne pas depenser le bois requis pour House A tant qu'elle n'est pas construite.
            if (EnableHouseBuild && !_houseShown)
            {
                int reservedForHouse = Mathf.Max(0, HouseBuildCost);
                if (_treesDestroyed - CampFireBuildCost < reservedForHouse)
                {
                    return;
                }
            }
            if (_treesDestroyed < CampFireBuildCost)
            {
                Debug.LogWarning("[ThirdPersonController] Pas assez de branches pour construire CampFire.");
                return;
            }
            if (_rocksDestroyed < CampFireRockCost)
            {
                Debug.LogWarning("[ThirdPersonController] Pas assez de rochers pour construire CampFire.");
                return;
            }
            ResolveCampFireReference();
            if (CampFireToShow == null)
            {
                Debug.LogWarning($"[ThirdPersonController] Objet '{CampFireName}' introuvable pour affichage.");
                return;
            }

            CampFireToShow.SetActive(true);
            if (FireMarkerToHide == null && _fireTarget != null)
            {
                FireMarkerToHide = _fireTarget.gameObject;
            }
            if (FireMarkerToHide != null)
            {
                FireMarkerToHide.SetActive(false);
            }
            _treesDestroyed = Mathf.Max(0, _treesDestroyed - CampFireBuildCost);
            _rocksDestroyed = Mathf.Max(0, _rocksDestroyed - CampFireRockCost);
            _campFireShown = true;
            Debug.Log("[ThirdPersonController] CampFire affiché.");
        }

        private void CheckWellBuildTrigger()
        {
            if (_wellShown) return;
            if (_treesDestroyed < WellWoodCost) return;
            if (_rocksDestroyed < WellBuildCost) return;

            if (_wellTarget == null)
            {
                GameObject wellTargetObject = GameObject.Find(WellTargetName);
                if (wellTargetObject != null)
                {
                    _wellTarget = wellTargetObject.transform;
                    if (WellMarkerToHide == null)
                    {
                        WellMarkerToHide = wellTargetObject;
                    }
                }
            }

            if (_wellTarget == null) return;

            Vector3 toTarget = _wellTarget.position - transform.position;
            toTarget.y = 0f;
            if (toTarget.magnitude <= WellBuildDistance)
            {
                ShowWell();
            }
        }

        private void ShowWell()
        {
            if (!EnableWellBuild) return;
            if (_wellShown) return;
            if (_treesDestroyed < WellWoodCost)
            {
                Debug.LogWarning("[ThirdPersonController] Pas assez de branches pour construire le puits.");
                return;
            }
            if (_rocksDestroyed < WellBuildCost)
            {
                Debug.LogWarning("[ThirdPersonController] Pas assez de rocks pour construire le puits.");
                return;
            }

            // Si la reference pointe vers un prefab (hors scene), on l'instancie sur la cible puits.
            if (WellToShow != null && !WellToShow.scene.IsValid())
            {
                if (_wellTarget == null)
                {
                    GameObject wellTargetObject = GameObject.Find(WellTargetName);
                    if (wellTargetObject != null)
                    {
                        _wellTarget = wellTargetObject.transform;
                    }
                }

                Vector3 spawnPos = _wellTarget != null ? _wellTarget.position : transform.position;
                Quaternion spawnRot = WellToShow.transform.rotation;
                GameObject prefabRef = WellToShow;
                WellToShow = Instantiate(prefabRef, spawnPos, spawnRot);
                WellToShow.name = prefabRef.name;
            }

            ResolveWellReference();
            if (WellToShow == null)
            {
                Debug.LogWarning($"[ThirdPersonController] Objet '{WellName}' introuvable pour affichage.");
                return;
            }

            WellToShow.SetActive(true);
            if (WellMarkerToHide == null && _wellTarget != null)
            {
                WellMarkerToHide = _wellTarget.gameObject;
            }
            if (WellMarkerToHide != null)
            {
                WellMarkerToHide.SetActive(false);
            }
            _treesDestroyed = Mathf.Max(0, _treesDestroyed - WellWoodCost);
            _rocksDestroyed = Mathf.Max(0, _rocksDestroyed - WellBuildCost);
            _wellShown = true;
            Debug.Log("[ThirdPersonController] Puits affiché.");
        }

        private void ResolveWellReference()
        {
            if (WellToShow != null && WellToShow.scene.IsValid()) return;

            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindChildRecursiveByName(roots[i].transform, WellName);
                if (found != null)
                {
                    WellToShow = found.gameObject;
                    return;
                }
            }

            // Fallback: retrouve aussi les objets inactifs de la scene.
            Transform[] allTransforms = Resources.FindObjectsOfTypeAll<Transform>();
            for (int i = 0; i < allTransforms.Length; i++)
            {
                Transform t = allTransforms[i];
                if (t == null) continue;
                if (t.name != WellName) continue;
                if (!t.gameObject.scene.IsValid()) continue;
                WellToShow = t.gameObject;
                return;
            }
        }

        private void ResolveCampFireReference()
        {
            if (CampFireToShow != null) return;

            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindChildRecursiveByName(roots[i].transform, CampFireName);
                if (found != null)
                {
                    CampFireToShow = found.gameObject;
                    return;
                }
            }
        }

        private void ResolveHomeTarget()
        {
            if (HomeTargetTransform != null)
            {
                _homeTarget = HomeTargetTransform;
                if (HomeMarkerToHide == null)
                {
                    HomeMarkerToHide = HomeTargetTransform.gameObject;
                }
                return;
            }

            if (_homeTarget != null) return;

            GameObject homeTargetObject = GameObject.Find(HomeTargetName);
            if (homeTargetObject != null)
            {
                _homeTarget = homeTargetObject.transform;
                if (HomeMarkerToHide == null)
                {
                    HomeMarkerToHide = homeTargetObject;
                }
            }
        }

        private bool IsHomeTargetReachable()
        {
            if (_homeTarget == null) return false;
            if (float.IsNaN(_homeTarget.position.x) || float.IsNaN(_homeTarget.position.y) || float.IsNaN(_homeTarget.position.z)) return false;
            if (float.IsInfinity(_homeTarget.position.x) || float.IsInfinity(_homeTarget.position.y) || float.IsInfinity(_homeTarget.position.z)) return false;

            Vector3 from = transform.position;
            Vector3 to = _homeTarget.position;
            from.y = 0f;
            to.y = 0f;
            return Vector3.Distance(from, to) <= Mathf.Max(10f, MaxAllowedHomeTargetDistance);
        }

        private bool TrySnapToTargetXZ(Vector3 targetPosition)
        {
            Vector3 current = transform.position;
            Vector3 a = current;
            Vector3 b = targetPosition;
            a.y = 0f;
            b.y = 0f;
            float distance = Vector3.Distance(a, b);
            float safeMaxSnap = Mathf.Max(2f, Mathf.Min(MaxSnapDistance, 12f));
            if (distance > safeMaxSnap)
            {
                Debug.LogWarning($"[ThirdPersonController] Snap refuse pour '{name}' (distance {distance:F1} > limite {safeMaxSnap:F1}).");
                return false;
            }

            Vector3 snapped = current;
            snapped.x = targetPosition.x;
            snapped.z = targetPosition.z;
            transform.position = snapped;
            return true;
        }

        private Transform FindChildRecursiveByName(Transform root, string targetName)
        {
            if (root.name == targetName) return root;

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindChildRecursiveByName(root.GetChild(i), targetName);
                if (found != null) return found;
            }

            return null;
        }

        private static float ClampAngle(float lfAngle, float lfMin, float lfMax)
        {
            if (lfAngle < -360f) lfAngle += 360f;
            if (lfAngle > 360f) lfAngle -= 360f;
            return Mathf.Clamp(lfAngle, lfMin, lfMax);
        }

        private void OnDrawGizmosSelected()
        {
            Color transparentGreen = new Color(0.0f, 1.0f, 0.0f, 0.35f);
            Color transparentRed = new Color(1.0f, 0.0f, 0.0f, 0.35f);

            if (Grounded) Gizmos.color = transparentGreen;
            else Gizmos.color = transparentRed;

            // when selected, draw a gizmo in the position of, and matching radius of, the grounded collider
            Gizmos.DrawSphere(
                new Vector3(transform.position.x, transform.position.y - GroundedOffset, transform.position.z),
                GroundedRadius);
        }

        private void OnFootstep(AnimationEvent animationEvent)
        {
            if (animationEvent.animatorClipInfo.weight > 0.5f)
            {
                if (_controller == null)
                {
                    _controller = GetComponent<CharacterController>();
                    if (_controller == null) return;
                }

                if (FootstepAudioClips != null && FootstepAudioClips.Length > 0)
                {
                    var index = Random.Range(0, FootstepAudioClips.Length);
                    AudioClip clip = FootstepAudioClips[index];
                    if (clip != null)
                    {
                        AudioSource.PlayClipAtPoint(clip, transform.TransformPoint(_controller.center), FootstepAudioVolume);
                    }
                }
            }
        }

        private void OnLand(AnimationEvent animationEvent)
        {
            if (animationEvent.animatorClipInfo.weight > 0.5f)
            {
                if (_controller == null)
                {
                    _controller = GetComponent<CharacterController>();
                    if (_controller == null) return;
                }

                if (LandingAudioClip != null)
                {
                    AudioSource.PlayClipAtPoint(LandingAudioClip, transform.TransformPoint(_controller.center), FootstepAudioVolume);
                }
            }
        }
    }
}
