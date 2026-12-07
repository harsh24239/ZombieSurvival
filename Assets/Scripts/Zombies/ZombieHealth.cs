using System;
using System.Collections;
using UnityEngine;

public class ZombieHealth : MonoBehaviour, IDamageable
{
    [SerializeField] private float maxHealth = 100f;
    [SerializeField] private int scoreValue = 100;

    private float currentHealth;
    private bool isDead;
    private Renderer[] renderers;
    private Color[] originalColors;
    private Coroutine flashCoroutine;

    public static event Action<ZombieHealth, bool> OnZombieHitGlobal;
    public event Action<ZombieHealth> OnDied;
    public event Action OnHit;

    public float MaxHealth => maxHealth;
    public float CurrentHealth => currentHealth;
    public bool IsDead => isDead;
    public int ScoreValue => scoreValue;
    public Vector3 LastHitDirection { get; private set; }

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    private void CacheRenderers()
    {
        renderers = GetComponentsInChildren<Renderer>();
        if (renderers != null && renderers.Length > 0)
        {
            originalColors = new Color[renderers.Length];
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i].material != null && renderers[i].material.HasProperty("_Color"))
                {
                    originalColors[i] = renderers[i].material.color;
                }
            }
        }
    }

    public void Initialize(float healthMultiplier, int score)
    {
        maxHealth *= healthMultiplier;
        currentHealth = maxHealth;
        scoreValue = score;
    }

    public void TakeDamage(float damage)
    {
        TakeDamage(damage, false, Vector3.zero);
    }

    public void TakeDamage(float damage, bool isHeadshot, Vector3 hitDirection)
    {
        if (isDead)
            return;

        float finalDamage = isHeadshot ? damage * 2.5f : damage;
        currentHealth -= finalDamage;
        LastHitDirection = hitDirection;
        OnHit?.Invoke();
        OnZombieHitGlobal?.Invoke(this, isHeadshot);

        bool animated = GetComponentInChildren<AnimatedZombieController>() != null;
        if (!animated) TriggerHitFlash();
        FloatingDamageText.Spawn(transform.position, finalDamage, isHeadshot);
        if (TryGetComponent(out HumanoidZombieBuilder builder)) builder.TriggerHitFlinch();

        // Apply hit knockback
        if (hitDirection != Vector3.zero && !animated)
        {
            transform.position += hitDirection.normalized * (isHeadshot ? 0.35f : 0.15f);
        }

        Debug.Log($"Zombie took {finalDamage} damage (Headshot: {isHeadshot}). Health: {currentHealth}");

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    private void TriggerHitFlash()
    {
        if (renderers == null) CacheRenderers();
        if (renderers == null || renderers.Length == 0) return;

        if (flashCoroutine != null)
        {
            StopCoroutine(flashCoroutine);
        }
        flashCoroutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].material.HasProperty("_Color"))
            {
                renderers[i].material.color = Color.red;
            }
        }

        yield return new WaitForSeconds(0.1f);

        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] != null && renderers[i].material.HasProperty("_Color"))
            {
                renderers[i].material.color = originalColors[i];
            }
        }
    }

    private void Die()
    {
        if (isDead)
            return;

        isDead = true;
        OnDied?.Invoke(this);

        Debug.Log("Zombie died");

        AnimatedZombieController animCtrl = GetComponentInChildren<AnimatedZombieController>();
        if (animCtrl == null)
        {
            Destroy(gameObject);
        }
    }
}