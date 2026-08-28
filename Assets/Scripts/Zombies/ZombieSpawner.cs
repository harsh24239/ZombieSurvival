using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ZombieSpawner : MonoBehaviour
{
    public static ZombieSpawner Instance { get; private set; }

    [Header("Zombie Prefabs (Realistic Humanoids)")]
    [Tooltip("Multiple realistic zombie prefabs (Zombie1, Zombie2, Zombie3, Zombie_Realistic, etc.)")]
    [SerializeField] private GameObject[] zombiePrefabs;
    [SerializeField] private GameObject zombiePrefab; // Legacy single slot

    [Header("Monsters — mixed into the horde")]
    [Tooltip("Extra monster prefabs (Demon, Creep, ...) spawned alongside zombies")]
    [SerializeField] private GameObject[] monsterPrefabs;
    [Tooltip("Chance that any individual spawn is a monster instead of a zombie")]
    [Range(0f, 1f)] [SerializeField] private float monsterChance = 0.50f;
    [Tooltip("Minimum guaranteed monsters per wave (Demon & Creep)")]
    [SerializeField] private int minGuaranteedMonstersPerWave = 2;

    [Header("Spawning Configuration")]
    [SerializeField] private Transform[] spawnPoints;
    [SerializeField, Min(1)]    private int   baseZombiesPerWave   = 8;
    [SerializeField, Min(1)]    private int   zombiesAddedPerWave  = 4;
    [SerializeField, Min(0.1f)] private float timeBetweenSpawns   = 0.8f;
    [SerializeField, Min(1f)]   private float timeBetweenWaves    = 6f;

    [Header("Wave Scaling")]
    [SerializeField] private float healthMultiplierPerWave = 1.15f;
    [SerializeField] private float speedMultiplierPerWave  = 1.05f;

    [Header("Performance")]
    [Tooltip("Hard cap on zombies alive at once — prevents lag on large hordes")]
    [SerializeField] private int maxActiveZombies = 12;

    // ── State ─────────────────────────────────────────────────────
    private int   currentWave;
    private int   totalZombiesInWave;
    private int   zombiesRemainingToSpawn;
    private int   activeZombiesCount;
    private int   monstersSpawnedInWave;
    private int   totalKills;
    private int   currentScore;
    private bool  isWaveInProgress;
    private Transform playerTransform;

    // ── Events ────────────────────────────────────────────────────
    public static event Action<int>      OnWaveStarted;
    public static event Action<int>      OnWaveCompleted;
    public static event Action<int, int> OnZombiesCountChanged;
    public static event Action<int, int> OnScoreChanged;
    public static event Action<float>    OnInterWaveCountdown;

    public int CurrentWave         => currentWave;
    public int ActiveZombiesCount  => activeZombiesCount;
    public int TotalKills          => totalKills;
    public int CurrentScore        => currentScore;
    public bool IsWaveInProgress   => isWaveInProgress;

    // ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        // Auto fallback: load Monster prefabs if not assigned
        if (monsterPrefabs == null || monsterPrefabs.Length == 0)
        {
            var mList = new List<GameObject>();
            GameObject demon = Resources.Load<GameObject>("Monster_Demon") ?? Resources.Load<GameObject>("Prefabs/Monster_Demon");
            GameObject creep = Resources.Load<GameObject>("Monster_Creep") ?? Resources.Load<GameObject>("Prefabs/Monster_Creep");
            if (demon != null) mList.Add(demon);
            if (creep != null) mList.Add(creep);
            if (mList.Count > 0) monsterPrefabs = mList.ToArray();
        }

        // Auto fallback: load Realistic Zombie prefabs if not assigned
        if ((zombiePrefabs == null || zombiePrefabs.Length == 0) && zombiePrefab == null)
        {
            var zList = new List<GameObject>();
            GameObject rz = Resources.Load<GameObject>("Zombie_Realistic") ?? Resources.Load<GameObject>("Prefabs/Zombie_Realistic");
            GameObject z1 = Resources.Load<GameObject>("Zombie1") ?? Resources.Load<GameObject>("Zombie/Prefabs/Zombie1");
            GameObject z2 = Resources.Load<GameObject>("Zombie2") ?? Resources.Load<GameObject>("Zombie/Prefabs/Zombie2");
            GameObject z3 = Resources.Load<GameObject>("Zombie3") ?? Resources.Load<GameObject>("Zombie/Prefabs/Zombie3");
            if (rz != null) zList.Add(rz);
            if (z1 != null) zList.Add(z1);
            if (z2 != null) zList.Add(z2);
            if (z3 != null) zList.Add(z3);

            if (zList.Count > 0)
            {
                zombiePrefabs = zList.ToArray();
                zombiePrefab = zList[0];
            }
        }
        else if (zombiePrefab != null && (zombiePrefabs == null || zombiePrefabs.Length == 0))
        {
            zombiePrefabs = new GameObject[] { zombiePrefab };
        }
    }

    private void Start()
    {
        // Find player — retry every frame until found (handles script execution order)
        StartCoroutine(InitAndStartWaves());
    }

    private IEnumerator InitAndStartWaves()
    {
        // Wait until PlayerHealth exists (handles any execution-order edge cases)
        PlayerHealth ph = null;
        float waited = 0f;
        while (ph == null && waited < 5f)
        {
            ph = FindAnyObjectByType<PlayerHealth>();
            if (ph == null) { yield return new WaitForSeconds(0.1f); waited += 0.1f; }
        }

        if (ph != null)
        {
            playerTransform = ph.transform;
            ph.Death += HandlePlayerDeath;
            Debug.Log($"ZombieSpawner: Player found at {playerTransform.position}");
        }
        else
        {
            Debug.LogError("ZombieSpawner: Could not find PlayerHealth after 5s!");
        }

        // Destroy any legacy scene-placed objects or blocky puppets
        ZombieController[] oldZ = FindObjectsByType<ZombieController>(FindObjectsInactive.Exclude);
        foreach (ZombieController oz in oldZ)
        {
            Destroy(oz.gameObject);
        }
        HumanoidZombieBuilder[] oldB = FindObjectsByType<HumanoidZombieBuilder>(FindObjectsInactive.Exclude);
        foreach (HumanoidZombieBuilder ob in oldB)
        {
            Destroy(ob.gameObject);
        }

        // Short intro delay, then begin wave loop
        yield return new WaitForSeconds(2.5f);
        StartCoroutine(WaveLoopRoutine());
    }

    private void OnDestroy()
    {
        PlayerHealth ph = FindAnyObjectByType<PlayerHealth>();
        if (ph != null) ph.Death -= HandlePlayerDeath;
    }

    private void HandlePlayerDeath() => StopAllCoroutines();

    // ─────────────────────────────────────────────────────────────
    //  WAVE LOOP
    // ─────────────────────────────────────────────────────────────

    private IEnumerator WaveLoopRoutine()
    {
        while (true)
        {
            currentWave++;
            totalZombiesInWave    = baseZombiesPerWave + (currentWave - 1) * zombiesAddedPerWave;
            zombiesRemainingToSpawn = totalZombiesInWave;
            activeZombiesCount    = 0;
            monstersSpawnedInWave = 0;
            isWaveInProgress      = true;

            Debug.Log($"ZombieSpawner: Wave {currentWave} starting — {totalZombiesInWave} enemies (guaranteed monsters: {Mathf.Max(minGuaranteedMonstersPerWave, currentWave)})");
            OnWaveStarted?.Invoke(currentWave);
            NotifyZombieCountChanged();

            while (zombiesRemainingToSpawn > 0)
            {
                // Don't exceed the performance cap — wait for enemies to die
                while (activeZombiesCount >= maxActiveZombies)
                    yield return new WaitForSeconds(0.4f);

                SpawnSingleZombie();
                zombiesRemainingToSpawn--;
                NotifyZombieCountChanged();
                yield return new WaitForSeconds(timeBetweenSpawns);
            }

            // Wait for all enemies to die
            while (activeZombiesCount > 0)
                yield return new WaitForSeconds(0.4f);

            isWaveInProgress = false;
            Debug.Log($"ZombieSpawner: Wave {currentWave} cleared!");
            OnWaveCompleted?.Invoke(currentWave);

            float timer = timeBetweenWaves;
            while (timer > 0f)
            {
                OnInterWaveCountdown?.Invoke(timer);
                yield return new WaitForSeconds(1f);
                timer -= 1f;
            }
            OnInterWaveCountdown?.Invoke(0f);
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  SPAWN
    // ─────────────────────────────────────────────────────────────

    private void SpawnSingleZombie()
    {
        Vector3 spawnPos = GetNextSpawnPosition();

        ZombieType variant = ChooseVariantForWave(currentWave);
        float hpMult   = Mathf.Pow(healthMultiplierPerWave, currentWave - 1);
        float spdMult  = Mathf.Pow(speedMultiplierPerWave,  currentWave - 1);
        int   scoreVal = 100 * currentWave;

        // Guaranteed monster calculation: ensure at least minGuaranteedMonstersPerWave per wave + 50% random chance
        int guaranteedGoal = Mathf.Max(minGuaranteedMonstersPerWave, currentWave);
        int remainingQuota = zombiesRemainingToSpawn;
        bool mustSpawnMonster = (guaranteedGoal - monstersSpawnedInWave) >= remainingQuota && monstersSpawnedInWave < guaranteedGoal;

        GameObject prefab = null;
        bool isMonster = monsterPrefabs != null && monsterPrefabs.Length > 0
                         && (mustSpawnMonster || UnityEngine.Random.value < monsterChance);

        if (isMonster)
        {
            // Pick monster and rotate so Demon and Creep both appear
            var validMonsters = new List<GameObject>();
            foreach (var mp in monsterPrefabs) { if (mp != null) validMonsters.Add(mp); }

            if (validMonsters.Count > 0)
            {
                prefab = validMonsters[monstersSpawnedInWave % validMonsters.Count];
                monstersSpawnedInWave++;
            }
            else
            {
                isMonster = false;
            }
        }

        if (!isMonster)
        {
            if (zombiePrefabs != null && zombiePrefabs.Length > 0)
            {
                // Filter out any null entries
                var valid = new List<GameObject>();
                foreach (var zp in zombiePrefabs) { if (zp != null) valid.Add(zp); }
                if (valid.Count > 0)
                {
                    prefab = valid[UnityEngine.Random.Range(0, valid.Count)];
                }
            }
            if (prefab == null && zombiePrefab != null)
            {
                prefab = zombiePrefab;
            }
        }

        switch (variant)
        {
            case ZombieType.Runner:  hpMult *= 0.8f;  spdMult *= 1.4f; scoreVal = (int)(scoreVal * 1.5f); break;
            case ZombieType.Tank:    hpMult *= 2.5f;  spdMult *= 0.7f; scoreVal *= 3; break;
            case ZombieType.Crawler: hpMult *= 0.9f;  spdMult *= 1.3f; scoreVal = (int)(scoreVal * 1.8f); break;
        }

        // Monsters are tougher elites — double HP, double score
        if (isMonster)
        {
            hpMult *= 2f;
            scoreVal *= 2;
        }

        if (prefab == null)
        {
            Debug.LogError("ZombieSpawner: No valid zombie or monster prefab available to spawn!");
            return;
        }

        activeZombiesCount++;

        // ── REAL prefab (zombie or monster) ─────────────────────────
        GameObject z = Instantiate(prefab, spawnPos, Quaternion.identity);
        z.name = isMonster ? $"Monster_{variant}" : $"Zombie_{variant}";
        z.SetActive(true);

        // Make sure collider exists (root or children)
        if (z.GetComponentInChildren<Collider>() == null)
        {
            CapsuleCollider cap = z.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, 1.0f, 0f);
            cap.height = 2.0f; cap.radius = 0.42f;
        }

        // Rigidbody
        Rigidbody rb = z.GetComponent<Rigidbody>();
        if (rb == null) rb = z.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity  = false;

        // Health + animated controller
        ZombieHealth health = z.GetComponent<ZombieHealth>() ?? z.GetComponentInChildren<ZombieHealth>();
        if (health == null) health = z.AddComponent<ZombieHealth>();

        AnimatedZombieController ctrl = z.GetComponent<AnimatedZombieController>() ?? z.GetComponentInChildren<AnimatedZombieController>();
        if (ctrl == null) ctrl = z.AddComponent<AnimatedZombieController>();

        health.Initialize(hpMult, scoreVal);
        ctrl.Configure(variant, spdMult, 1f);
        ctrl.IsMonster = isMonster;
        health.OnDied += HandleZombieDied;

        // Ensure Animators on the spawned object are active and not culled
        foreach (var anim in z.GetComponentsInChildren<Animator>())
        {
            anim.enabled = true;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        // Ensure all renderers are enabled
        foreach (var rend in z.GetComponentsInChildren<Renderer>())
        {
            rend.enabled = true;
        }

        // Scale Tank larger (monsters are already big — don't double-scale)
        if (variant == ZombieType.Tank && !isMonster)
            z.transform.localScale = Vector3.one * 1.45f;

        Debug.Log($"ZombieSpawner: Spawned {(isMonster ? "MONSTER" : "REAL")} {variant} ({prefab.name}) at {spawnPos}");
    }

    private ZombieType ChooseVariantForWave(int wave)
    {
        if (wave == 1) return ZombieType.Standard;
        float r = UnityEngine.Random.value;
        if (wave >= 3)
        {
            if (r < 0.20f) return ZombieType.Tank;
            if (r < 0.45f) return ZombieType.Runner;
            if (r < 0.65f) return ZombieType.Crawler;
        }
        else if (r < 0.35f) return ZombieType.Runner;
        return ZombieType.Standard;
    }

    // ─────────────────────────────────────────────────────────────
    //  SPAWN POSITION — guaranteed above ground
    // ─────────────────────────────────────────────────────────────

    private Vector3 GetNextSpawnPosition()
    {
        Vector3 center = playerTransform != null
            ? playerTransform.position
            : Vector3.zero;

        // Try scene spawn points first — but validate they are above ground
        if (spawnPoints != null && spawnPoints.Length > 0)
        {
            Transform sp = spawnPoints[UnityEngine.Random.Range(0, spawnPoints.Length)];
            if (sp != null)
            {
                Vector3 p = sp.position;
                p.y = FindGroundY(p) + 0.1f;
                return p;
            }
        }

        // Random ring around player (35–65 m away)
        for (int attempt = 0; attempt < 20; attempt++)
        {
            float angle  = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            float radius = UnityEngine.Random.Range(35f, 65f);
            Vector3 candidate = center + new Vector3(
                Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

            // Keep inside map bounds
            candidate.x = Mathf.Clamp(candidate.x, -130f, 130f);
            candidate.z = Mathf.Clamp(candidate.z, -130f, 130f);
            
            Vector3 high = new Vector3(candidate.x, 50f, candidate.z);
            if (Physics.Raycast(high, Vector3.down, out RaycastHit hit, 100f))
            {
                candidate.y = hit.point.y + 0.1f;
                return candidate;
            }
        }

        return new Vector3(center.x + 40f, 0.1f, center.z);
    }

    /// Cast a ray downward from high up to find the actual ground Y.
    private float FindGroundY(Vector3 xz)
    {
        Vector3 high = new Vector3(xz.x, 50f, xz.z);
        if (Physics.Raycast(high, Vector3.down, out RaycastHit hit, 100f))
            return hit.point.y;
        return 0f;
    }

    // ─────────────────────────────────────────────────────────────
    //  EVENTS
    // ─────────────────────────────────────────────────────────────

    private void HandleZombieDied(ZombieHealth zombie)
    {
        zombie.OnDied -= HandleZombieDied;
        activeZombiesCount = Mathf.Max(0, activeZombiesCount - 1);
        totalKills++;
        currentScore += zombie.ScoreValue;
        OnScoreChanged?.Invoke(totalKills, currentScore);
        NotifyZombieCountChanged();
    }

    private void NotifyZombieCountChanged()
    {
        OnZombiesCountChanged?.Invoke(activeZombiesCount,
            activeZombiesCount + zombiesRemainingToSpawn);
    }
}