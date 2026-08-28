using System;
using UnityEngine;

/// <summary>Owns player health state without coupling it to UI, weapons, or gameplay managers.</summary>
public sealed class PlayerHealth : MonoBehaviour
{
    [SerializeField, Min(1f)] private float maxHealth = 100f;
    [SerializeField, Min(0f)] private float currentHealth = 100f;

    /// <summary>Raised once when health reaches zero.</summary>
    public event Action Death;

    /// <summary>Raised whenever this player takes damage with the amount taken.</summary>
    public event Action<float> DamageTaken;

    /// <summary>Static event raised whenever any player instance takes damage.</summary>
    public static event Action<float> OnAnyDamageTaken;

    /// <summary>Gets the configured maximum health.</summary>
    public float MaxHealth => maxHealth;

    /// <summary>Gets the current health value.</summary>
    public float CurrentHealth => currentHealth;

    /// <summary>Gets whether the player has no remaining health.</summary>
    public bool IsDead => currentHealth <= 0f;

    private void Awake()
    {
        maxHealth = Mathf.Max(1f, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0f, maxHealth);
    }

    /// <summary>Reduces health and raises Death once when health reaches zero.</summary>
    public void TakeDamage(float amount)
    {
        if (IsDead || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Max(0f, currentHealth - amount);
        DamageTaken?.Invoke(amount);
        OnAnyDamageTaken?.Invoke(amount);

        if (IsDead)
        {
            Death?.Invoke();
        }
    }

    /// <summary>Restores health without exceeding maxHealth.</summary>
    public void Heal(float amount)
    {
        if (IsDead || amount <= 0f)
        {
            return;
        }

        currentHealth = Mathf.Min(maxHealth, currentHealth + amount);
    }
}
