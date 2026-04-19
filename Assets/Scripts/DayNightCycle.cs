using System.Collections;
using UnityEngine;

public class DayNightCycle : MonoBehaviour
{
    public static DayNightCycle Instance { get; private set; }

    [Header("Lumière du jour")]
    [Tooltip("La lumière directionnelle (soleil) dans la scène.")]
    public Light sunLight;

    [Header("Transition")]
    [Tooltip("Durée de la transition jour → nuit en secondes.")]
    public float transitionDuration = 5f;
    [Tooltip("Intensité de la lumière en pleine nuit.")]
    public float nightLightIntensity = 0.05f;
    [Tooltip("Couleur de la lumière de nuit (bleu lunaire).")]
    public Color nightLightColor = new Color(0.2f, 0.25f, 0.45f);
    [Tooltip("Couleur ambiante de nuit.")]
    public Color nightAmbientColor = new Color(0.05f, 0.05f, 0.1f);

    [Header("Fog nocturne (optionnel)")]
    public bool enableNightFog = true;
    public Color nightFogColor = new Color(0.02f, 0.02f, 0.06f);
    public float nightFogDensity = 0.04f;

    private float _dayLightIntensity;
    private Color _dayLightColor;
    private Color _dayAmbientColor;
    private bool _dayFogEnabled;
    private Color _dayFogColor;
    private float _dayFogDensity;

    private bool _isNight = false;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Start()
    {
        // Sauvegarde les valeurs de jour actuelles
        if (sunLight != null)
        {
            _dayLightIntensity = sunLight.intensity;
            _dayLightColor = sunLight.color;
        }
        _dayAmbientColor = RenderSettings.ambientLight;
        _dayFogEnabled = RenderSettings.fog;
        _dayFogColor = RenderSettings.fogColor;
        _dayFogDensity = RenderSettings.fogDensity;
    }

    /// <summary>
    /// Déclenche la transition vers la nuit. Appelé par AutoTreeChopper.
    /// </summary>
    public void TriggerNight()
    {
        if (_isNight) return;
        _isNight = true;
        StartCoroutine(TransitionToNight());
    }

    private IEnumerator TransitionToNight()
    {
        float elapsed = 0f;

        if (enableNightFog)
            RenderSettings.fog = true;

        while (elapsed < transitionDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / transitionDuration);

            if (sunLight != null)
            {
                sunLight.intensity = Mathf.Lerp(_dayLightIntensity, nightLightIntensity, t);
                sunLight.color = Color.Lerp(_dayLightColor, nightLightColor, t);
            }

            RenderSettings.ambientLight = Color.Lerp(_dayAmbientColor, nightAmbientColor, t);

            if (enableNightFog)
            {
                RenderSettings.fogColor = Color.Lerp(_dayFogColor, nightFogColor, t);
                RenderSettings.fogDensity = Mathf.Lerp(_dayFogDensity, nightFogDensity, t);
            }

            yield return null;
        }

        // Valeurs finales exactes
        if (sunLight != null)
        {
            sunLight.intensity = nightLightIntensity;
            sunLight.color = nightLightColor;
        }
        RenderSettings.ambientLight = nightAmbientColor;

        if (enableNightFog)
        {
            RenderSettings.fogColor = nightFogColor;
            RenderSettings.fogDensity = nightFogDensity;
        }

        // Nuit installée → spawn les loups puis prévient le compagnon
        if (WolfSpawner.Instance != null)
        {
            WolfSpawner.Instance.SpawnWolves();
            if (CompanionNPC.Instance != null)
                CompanionNPC.Instance.OnWolvesSpawned();
        }
    }
}
