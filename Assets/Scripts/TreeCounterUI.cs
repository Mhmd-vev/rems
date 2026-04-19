using UnityEngine;
using TMPro;
using StarterAssets;

public class TreeCounterUI : MonoBehaviour
{
    [Header("Controllers")]
    [Tooltip("Personnage principal (recommande). Si vide, recherche automatique par Tag Player.")]
    public ThirdPersonController controller;

    [Tooltip("Compat ancien setup (facultatif).")]
    public ThirdPersonController controllerA;
    [Tooltip("Compat ancien setup (facultatif).")]
    public ThirdPersonController controllerB;

    [Header("UI")]
    public TextMeshProUGUI counterText;
    [Tooltip("Texte du nombre de bois (pour UI avec icone bois).")]
    public TextMeshProUGUI woodText;
    [Tooltip("Texte du nombre de rochers (pour UI avec icone rocher).")]
    public TextMeshProUGUI rockText;
    public string woodPrefix = "Bois : ";
    public string rockPrefix = "Rochers : ";
    public bool showOnTwoLines = true;
    [Tooltip("Affiche le total recolte (ne baisse jamais) au lieu du stock courant.")]
    public bool showLifetimeTotals = false;

    private ThirdPersonController _cachedAutoController;

    private void Awake()
    {
        if (controller == null)
        {
            TryResolveMainController();
        }
    }

    private void Update()
    {
        if (controller == null && controllerA == null && controllerB == null)
        {
            TryResolveMainController();
        }

        int wood = GetTotalWood();
        int rocks = GetTotalRocks();

        if (woodText != null)
        {
            woodText.text = wood.ToString();
        }
        if (rockText != null)
        {
            rockText.text = rocks.ToString();
        }

        // Si on utilise les deux textes separés, le champ combine devient optionnel.
        if (counterText == null) return;

        if (showOnTwoLines)
        {
            counterText.text = woodPrefix + wood + "\n" + rockPrefix + rocks;
        }
        else
        {
            counterText.text = woodPrefix + wood + " | " + rockPrefix + rocks;
        }
    }

    private void TryResolveMainController()
    {
        if (_cachedAutoController != null)
        {
            controller = _cachedAutoController;
            return;
        }

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player != null && player.TryGetComponent(out ThirdPersonController found))
        {
            _cachedAutoController = found;
            controller = found;
        }
    }

    private int GetTotalWood()
    {
        if (controller != null) return showLifetimeTotals ? controller.TotalTreesCollected : controller.TreesDestroyed;

        int a = controllerA != null ? (showLifetimeTotals ? controllerA.TotalTreesCollected : controllerA.TreesDestroyed) : 0;
        int b = controllerB != null ? (showLifetimeTotals ? controllerB.TotalTreesCollected : controllerB.TreesDestroyed) : 0;
        return a + b;
    }

    private int GetTotalRocks()
    {
        if (controller != null) return showLifetimeTotals ? controller.TotalRocksCollected : controller.RocksDestroyed;

        int a = controllerA != null ? (showLifetimeTotals ? controllerA.TotalRocksCollected : controllerA.RocksDestroyed) : 0;
        int b = controllerB != null ? (showLifetimeTotals ? controllerB.TotalRocksCollected : controllerB.RocksDestroyed) : 0;
        return a + b;
    }
}
