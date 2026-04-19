using UnityEngine;
using StarterAssets;

public class FishSwim : MonoBehaviour
{
    [Header("Back And Forth")]
    public float distance = 1.2f;
    public float speed = 1.2f;
    public bool useLocalRightAxis = true;
    public bool lockYToStart = true;

    [Header("Safety")]
    public bool disableAnimatorRootMotion = true;

    [Header("Interaction")]
    public float respawnDelay = 15f;
    
    private Vector3 _startPos;
    private Vector3 _axis;
    private float _phase;
    private Vector3 _prevPos;
    
    private bool _isCaught;
    public bool IsAvailable => !_isCaught;
    
    private Collider[] _colliders;
    private Renderer[] _renderers;

    private void Start()
    {
        _startPos = transform.position;
        _prevPos = _startPos;
        _phase = Random.Range(0f, Mathf.PI * 2f);
        _axis = useLocalRightAxis ? transform.right : transform.forward;
        _axis.y = 0f;
        if (_axis.sqrMagnitude < 0.0001f) _axis = Vector3.right;
        _axis.Normalize();

        if (disableAnimatorRootMotion)
        {
            Animator animator = GetComponent<Animator>();
            if (animator != null)
            {
                animator.applyRootMotion = false;
            }
        }
        
        _colliders = GetComponentsInChildren<Collider>();
        _renderers = GetComponentsInChildren<Renderer>();
    }

    private void Update()
    {
        if (_isCaught) return;
        
        float wave = Mathf.Sin(Time.time * speed + _phase);
        Vector3 targetPos = _startPos + _axis * (wave * Mathf.Max(0.05f, distance));
        if (lockYToStart) targetPos.y = _startPos.y;
        transform.position = targetPos;

        Vector3 delta = transform.position - _prevPos;
        delta.y = 0f;
        if (delta.sqrMagnitude > 0.00001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(delta.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, 8f * Time.deltaTime);
        }

        _prevPos = transform.position;
    }
    
    public bool Catch(GameObject catcher)
    {
        if (_isCaught) return false;

        _isCaught = true;

        if (catcher != null && catcher.TryGetComponent<ThirdPersonController>(out ThirdPersonController controller))
        {
            controller.OnFishCaught();
        }

        SetVisuals(false);
        Invoke(nameof(Respawn), respawnDelay);

        return true;
    }

    // Capture le poisson mais garde le modèle visible pour le porter jusqu'au feu.
    // La faim N'EST PAS restaurée ici — elle l'est uniquement quand le joueur mange (EatFish).
    public GameObject CatchForCarry(GameObject catcher)
    {
        if (_isCaught) return null;

        _isCaught = true;

        // Désactive les colliders pour ne plus interagir avec la scène
        if (_colliders != null)
            for (int i = 0; i < _colliders.Length; i++)
                if (_colliders[i] != null) _colliders[i].enabled = false;

        // Les renderers restent actifs — le poisson reste visible pendant le transport
        Invoke(nameof(Respawn), respawnDelay);

        return gameObject;
    }

    // Appelé quand le personnage mange le poisson (après cuisson). Restaure la faim.
    public void EatFish(GameObject eater)
    {
        if (eater != null && eater.TryGetComponent<ThirdPersonController>(out ThirdPersonController controller))
            controller.OnFishCaught();
    }

    // Pose le poisson sur le feu et le cache après cuisson.
    public void CookAtFire()
    {
        CancelInvoke(nameof(Respawn));
        transform.SetParent(null);
        SetVisuals(false);
        Invoke(nameof(Respawn), respawnDelay);
    }
    
    private void Respawn()
    {
        _isCaught = false;
        SetVisuals(true);
    }
    
    private void SetVisuals(bool visible)
    {
        if (_renderers != null)
            for (int i = 0; i < _renderers.Length; i++)
                if (_renderers[i] != null) _renderers[i].enabled = visible;
                
        if (_colliders != null)
            for (int i = 0; i < _colliders.Length; i++)
                if (_colliders[i] != null) _colliders[i].enabled = visible;
    }
}
