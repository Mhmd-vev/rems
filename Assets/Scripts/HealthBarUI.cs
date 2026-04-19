using UnityEngine;
using UnityEngine.UI;
using StarterAssets;

public class HealthBarUI : MonoBehaviour
{
    [Header("Références")]
    public ThirdPersonController character;
    public Slider slider;

    [Header("Config")]
    [Tooltip("Valeur max de faim/vie affichée (doit correspondre à la valeur max dans ThirdPersonController)")]
    public float maxValue = 100f;
    [Tooltip("Le canvas regarde toujours la caméra (utile en World Space)")]
    public bool faceCamera = true;

    private Camera _cam;

    private void Start()
    {
        _cam = Camera.main;

        if (slider != null)
        {
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.interactable = false;
        }

        // Auto-trouve le ThirdPersonController sur le parent si non assigné
        if (character == null)
            character = GetComponentInParent<ThirdPersonController>();
    }

    private void LateUpdate()
    {
        if (character != null && slider != null)
            slider.value = Mathf.Clamp01(character.CurrentHunger / maxValue);

        if (faceCamera && _cam != null)
            transform.rotation = Quaternion.LookRotation(transform.position - _cam.transform.position);
    }
}
