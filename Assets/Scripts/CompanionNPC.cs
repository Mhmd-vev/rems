using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Le compagnon PNJ : s'approche du joueur quand les loups spawnent,
/// pose une question, attend la réponse, puis déclenche le combat collaboratif.
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(CharacterHealth))]
public class CompanionNPC : MonoBehaviour
{
    public static CompanionNPC Instance { get; private set; }

    [Header("Cible à rejoindre")]
    [Tooltip("Le personnage joueur IA à rejoindre pour poser la question.")]
    public Transform playerTransform;
    [Tooltip("Distance à laquelle le compagnon s'arrête pour parler.")]
    public float talkDistance = 3f;

    [Header("Mouvement")]
    public float moveSpeed = 4f;
    public float rotationSpeed = 10f;
    public float gravity = -20f;

    [Header("UI Dialogue")]
    [Tooltip("Le Canvas avec le panneau de dialogue.")]
    public GameObject dialoguePanel;
    [Tooltip("Texte de la question.")]
    public TextMeshProUGUI questionText;
    [Tooltip("Bouton OUI.")]
    public Button buttonOui;
    [Tooltip("Bouton NON.")]
    public Button buttonNon;

    [Header("UI Game Over")]
    [Tooltip("Panel Game Over affiché si le joueur refuse l'aide.")]
    public GameObject gameOverPanel;

    private enum CompanionState { Waiting, Approaching, Talking, Fighting, Idle }
    private CompanionState _state = CompanionState.Waiting;

    private CharacterController _controller;
    private float _verticalVelocity = 0f;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    // IDs animator (mêmes paramètres que ThirdPersonController)
    private static readonly int AnimSpeed       = Animator.StringToHash("Speed");
    private static readonly int AnimMotionSpeed = Animator.StringToHash("MotionSpeed");
    private static readonly int AnimGrounded    = Animator.StringToHash("Grounded");

    private Animator _animator;

    private void Start()
    {
        _controller = GetComponent<CharacterController>();

        // Désactive ThirdPersonController s'il est présent (copie du joueur)
        var tpc = GetComponent<StarterAssets.ThirdPersonController>();
        if (tpc != null) tpc.enabled = false;

        // Récupère l'Animator et désactive le Root Motion
        _animator = GetComponent<Animator>();
        if (_animator == null) _animator = GetComponentInChildren<Animator>();
        if (_animator != null) _animator.applyRootMotion = false;

        if (dialoguePanel != null) dialoguePanel.SetActive(false);
        if (buttonOui != null) buttonOui.onClick.AddListener(OnOui);
        if (buttonNon != null) buttonNon.onClick.AddListener(OnNon);
    }

    private void Update()
    {
        if (_state == CompanionState.Approaching)
            HandleApproach();
    }

    /// <summary>
    /// Déclenché par WolfSpawner (via DayNightCycle) quand les loups apparaissent.
    /// </summary>
    public void OnWolvesSpawned()
    {
        if (_state != CompanionState.Waiting) return;
        _state = CompanionState.Approaching;
        Debug.Log("[Companion] Les loups sont là — je me rapproche du joueur.");
    }

    // Détection de blocage
    private Vector3 _lastPos;
    private float _stuckTimer = 0f;
    private float _stuckCheckInterval = 0.8f;
    private float _stuckCheckTimer = 0f;
    private float _avoidAngle = 0f;
    private float _avoidTimer = 0f;

    private void HandleApproach()
    {
        if (playerTransform == null) return;

        Vector3 dir = playerTransform.position - transform.position;
        dir.y = 0f;
        float dist = dir.magnitude;

        if (dist <= talkDistance)
        {
            transform.rotation = Quaternion.LookRotation(dir.normalized);
            SetAnim(0f);
            StartDialogue();
            return;
        }

        dir.Normalize();

        // Détection de blocage par fenêtre de 0.8s
        _stuckCheckTimer += Time.deltaTime;
        if (_stuckCheckTimer >= _stuckCheckInterval)
        {
            float moved = Vector3.Distance(transform.position, _lastPos);
            if (moved < 0.3f)
            {
                _stuckTimer += _stuckCheckInterval;
                // Bloqué → tente un angle de contournement
                if (_stuckTimer >= 1.5f)
                {
                    _avoidAngle = (Random.value > 0.5f ? 1f : -1f) * 60f;
                    _avoidTimer = 1.2f;
                    _stuckTimer = 0f;
                }
            }
            else
            {
                _stuckTimer = 0f;
            }
            _lastPos = transform.position;
            _stuckCheckTimer = 0f;
        }

        // Applique le contournement si actif
        Vector3 moveDir = dir;
        if (_avoidTimer > 0f)
        {
            _avoidTimer -= Time.deltaTime;
            moveDir = Quaternion.Euler(0f, _avoidAngle, 0f) * dir;
        }

        transform.rotation = Quaternion.Slerp(transform.rotation,
            Quaternion.LookRotation(moveDir), rotationSpeed * Time.deltaTime);

        if (_controller.isGrounded)
            _verticalVelocity = -2f;
        else
            _verticalVelocity += gravity * Time.deltaTime;

        Vector3 move = moveDir * moveSpeed * Time.deltaTime;
        move.y = _verticalVelocity * Time.deltaTime;
        _controller.Move(move);

        SetAnim(moveSpeed);
    }

    private void SetAnim(float speed)
    {
        if (_animator == null) return;
        _animator.SetFloat(AnimSpeed, speed);
        _animator.SetFloat(AnimMotionSpeed, speed > 0f ? 1f : 0f);
        _animator.SetBool(AnimGrounded, _controller.isGrounded);
    }

    private void StartDialogue()
    {
        _state = CompanionState.Talking;
        if (dialoguePanel != null) dialoguePanel.SetActive(true);
        if (questionText != null)
            questionText.text = "Des loups arrivent !\nTu veux de l'aide pour les battre ?";

        // Déverrouille le curseur pour pouvoir cliquer sur les boutons
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Désactive PlayerInput sur tous les personnages pour qu'il ne capture plus les clics
        DisablePlayerInputs();

        Debug.Log("[Companion] Question posée au joueur.");
    }

    private void OnOui()
    {
        Debug.Log("[Companion] Joueur a dit OUI — on combat ensemble !");
        CloseDialogue();
        _state = CompanionState.Fighting;

        if (CollaborativeFightAI.Instance != null)
            CollaborativeFightAI.Instance.StartFight();
    }

    private void OnNon()
    {
        Debug.Log("[Companion] Joueur a dit NON — Game Over !");
        CloseDialogue();
        _state = CompanionState.Idle;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        // Arrête le temps du jeu
        Time.timeScale = 0f;
    }

    private void CloseDialogue()
    {
        if (dialoguePanel != null) dialoguePanel.SetActive(false);

        // Reverrouille le curseur
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void DisablePlayerInputs()
    {
        // Désactive tous les PlayerInput dans la scène pendant le dialogue
        var allInputs = FindObjectsByType<UnityEngine.InputSystem.PlayerInput>(FindObjectsSortMode.None);
        foreach (var pi in allInputs)
            pi.enabled = false;
    }
}
