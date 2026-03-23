using UnityEngine;
using StarterAssets;

public class RockHealth : MonoBehaviour
{
    [Tooltip("Nombre de coups necessaires pour casser le rocher")]
    public int hitsToBreak = 5;

    [Tooltip("Temps avant reapparition du rocher (secondes)")]
    public float respawnDelay = 5f;

    [Tooltip("Delai avant disparition apres le dernier coup (secondes)")]
    public float destroyVisualDelay = 0.1f;

    [Tooltip("Distance a laquelle le rocher s'illumine")]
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

    private void Start()
    {
        if (hitsToBreak < 1) hitsToBreak = 5;
        _currentHP = hitsToBreak;
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
        {
            _player = playerObject.transform;
        }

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

        // Un appui = un coup, pour garantir 5 coups pour casser.
        _currentHP -= 1;
        if (_currentHP <= 0)
        {
            DestroyRock(damageSource);
            return true;
        }

        return false;
    }

    private void DestroyRock(GameObject destroyedBy)
    {
        _isDestroyed = true;
        _isHighlighted = false;

        if (destroyedBy != null &&
            destroyedBy.TryGetComponent<ThirdPersonController>(out ThirdPersonController controller))
        {
            controller.OnRockDestroyedByPlayer();
        }

        Invoke(nameof(HideRock), destroyVisualDelay);
        Invoke(nameof(RespawnRock), destroyVisualDelay + respawnDelay);
    }

    private void HideRock()
    {
        SetRockVisualState(false);
    }

    private void RespawnRock()
    {
        _currentHP = hitsToBreak;
        _isDestroyed = false;
        SetRockVisualState(true);
        SetHighlight(false);
    }

    private void SetRockVisualState(bool visible)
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
