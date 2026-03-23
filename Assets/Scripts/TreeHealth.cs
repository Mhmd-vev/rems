using UnityEngine;
using StarterAssets;

public class TreeHealth : MonoBehaviour
{
    [Tooltip("Points de vie de l'arbre")]
    public int maxHP = 2;
    
    [Tooltip("Temps avant réapparition de l'arbre (secondes)")]
    public float respawnDelay = 5f;

    [Tooltip("Délai avant disparition après le dernier coup (secondes)")]
    public float destroyVisualDelay = 0.1f;

    [Tooltip("Distance à laquelle l'arbre s'illumine")]
    public float highlightRange = 2.0f;

    [Tooltip("Couleur de surbrillance quand le joueur est proche")]
    public Color highlightColor = Color.yellow;

    private int _currentHP;
    private Transform _player;
    private Renderer[] _renderers;
    private Collider[] _colliders;
    private Color[] _originalColors;
    private bool _isHighlighted;
    private bool _isDestroyed;
    
    public bool IsAvailable => !_isDestroyed;

    private void Start()
    {
        _currentHP = maxHP;
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
        {
            _player = playerObject.transform;
        }

        // Sauvegarder les renderers et leurs couleurs d'origine
        _renderers = GetComponentsInChildren<Renderer>();
        _originalColors = new Color[_renderers.Length];
        for (int i = 0; i < _renderers.Length; i++)
        {
            _originalColors[i] = _renderers[i].material.color;
        }
        
        _colliders = GetComponentsInChildren<Collider>();
    }

    private void Update()
    {
        if (_isDestroyed) return;
        if (_player == null)
        {
            GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
            if (playerObject != null)
            {
                _player = playerObject.transform;
            }
            if (_player == null) return;
        }

        float distance = Vector3.Distance(transform.position, _player.position);

        if (distance <= highlightRange && !_isHighlighted)
        {
            SetHighlight(true);
        }
        else if (distance > highlightRange && _isHighlighted)
        {
            SetHighlight(false);
        }
    }

    private void SetHighlight(bool on)
    {
        _isHighlighted = on;
        for (int i = 0; i < _renderers.Length; i++)
        {
            if (on)
            {
                _renderers[i].material.color = highlightColor;
            }
            else
            {
                _renderers[i].material.color = _originalColors[i];
            }
        }
    }

    public bool TakeDamage(int damage)
    {
        return TakeDamage(damage, null);
    }

    public bool TakeDamage(int damage, GameObject damageSource)
    {
        if (_isDestroyed) return false;

        _currentHP -= damage;

        if (_currentHP <= 0)
        {
            DestroyTree(damageSource);
            return true;
        }

        return false;
    }

    private void DestroyTree(GameObject destroyedBy)
    {
        _isDestroyed = true;
        _isHighlighted = false;

        if (destroyedBy != null &&
            destroyedBy.TryGetComponent<ThirdPersonController>(out ThirdPersonController controller))
        {
            controller.OnTreeDestroyedByPlayer();
        }

        Invoke(nameof(HideTree), destroyVisualDelay);
        Invoke(nameof(RespawnTree), destroyVisualDelay + respawnDelay);
    }

    private void HideTree()
    {
        SetTreeVisualState(false);
    }

    private void RespawnTree()
    {
        _currentHP = maxHP;
        _isDestroyed = false;
        SetTreeVisualState(true);
        SetHighlight(false);
    }

    private void SetTreeVisualState(bool visible)
    {
        for (int i = 0; i < _renderers.Length; i++)
        {
            _renderers[i].enabled = visible;
        }

        for (int i = 0; i < _colliders.Length; i++)
        {
            _colliders[i].enabled = visible;
        }
    }
}
