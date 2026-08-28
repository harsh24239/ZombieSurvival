using System.Collections;
using UnityEngine;

public enum ZombieType
{
    Standard,
    Runner,
    Tank,
    Crawler
}

public class ZombieController : MonoBehaviour
{
    [Header("Variant Settings")]
    [SerializeField] private ZombieType type = ZombieType.Standard;

    [Header("Detection")]
    [SerializeField] private float detectionRange = 30f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 2.5f;

    [Header("Attack")]
    [SerializeField] private float attackRange = 1.8f;
    [SerializeField] private float attackDamage = 10f;
    [SerializeField] private float attackCooldown = 1f;

    private Transform player;
    private PlayerHealth playerHealth;
    private float nextAttackTime;

    public ZombieType Type => type;
    public float MoveSpeed => moveSpeed;

    private void Start()
    {
        // Find the PlayerHealth component in the scene
        playerHealth = FindAnyObjectByType<PlayerHealth>();

        if (playerHealth != null)
        {
            player = playerHealth.transform;
        }
        else
        {
            Debug.LogError("ZombieController: No PlayerHealth found in the scene.");
        }
    }

    public void ConfigureVariant(ZombieType variantType, float speedMult, float damageMult)
    {
        type = variantType;
        moveSpeed *= speedMult;
        attackDamage *= damageMult;

        ApplyVariantAppearance();
    }

    private void ApplyVariantAppearance()
    {
        switch (type)
        {
            case ZombieType.Runner:
                moveSpeed = Mathf.Max(moveSpeed, 4.2f);
                transform.localScale = Vector3.one * 0.85f;
                SetTint(new Color(0.9f, 0.35f, 0.15f)); // Vibrant Orange-Red tint
                break;
            case ZombieType.Tank:
                moveSpeed = Mathf.Min(moveSpeed, 1.8f);
                transform.localScale = Vector3.one * 1.5f;
                SetTint(new Color(0.4f, 0.2f, 0.5f)); // Dark Purple armor tint
                break;
            case ZombieType.Crawler:
                moveSpeed = Mathf.Max(moveSpeed, 3.6f);
                transform.localScale = new Vector3(1.2f, 0.55f, 1.2f);
                SetTint(new Color(0.1f, 0.65f, 0.65f)); // Dark Cyan tint
                break;
            case ZombieType.Standard:
            default:
                transform.localScale = Vector3.one * 1.05f;
                SetTint(new Color(0.2f, 0.55f, 0.3f)); // Undead Green tint
                break;
        }
    }

    private void SetTint(Color color)
    {
        Renderer[] renderers = GetComponentsInChildren<Renderer>();
        foreach (Renderer r in renderers)
        {
            if (r != null && r.material != null && r.material.HasProperty("_Color"))
            {
                r.material.color = Color.Lerp(r.material.color, color, 0.6f);
            }
        }
    }

    private void Update()
    {
        if (player == null || playerHealth == null)
            return;

        // Stop the zombie completely when the player dies
        if (playerHealth.IsDead)
            return;

        // Calculate direction toward player
        Vector3 direction = player.position - transform.position;
        direction.y = 0f;

        float distance = direction.magnitude;

        // Player is outside detection range
        if (distance > detectionRange)
            return;

        // Player is close enough to attack
        if (distance <= attackRange)
        {
            Attack();
            return;
        }

        // Move toward player
        Vector3 moveDirection = direction.normalized;
        transform.position += moveDirection * moveSpeed * Time.deltaTime;

        // Smoothly face the player
        if (moveDirection.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(moveDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * 10f);
        }
    }

    private void Attack()
    {
        if (playerHealth == null || playerHealth.IsDead)
            return;

        if (Time.time < nextAttackTime)
            return;

        nextAttackTime = Time.time + attackCooldown;
        StartCoroutine(TelegraphedAttackRoutine());
    }

    private IEnumerator TelegraphedAttackRoutine()
    {
        // Trigger procedural arm lunge attack animation
        GetComponent<HumanoidZombieBuilder>()?.TriggerAttack();

        // Brief telegraph visual warning
        SetTint(Color.yellow);
        yield return new WaitForSeconds(0.25f);

        if (playerHealth != null && !playerHealth.IsDead)
        {
            float distance = Vector3.Distance(transform.position, player.position);
            if (distance <= attackRange * 1.3f)
            {
                playerHealth.TakeDamage(attackDamage);
            }
        }

        ApplyVariantAppearance();
    }
}