using UnityEngine;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using StarterAssets;

/// <summary>
/// Cerveau collaboratif : connaît les loups et les combattants,
/// applique la règle 2 agents par loup, réassigne quand un loup meurt.
/// </summary>
public class CollaborativeFightAI : MonoBehaviour
{
    public static CollaborativeFightAI Instance { get; private set; }

    [Header("Règle d'assignation")]
    [Tooltip("Nombre d'agents envoyés sur chaque loup.")]
    public int fightersPerWolf = 2;

    [Header("Combattants")]
    [Tooltip("Tous les personnages qui combattent (joueur IA + compagnon).")]
    public FighterAI[] fighters;

    [Header("Après victoire")]
    [Tooltip("La maison vers laquelle les personnages marchent après victoire.")]
    public Transform houseTarget;
    [Tooltip("Distance à laquelle les personnages s'arrêtent devant la maison.")]
    public float houseStopDistance = 2f;

    [Header("UI Victoire")]
    [Tooltip("Panel à afficher à la victoire (GameOverPanel).")]
    public GameObject victoryPanel;
    [Tooltip("Texte du message de victoire.")]
    public TMP_Text victoryText;
    [Tooltip("Message affiché à la victoire.")]
    public string victoryMessage = "VICTOIRE !\nLes loups ont été repoussés !";

    private List<WolfHealth> _activeWolves = new List<WolfHealth>();
    private bool _fightStarted = false;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    /// <summary>
    /// Démarre le combat collaboratif. Appelé par CompanionNPC.OnOui().
    /// </summary>
    public void StartFight()
    {
        if (_fightStarted) return;
        _fightStarted = true;

        if (WolfSpawner.Instance == null)
        {
            Debug.LogError("[CollaborativeFightAI] WolfSpawner introuvable !");
            return;
        }

        _activeWolves.Clear();
        foreach (var wolfGO in WolfSpawner.Instance.SpawnedWolves)
        {
            if (wolfGO == null) continue;
            var health = wolfGO.GetComponent<WolfHealth>();
            if (health != null && !health.IsDead)
                _activeWolves.Add(health);
        }

        Debug.Log($"[CollaborativeFightAI] Combat démarré — {_activeWolves.Count} loup(s), {fighters.Length} combattant(s).");

        // Stoppe AutoTreeChopper ET ThirdPersonController sur tous les combattants
        foreach (var fighter in fighters)
        {
            if (fighter == null) continue;

            var chopper = fighter.GetComponent<AutoTreeChopper>();
            if (chopper != null) chopper.StopAutoChop();

            // Désactive ThirdPersonController pour que FighterAI contrôle seul le mouvement
            var tpc = fighter.GetComponent<ThirdPersonController>();
            if (tpc != null) tpc.enabled = false;

            // S'assure que le CharacterController est actif pour FighterAI
            var cc = fighter.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = true;
        }

        // Active les loups maintenant que le joueur a accepté
        foreach (var wolfGO in WolfSpawner.Instance.SpawnedWolves)
        {
            if (wolfGO == null) continue;
            var wolfAI = wolfGO.GetComponent<WolfAI>();
            if (wolfAI != null) wolfAI.EnableFight();
        }

        AssignTargets();
    }

    /// <summary>
    /// Appelé par un FighterAI quand sa cible est morte : réassigner.
    /// </summary>
    public void OnFighterNeedsTarget(FighterAI fighter)
    {
        _activeWolves.RemoveAll(w => w == null || w.IsDead);

        if (_activeWolves.Count == 0)
        {
            OnAllWolvesDead();
            return;
        }

        WolfHealth target = FindLeastCoveredWolf();
        if (target != null)
            fighter.AssignTarget(target);
    }

    private void AssignTargets()
    {
        if (fighters == null || fighters.Length == 0) return;

        int fighterIndex = 0;

        foreach (var wolf in _activeWolves)
        {
            if (wolf == null || wolf.IsDead) continue;

            for (int i = 0; i < fightersPerWolf; i++)
            {
                if (fighterIndex >= fighters.Length) break;
                fighters[fighterIndex].AssignTarget(wolf);
                fighterIndex++;
            }

            if (fighterIndex >= fighters.Length) break;
        }

        // Combattants restants → premier loup vivant
        while (fighterIndex < fighters.Length)
        {
            WolfHealth fallback = FindFirstLivingWolf();
            if (fallback != null)
                fighters[fighterIndex].AssignTarget(fallback);
            fighterIndex++;
        }

        LogAssignments();
    }

    private WolfHealth FindLeastCoveredWolf()
    {
        Dictionary<WolfHealth, int> coverage = new Dictionary<WolfHealth, int>();
        foreach (var wolf in _activeWolves)
            if (!wolf.IsDead) coverage[wolf] = 0;

        foreach (var fighter in fighters)
        {
            if (fighter.AssignedWolf != null && coverage.ContainsKey(fighter.AssignedWolf))
                coverage[fighter.AssignedWolf]++;
        }

        WolfHealth least = null;
        int min = int.MaxValue;
        foreach (var kv in coverage)
        {
            if (kv.Value < min) { min = kv.Value; least = kv.Key; }
        }
        return least;
    }

    private WolfHealth FindFirstLivingWolf()
    {
        foreach (var w in _activeWolves)
            if (w != null && !w.IsDead) return w;
        return null;
    }

    private void OnAllWolvesDead()
    {
        Debug.Log("[CollaborativeFightAI] Tous les loups sont morts — victoire !");

        foreach (var f in fighters)
            f.StopFighting();

        if (houseTarget != null)
        {
            Debug.Log("[CollaborativeFightAI] Les personnages rentrent à la maison.");
            foreach (var f in fighters)
                f.GoToHouse(houseTarget, houseStopDistance);
        }

        ShowVictoryMessage();
    }

    private void ShowVictoryMessage()
    {
        // Auto-trouve le panel si non assigné
        if (victoryPanel == null)
            victoryPanel = GameObject.Find("GameOverPanel");
        if (victoryText == null)
        {
            var t = GameObject.Find("TextGameOver");
            if (t != null) victoryText = t.GetComponent<TMP_Text>();
        }

        if (victoryText != null)
            victoryText.text = victoryMessage;

        if (victoryPanel != null)
            victoryPanel.SetActive(true);
    }

    private void LogAssignments()
    {
        foreach (var f in fighters)
            Debug.Log($"[CollaborativeFightAI] {f.gameObject.name} → {f.AssignedWolf?.gameObject.name ?? "aucun"}");
    }
}
