using UnityEngine;
using System.Collections.Generic;

public class WolfSpawner : MonoBehaviour
{
    public static WolfSpawner Instance { get; private set; }

    [Header("Prefab")]
    [Tooltip("Le prefab du loup (capsule + WolfAI + WolfHealth).")]
    public GameObject wolfPrefab;

    [Header("Spawn")]
    [Tooltip("Nombre de loups à faire apparaître.")]
    public int wolfCount = 2;
    [Tooltip("Points de spawn des loups (GameObjects vides placés dans la scène).")]
    public Transform[] spawnPoints;
    [Tooltip("Si aucun spawnPoint : rayon autour du spawner.")]
    public float spawnRadius = 15f;

    private List<GameObject> _spawnedWolves = new List<GameObject>();
    public List<GameObject> SpawnedWolves => _spawnedWolves;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    /// <summary>
    /// Appelé par DayNightCycle quand la nuit commence.
    /// </summary>
    public void SpawnWolves()
    {
        if (wolfPrefab == null)
        {
            Debug.LogError("[WolfSpawner] wolfPrefab non assigné !");
            return;
        }

        _spawnedWolves.Clear();

        for (int i = 0; i < wolfCount; i++)
        {
            Vector3 spawnPos = GetSpawnPosition(i);
            GameObject wolf = Instantiate(wolfPrefab, spawnPos, Quaternion.identity);
            wolf.name = $"Wolf_{i + 1}";
            _spawnedWolves.Add(wolf);
            Debug.Log($"[WolfSpawner] Loup {i + 1} spawné à {spawnPos}");
        }
    }

    public bool AllWolvesDead()
    {
        foreach (var wolf in _spawnedWolves)
        {
            if (wolf == null) continue;
            var health = wolf.GetComponent<WolfHealth>();
            if (health != null && !health.IsDead) return false;
        }
        return true;
    }

    private Vector3 GetSpawnPosition(int index)
    {
        if (spawnPoints != null && index < spawnPoints.Length && spawnPoints[index] != null)
            return spawnPoints[index].position;

        // Spawn aléatoire en cercle autour du spawner
        float angle = (360f / wolfCount) * index;
        float rad = angle * Mathf.Deg2Rad;
        Vector3 offset = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad)) * spawnRadius;
        return transform.position + offset;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, spawnRadius);
    }
}
