using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Barre de vie en World Space qui suit un WolfHealth ou CharacterHealth.
/// À mettre sur un Canvas enfant de la capsule ennemie.
/// </summary>
public class EnemyHealthBarUI : MonoBehaviour
{
    [Header("Références")]
    public WolfHealth wolfTarget;
    public CharacterHealth target;
    public Slider slider;
    public Image fillImage;

    [Header("Couleurs")]
    public Color colorFull = Color.green;
    public Color colorLow = Color.red;
    [Range(0f, 1f)] public float lowThreshold = 0.3f;

    [Header("Position")]
    public Vector3 offset = new Vector3(0f, 2.2f, 0f);
    public bool faceCamera = true;

    private Camera _cam;
    private Transform _targetTransform;

    private void Start()
    {
        _cam = Camera.main;

        if (wolfTarget == null)
            wolfTarget = GetComponentInParent<WolfHealth>();
        if (target == null)
            target = GetComponentInParent<CharacterHealth>();

        if (wolfTarget != null)
            _targetTransform = wolfTarget.transform;
        else if (target != null)
            _targetTransform = target.transform;

        if (slider != null)
        {
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.interactable = false;
        }
    }

    private void LateUpdate()
    {
        if (target == null) return;

        // Suit la cible
        if (_targetTransform != null)
            transform.position = _targetTransform.position + offset;

        // Regarde la caméra
        if (faceCamera && _cam != null)
            transform.rotation = Quaternion.LookRotation(transform.position - _cam.transform.position);

        // Met à jour le slider
        if (slider != null)
        {
            float current = wolfTarget != null ? wolfTarget.currentHealth : (target != null ? target.currentHealth : 0f);
            float max = wolfTarget != null ? wolfTarget.maxHealth : (target != null ? target.maxHealth : 1f);
            bool isDead = wolfTarget != null ? wolfTarget.IsDead : (target != null ? target.IsDead : true);

            float ratio = Mathf.Clamp01(current / max);
            slider.value = ratio;

            if (fillImage != null)
                fillImage.color = ratio <= lowThreshold ? colorLow : colorFull;

            gameObject.SetActive(!isDead);
        }
    }
}
