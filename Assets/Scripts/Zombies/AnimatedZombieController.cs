using UnityEngine;
using UnityEngine.AI;

/// <summary>Runs animated enemy pursuit and attacks against the player.</summary>
public partial class AnimatedZombieController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 2.2f;
    [SerializeField] private float runSpeed = 4f;
    [SerializeField] private float attackRange = 1.7f;
    [SerializeField] private float attackDamage = 15f;
    [SerializeField] private float attackCooldown = 1.5f;
    [SerializeField] private float attackWindup = 0.42f;
    [SerializeField] private float attackDuration = 0.86f;
    [SerializeField] private float detectionRange = 60f;
    [SerializeField] private float rotationSpeed = 8f;

    private static readonly int MoveSpeed = Animator.StringToHash("MoveSpeed");
    private static readonly int CycleOffset = Animator.StringToHash("CycleOffset");
    private static readonly int Walking = Animator.StringToHash("IsWalking");
    private static readonly int Running = Animator.StringToHash("IsRunning");
    private static readonly int Attack = Animator.StringToHash("Attack");
    private static readonly int Die = Animator.StringToHash("Die");
    private static readonly int Hit = Animator.StringToHash("Hit");

    private Animator animator;
    private NavMeshAgent agent;
    private ZombieHealth health;
    private PlayerHealth player;
    private float speedMultiplier = 1f;
    private float nextAttackTime, nextPathUpdate, nextDreadTime, attackEnds;
    private float gaitVariation = 1f;
    private float nextSightCheck, noticeUntil, attentionUntil, staggerUntil, nextStagger, contactAt;
    private Vector3 attentionTarget, patrolCenter;
    private bool isPatrolling, hitPending;
    private bool isDead;
    private bool useNavigation;
    private bool hasMoveSpeed, hasWalking, hasRunning, hasAttack, hasDie, hasHit;

    public ZombieType Type { get; private set; }
    public bool IsMonster { get; set; }
    public bool IsNavigating => agent != null && agent.isOnNavMesh;
    private float StrikeRange => attackRange + (IsMonster ? 1.2f : 0.25f);

    private void Start()
    {
        player = FindAnyObjectByType<PlayerHealth>();
        health = GetComponentInParent<ZombieHealth>();
        if (health == null) health = GetComponentInChildren<ZombieHealth>();
        if (health != null)
        {
            health.OnDied += HandleDeath;
            health.OnHit += HandleHit;
        }

        animator = GetComponentInChildren<Animator>();
        if (animator != null && animator.runtimeAnimatorController != null)
        {
            animator.applyRootMotion = false;
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                hasMoveSpeed |= parameter.nameHash == MoveSpeed && parameter.type == AnimatorControllerParameterType.Float;
                if (parameter.nameHash == CycleOffset && parameter.type == AnimatorControllerParameterType.Float)
                    animator.SetFloat(CycleOffset, Random.value);
                hasWalking |= parameter.nameHash == Walking && parameter.type == AnimatorControllerParameterType.Bool;
                hasRunning |= parameter.nameHash == Running && parameter.type == AnimatorControllerParameterType.Bool;
                hasAttack |= parameter.nameHash == Attack && parameter.type == AnimatorControllerParameterType.Trigger;
                hasDie |= parameter.nameHash == Die && parameter.type == AnimatorControllerParameterType.Trigger;
                hasHit |= parameter.nameHash == Hit && parameter.type == AnimatorControllerParameterType.Trigger;
            }
        }

        SetupPerformance();
        if (hasMoveSpeed)
            gaitVariation = Random.Range(0.92f, 1.08f);

        useNavigation = FindAnyObjectByType<ProceduralMapGenerator>() != null;
        if (useNavigation && NavMesh.SamplePosition(transform.position, out NavMeshHit spawn, 0.7f, NavMesh.AllAreas))
        {
            transform.position = spawn.position;
            if (!TryGetComponent(out agent))
                agent = gameObject.AddComponent<NavMeshAgent>();
            agent.radius = IsMonster ? 0.62f : 0.38f;
            agent.height = IsMonster ? 2.2f : 1.8f;
            agent.speed = MovementSpeed;
            agent.acceleration = hasMoveSpeed ? 5f : 10f;
            agent.avoidancePriority = Random.Range(35, 66);
            agent.stoppingDistance = Mathf.Max(0.25f, StrikeRange - 0.35f);
            agent.updateRotation = false;
        }
    }

    private void OnDestroy()
    {
        if (health == null) return;
        health.OnDied -= HandleDeath;
        health.OnHit -= HandleHit;
    }

    public void Configure(ZombieType type, float speedMult, float damageMult)
    {
        Type = type;
        speedMultiplier = speedMult;
        attackDamage *= damageMult;
    }

    private float MovementSpeed
    {
        get
        {
            bool runner = Type == ZombieType.Runner;
            float limit = hasMoveSpeed ? (runner ? runSpeed * 1.16f : moveSpeed * 1.20f) : 7f;
            return Mathf.Min((runner ? runSpeed : moveSpeed) * speedMultiplier * gaitVariation, limit);
        }
    }

    public void SetPatrol(Vector3 center)
    {
        patrolCenter = center;
        isPatrolling = true;
    }

    public void HearNoise(Vector3 position, float range)
    {
        if (isDead || (position - transform.position).sqrMagnitude > range * range) return;
        if (Time.time >= attentionUntil) noticeUntil = Time.time + 0.31f;
        attentionTarget = position;
        attentionUntil = Time.time + 6f;
    }

    private void Update()
    {
        if (isDead || player == null) return;
        Vector3 toPlayer = player.transform.position - transform.position;
        float distance = toPlayer.magnitude;
        if (player.IsDead)
        {
            StopMovement();
            return;
        }

        if (isPatrolling && Time.time >= nextSightCheck)
        {
            nextSightCheck = Time.time + 0.15f;
            if (CanSeePlayer(toPlayer, distance))
                HearNoise(player.transform.position, detectionRange);
        }

        bool interested = !isPatrolling || Time.time < attentionUntil;
        Vector3 target = isPatrolling ? (interested ? attentionTarget : patrolCenter) : player.transform.position;
        UpdatePerformanceTarget(interested ? target : transform.position + transform.forward * 2f, interested);

        if (Time.time < staggerUntil || (isPatrolling && interested && Time.time < noticeUntil))
        {
            StopMovement();
            return;
        }

        if (Time.time < attackEnds)
        {
            StopMovement();
            if (hitPending && HasReachedAttackContact())
            {
                hitPending = false;
                DealDamage();
            }
            return;
        }
        hitPending = false;

        if (distance <= detectionRange && CanHitPlayer())
        {
            StopMovement();
            Face(toPlayer);
            if (Time.time >= nextAttackTime && Vector3.Dot(transform.forward, toPlayer.normalized) > 0.45f)
            {
                nextAttackTime = Time.time + attackCooldown;
                attackEnds = Time.time + Mathf.Max(attackDuration, attackWindup + 0.15f);
                contactAt = Time.time + attackWindup;
                hitPending = true;
                if (hasAttack) animator.SetTrigger(Attack);
            }
        }
        else if (IsNavigating && (isPatrolling || distance <= detectionRange))
        {
            agent.isStopped = false;
            agent.speed = interested ? MovementSpeed : Mathf.Min(0.86f, MovementSpeed);
            if (Time.time >= nextPathUpdate)
            {
                nextPathUpdate = Time.time + 0.25f;
                if (NavMesh.SamplePosition(target, out NavMeshHit destination, 2.5f, NavMesh.AllAreas))
                    agent.SetDestination(destination.position);
                else
                    agent.ResetPath();
            }
            Vector3 velocity = Vector3.ProjectOnPlane(agent.velocity, Vector3.up);
            Face(velocity.sqrMagnitude > 0.025f ? velocity : agent.desiredVelocity);
            SetMoving(velocity.magnitude);
        }
        else if (!useNavigation && distance <= detectionRange)
        {
            toPlayer.y = 0f;
            Face(toPlayer);
            transform.position += toPlayer.normalized * MovementSpeed * Time.deltaTime;
            SetMoving(MovementSpeed);
        }
        else
            StopMovement();

        if (IsMonster && distance < 14f && Time.time >= nextDreadTime)
        {
            nextDreadTime = Time.time + 0.4f;
            HorrorPostProcessing.RegisterDread(distance);
        }
    }

    private bool HasReachedAttackContact()
    {
        if (hasMoveSpeed && hasAttack)
        {
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (state.IsName("Attack")) return state.normalizedTime >= attackWindup;
        }
        return Time.time >= contactAt + (hasMoveSpeed ? 0.14f : 0f);
    }

    private bool CanSeePlayer(Vector3 delta, float distance)
    {
        if (distance > detectionRange || (distance > 5f && Vector3.Dot(transform.forward, delta.normalized) < 0.05f))
            return false;
        Vector3 eyes = transform.position + Vector3.up * 1.58f;
        Vector3 target = player.transform.position + Vector3.up * 0.30f;
        return !Physics.Linecast(eyes, target, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.collider.GetComponentInParent<PlayerHealth>() == player;
    }

    private bool CanHitPlayer()
    {
        Vector3 origin = transform.position + Vector3.up * 1.05f;
        Vector3 target = player.transform.position;
        if ((target - origin).sqrMagnitude > StrikeRange * StrikeRange) return false;
        return !Physics.Linecast(origin, target, out RaycastHit hit, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            || hit.collider.GetComponentInParent<PlayerHealth>() == player;
    }

    private void DealDamage()
    {
        if (!isDead && player != null && !player.IsDead && CanHitPlayer())
            player.TakeDamage(attackDamage);
    }

    private void Face(Vector3 direction)
    {
        direction.y = 0;
        if (direction.sqrMagnitude < 0.0025f) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction),
            Time.deltaTime * rotationSpeed * 28f);
    }

    private void StopMovement()
    {
        if (IsNavigating) agent.isStopped = true;
        SetMoving(0f);
    }

    private void SetMoving(float speed)
    {
        if (hasMoveSpeed)
        {
            animator.SetFloat(MoveSpeed, speed, 0.10f, Time.deltaTime);
            return;
        }

        bool moving = speed > 0.24f;
        if (hasWalking) animator.SetBool(Walking, moving);
        if (hasRunning) animator.SetBool(Running, moving && Type == ZombieType.Runner);
    }

    private void HandleHit()
    {
        if (isDead || Time.time < nextStagger) return;
        nextStagger = Time.time + 0.62f;
        if (hasHit) animator.SetTrigger(Hit);
        if (!hasMoveSpeed) return;

        staggerUntil = Time.time + 0.24f;
        nextAttackTime = Mathf.Max(nextAttackTime, Time.time + 0.55f);
        hitPending = false;
        SetImpactPose(health != null ? health.LastHitDirection : Vector3.zero);
        if (hasAttack && Time.time < attackEnds)
        {
            animator.ResetTrigger(Attack);
            animator.CrossFadeInFixedTime("Locomotion", 0.10f);
            attackEnds = 0f;
        }
    }

    private void HandleDeath(ZombieHealth deadZombie)
    {
        if (isDead) return;
        isDead = true;
        StopMovement();
        hitPending = false;
        if (agent != null) agent.enabled = false;
        if (hasDie) animator.SetTrigger(Die);
        foreach (Collider collider in GetComponentsInChildren<Collider>())
            collider.enabled = false;
        Destroy(gameObject, 4.5f);
    }
}
