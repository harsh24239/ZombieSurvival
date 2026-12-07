using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class ZombieSpawner : MonoBehaviour
{
    public static ZombieSpawner Instance { get; private set; }

    [Header("Zombie Prefabs (Realistic Humanoids)")]
    [Tooltip("Multiple realistic zombie prefabs (Zombie1, Zombie2, Zombie3, Zombie_Realistic, etc.)")]
    [SerializeField] private GameObject[] zombiePrefabs;
    [SerializeField] private GameObject zombiePrefab; // Legacy single slot
    [SerializeField] private RuntimeAnimatorController importedHumanoidController;

    [Header("Monsters — mixed into the horde")]
    [Tooltip("Extra monster prefabs (Demon, Creep, ...) spawned alongside zombies")]
    [SerializeField] private GameObject[] monsterPrefabs;
    [SerializeField, Min(1)] private int firstMonsterWave = 3;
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
    private PlayerHealth playerHealth;
    private ProceduralMapGenerator district;
    private NavMeshPath spawnPath;
    private bool ready;
    private bool exploring;
    private Coroutine waveLoop;
    private readonly List<GameObject> appearances = new();
    private int nextAppearance;
    private int nextPatrolRole;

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
        spawnPath = new NavMeshPath();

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

        if (zombiePrefabs != null)
            foreach (GameObject candidate in zombiePrefabs)
                if (candidate != null && !appearances.Contains(candidate)) appearances.Add(candidate);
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
            playerHealth = ph;
            playerTransform = ph.transform;
            district = FindAnyObjectByType<ProceduralMapGenerator>();
            ph.Death += HandlePlayerDeath;
            Debug.Log($"ZombieSpawner: Player found at {playerTransform.position}");
        }
        else
        {
            Debug.LogError("ZombieSpawner: Could not find PlayerHealth after 5s!");
            yield break;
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

        if (zombiePrefab == null && !Array.Exists(zombiePrefabs ?? Array.Empty<GameObject>(), prefab => prefab != null)
            && !Array.Exists(monsterPrefabs ?? Array.Empty<GameObject>(), prefab => prefab != null))
        {
            Debug.LogError("ZombieSpawner needs at least one enemy prefab.");
            yield break;
        }

        exploring = district != null && district.GetComponent<DistrictExpedition>() != null;
        ready = true;
        if (!exploring)
        {
            yield return new WaitForSeconds(2.5f);
            waveLoop = StartCoroutine(WaveLoopRoutine());
        }
    }

    private void OnDestroy()
    {
        if (playerHealth != null) playerHealth.Death -= HandlePlayerDeath;
        if (Instance == this) Instance = null;
    }

    private void HandlePlayerDeath() => StopAllCoroutines();

    // ─────────────────────────────────────────────────────────────
    //  WAVE LOOP
    // ─────────────────────────────────────────────────────────────

    public bool BeginDefense()
    {
        if (!ready || waveLoop != null || playerHealth == null || playerHealth.IsDead) return false;
        waveLoop = StartCoroutine(WaveLoopRoutine());
        return true;
    }

    public bool TrySpawnPatrol(Vector3 point)
    {
        return ready && exploring && waveLoop == null && activeZombiesCount < maxActiveZombies
            && playerHealth != null && !playerHealth.IsDead && SpawnSingleZombie(point);
    }

    private IEnumerator WaveLoopRoutine()
    {
        while (true)
        {
            currentWave++;
            totalZombiesInWave    = baseZombiesPerWave + (currentWave - 1) * zombiesAddedPerWave;
            zombiesRemainingToSpawn = totalZombiesInWave;
            monstersSpawnedInWave = 0;
            isWaveInProgress      = true;

            Debug.Log($"ZombieSpawner: Wave {currentWave} starting — {totalZombiesInWave} enemies");
            OnWaveStarted?.Invoke(currentWave);
            NotifyZombieCountChanged();

            while (zombiesRemainingToSpawn > 0)
            {
                // Don't exceed the performance cap — wait for enemies to die
                while (activeZombiesCount >= maxActiveZombies)
                    yield return new WaitForSeconds(0.4f);

                if (SpawnSingleZombie()) zombiesRemainingToSpawn--;
                NotifyZombieCountChanged();
                yield return new WaitForSeconds(timeBetweenSpawns);
            }

            // Wait for all enemies to die
            while (activeZombiesCount > 0)
                yield return new WaitForSeconds(0.4f);

            isWaveInProgress = false;
            Debug.Log($"ZombieSpawner: Wave {currentWave} cleared!");
            OnWaveCompleted?.Invoke(currentWave);
            if (exploring)
            {
                yield return new WaitForSeconds(3f);
                OnInterWaveCountdown?.Invoke(0f);
                waveLoop = null;
                yield break;
            }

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

    private bool SpawnSingleZombie(Vector3? patrolPoint = null)
    {
        if (!TryGetSpawnPosition(out Vector3 spawnPos, patrolPoint)) return false;

        int wave = Mathf.Max(1, currentWave);
        ZombieType variant = patrolPoint.HasValue ? ChoosePatrolRole() : ChooseVariantForWave(wave);
        float hpMult   = Mathf.Pow(healthMultiplierPerWave, wave - 1);
        float spdMult  = Mathf.Pow(speedMultiplierPerWave,  wave - 1);
        int   scoreVal = 100 * wave;

        // Introduce special enemies after the opening zombie waves.
        int guaranteedGoal = Mathf.Min(minGuaranteedMonstersPerWave + Mathf.Max(0, currentWave - firstMonsterWave) / 3, 4);
        int remainingQuota = zombiesRemainingToSpawn;
        bool mustSpawnMonster = (guaranteedGoal - monstersSpawnedInWave) >= remainingQuota && monstersSpawnedInWave < guaranteedGoal;

        GameObject prefab = null;
        bool isMonster = !patrolPoint.HasValue && currentWave >= firstMonsterWave && monsterPrefabs != null && monsterPrefabs.Length > 0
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
            if (appearances.Count > 0) prefab = appearances[nextAppearance++ % appearances.Count];
            if (prefab == null && zombiePrefab != null)
            {
                prefab = zombiePrefab;
            }
            if (prefab == null && monsterPrefabs != null)
            {
                prefab = Array.Find(monsterPrefabs, candidate => candidate != null);
                isMonster = prefab != null;
            }
        }

        switch (variant)
        {
            case ZombieType.Runner:  hpMult *= 0.8f;  spdMult *= 1.4f; scoreVal = (int)(scoreVal * 1.5f); break;
            case ZombieType.Tank:    hpMult *= 2.5f;  spdMult *= 0.7f; scoreVal *= 3; break;
        }

        // Monsters are tougher elites — double HP, double score
        if (isMonster)
        {
            hpMult *= 2f;
            scoreVal *= 2;
        }

        if (prefab == null)
        {
            return false;
        }

        activeZombiesCount++;

        // ── REAL prefab (zombie or monster) ─────────────────────────
        GameObject z = Instantiate(prefab, spawnPos, Quaternion.identity);
        z.name = isMonster ? $"Monster_{variant}" : $"{prefab.name}_{variant}";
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
        ZombieHealth health = z.GetComponentInChildren<ZombieHealth>();
        if (health == null) health = z.AddComponent<ZombieHealth>();

        AnimatedZombieController ctrl = z.GetComponentInChildren<AnimatedZombieController>();
        if (ctrl == null)
        {
            ctrl = z.AddComponent<AnimatedZombieController>();
            Animator imported = z.GetComponentInChildren<Animator>();
            if (!isMonster && importedHumanoidController != null && imported != null
                && imported.avatar != null && imported.avatar.isHuman)
                imported.runtimeAnimatorController = importedHumanoidController;
        }

        health.Initialize(hpMult, scoreVal);
        ctrl.Configure(variant, spdMult, 1f);
        ctrl.IsMonster = isMonster;
        if (patrolPoint.HasValue) ctrl.SetPatrol(patrolPoint.Value);
        else ctrl.HearNoise(playerTransform.position, 100f);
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
        if (!isMonster)
        {
            float height = UnityEngine.Random.Range(0.95f, 1.055f);
            float build = variant == ZombieType.Tank ? 1.15f : variant == ZombieType.Runner ? 0.94f : 1f;
            Vector3 scale = z.transform.localScale;
            z.transform.localScale = Vector3.Scale(scale, new Vector3(build * height, height, build * height));
        }

        return true;
    }

    private ZombieType ChooseVariantForWave(int wave)
    {
        if (wave == 1) return ZombieType.Standard;
        float r = UnityEngine.Random.value;
        if (wave >= 3)
        {
            if (r < 0.20f) return ZombieType.Tank;
            if (r < 0.45f) return ZombieType.Runner;
        }
        else if (r < 0.35f) return ZombieType.Runner;
        return ZombieType.Standard;
    }

    private ZombieType ChoosePatrolRole() => (nextPatrolRole++ % 5) switch
    {
        2 => ZombieType.Runner,
        4 => ZombieType.Tank,
        _ => ZombieType.Standard
    };

    // ─────────────────────────────────────────────────────────────
    //  SPAWN POSITION — guaranteed above ground
    // ─────────────────────────────────────────────────────────────

    private bool TryGetSpawnPosition(out Vector3 position, Vector3? patrolPoint)
    {
        position = default;
        if (district == null)
        {
            if (spawnPoints == null || spawnPoints.Length == 0) return false;
            int offset = UnityEngine.Random.Range(0, spawnPoints.Length);
            for (int i = 0; i < spawnPoints.Length; i++)
            {
                Transform point = spawnPoints[(offset + i) % spawnPoints.Length];
                if (point == null) continue;
                position = point.position;
                return true;
            }
            return false;
        }

        if (!NavMesh.SamplePosition(playerTransform.position, out NavMeshHit destination, 2.5f, NavMesh.AllAreas))
            return false;

        IReadOnlyList<Vector3> candidates = district.StreetSpawns;
        if (candidates.Count == 0) return false;

        int first = UnityEngine.Random.Range(0, candidates.Count);
        for (int i = 0; i < candidates.Count; i++)
        {
            Vector3 candidate = candidates[(first + i) % candidates.Count];
            float distance = Vector3.Distance(candidate, playerTransform.position);
            if (patrolPoint.HasValue)
            {
                if (distance < 11f || distance > 32f ||
                    (candidate - patrolPoint.Value).sqrMagnitude > 26f * 26f) continue;
            }
            else if (distance < 19f || distance > 48f) continue;
            if (!Physics.Raycast(candidate + Vector3.up * 1.2f, Vector3.down, out RaycastHit ground, 1.5f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) || !district.IsStreetSupport(ground.collider))
                continue;
            if (!NavMesh.SamplePosition(ground.point, out NavMeshHit spawn, 0.65f, NavMesh.AllAreas)) continue;
            if (Physics.CheckCapsule(spawn.position + Vector3.up * 0.45f, spawn.position + Vector3.up * 1.55f,
                    0.39f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                continue;
            if (!NavMesh.CalculatePath(spawn.position, destination.position, NavMesh.AllAreas, spawnPath)
                || spawnPath.status != NavMeshPathStatus.PathComplete)
                continue;

            position = spawn.position;
            return true;
        }
        return false;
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
