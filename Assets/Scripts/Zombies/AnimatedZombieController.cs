using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Controls a real animated zombie using the Animator component.
/// Attach this to the ShirtlessZombie_FREE_URP prefab (or any
/// humanoid zombie prefab with an Animator).
///
/// Required Animator Parameters (bool/trigger):
///   "IsWalking"  (Bool)   — set true when moving toward player
///   "IsRunning"  (Bool)   — set true for Runner variant
///   "Attack"     (Trigger)— fired on attack
///   "Die"        (Trigger)— fired on death
///   "Hit"        (Trigger)— fired on taking damage
/// </summary>
public class AnimatedZombieController : MonoBehaviour
{
    [Header("Combat Settings")]
    [SerializeField] private float moveSpeed     = 2.2f;
    [SerializeField] private float runSpeed      = 4.5f;
    [SerializeField] private float attackRange   = 1.8f;
    [SerializeField] private float attackDamage  = 12f;
    [SerializeField] private float attackCooldown= 1.4f;
    [SerializeField] private float detectionRange= 55f;
    [SerializeField] private float rotationSpeed = 8f;

    // ── Variant ────────────────────────────────────────────────────
    public ZombieType Type { get; private set; }
    private float speedMultiplier = 1f;

    // ── Components ─────────────────────────────────────────────────
    private Animator    animator;
    private PlayerHealth playerHealth;
    private Transform   player;

    // ── State ──────────────────────────────────────────────────────
    private float nextAttackTime;
    private bool  isDead = false;
    private float dreadTimer = 0f;

    /// <summary>True when this prefab is a monster (demon/creep) — bigger stop distance + dread aura.</summary>
    public bool IsMonster { get; set; }

    // Animator hashes — cached for performance
    private static readonly int HashIsWalking = Animator.StringToHash("IsWalking");
    private static readonly int HashIsRunning  = Animator.StringToHash("IsRunning");
    private static readonly int HashAttack     = Animator.StringToHash("Attack");
    private static readonly int HashDie        = Animator.StringToHash("Die");
    private static readonly int HashHit        = Animator.StringToHash("Hit");

    // ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        animator = GetComponent<Animator>() ?? GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }
    }

    private ZombieHealth cachedHealth;

    private void Start()
    {
        PlayerHealth ph = FindAnyObjectByType<PlayerHealth>();
        if (ph != null)
        {
            playerHealth = ph;
            player       = ph.transform;
        }

        // Hook death event from ZombieHealth on self, parent, or children
        cachedHealth = GetComponent<ZombieHealth>() ?? GetComponentInParent<ZombieHealth>() ?? GetComponentInChildren<ZombieHealth>();
        if (cachedHealth != null)
        {
            cachedHealth.OnDied += HandleZombieDied;
            cachedHealth.OnHit  += TriggerHit;
        }
    }

    private void OnDestroy()
    {
        if (cachedHealth != null)
        {
            cachedHealth.OnDied -= HandleZombieDied;
            cachedHealth.OnHit  -= TriggerHit;
        }
    }

    private void HandleZombieDied(ZombieHealth zh) => TriggerDeath();

    private void Update()
    {
        if (isDead || player == null || playerHealth == null) return;
        if (playerHealth.IsDead)
        {
            SetMoving(false);
            return;
        }

        Vector3 delta    = player.position - transform.position;
        delta.y          = 0f;
        float dist       = delta.magnitude;

        if (dist > detectionRange)
        {
            SetMoving(false);
            return;
        }

        // Rotate toward player
        if (dist > 0.1f)
        {
            Quaternion targetRot = Quaternion.LookRotation(delta.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot,
                Time.deltaTime * rotationSpeed);
        }

        // Monsters are big — stop further back so they don't clip into the camera
        float stopRange  = attackRange + (IsMonster ? 1.0f : 0.2f);
        float hitRange   = attackRange + (IsMonster ? 1.2f : 0.3f);

        if (dist <= hitRange)
        {
            SetMoving(false);
            TryAttack();
        }
        else
        {
            SetMoving(true);
            float speed = Type == ZombieType.Runner ? runSpeed : moveSpeed;
            transform.position += delta.normalized * speed * speedMultiplier * Time.deltaTime;
        }

        // Dread pulse: monsters nearby tighten the atmosphere (throttled)
        dreadTimer -= Time.deltaTime;
        if (IsMonster && dist < 14f && dreadTimer <= 0f)
        {
            dreadTimer = 0.4f;
            HorrorPostProcessing.RegisterDread(dist);
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  PUBLIC CONFIG
    // ─────────────────────────────────────────────────────────────

    /// <summary>Call from ZombieSpawner right after Instantiate.</summary>
    public void Configure(ZombieType type, float speedMult, float damageMult)
    {
        Type            = type;
        speedMultiplier = speedMult;
        attackDamage   *= damageMult;

        if (type == ZombieType.Runner)
        {
            if (animator != null) animator.SetBool(HashIsRunning, true);
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  ANIMATOR HELPERS
    // ─────────────────────────────────────────────────────────────

    private void SetMoving(bool moving)
    {
        if (animator == null) return;
        animator.SetBool(HashIsWalking, moving);
    }

    private void TryAttack()
    {
        if (Time.time < nextAttackTime) return;
        nextAttackTime = Time.time + attackCooldown;

        if (animator != null) animator.SetTrigger(HashAttack);

        // Damage after brief delay (matches animation wind-up)
        Invoke(nameof(DealDamage), 0.4f);
    }

    private void DealDamage()
    {
        if (isDead || playerHealth == null || playerHealth.IsDead) return;
        float dist = Vector3.Distance(transform.position, player.position);
        if (dist <= attackRange * 1.4f)
            playerHealth.TakeDamage(attackDamage);
    }

    private void TriggerDeath()
    {
        if (isDead) return;
        isDead = true;
        SetMoving(false);
        if (animator != null) animator.SetTrigger(HashDie);

        // Disable all colliders so dead body doesn't block navigation
        Collider[] cols = GetComponentsInChildren<Collider>();
        foreach (var c in cols)
        {
            c.enabled = false;
        }

        // Destroy after death animation (~4.5s)
        Destroy(gameObject, 4.5f);
    }

    private void TriggerHit()
    {
        if (isDead || animator == null) return;
        animator.SetTrigger(HashHit);
    }
}
