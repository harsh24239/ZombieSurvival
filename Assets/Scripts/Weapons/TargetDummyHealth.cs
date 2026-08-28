using UnityEngine;

/// <summary>
/// Basic health for the raycast-testing target dummy. Deliberately minimal
/// (Phase 5.1): no regeneration, hit zones, or respawn logic yet — just
/// enough to prove the pistol's generic <see cref="IDamageable"/> pipeline.
/// </summary>
public sealed class TargetDummyHealth : MonoBehaviour, IDamageable
{
    [SerializeField, Min(1f)] private float maxHealth = 100f;

    private float currentHealth;
    private bool isDead;

    private void Awake()
    {
        currentHealth = maxHealth;
    }

    /// <summary>Applies damage unless the dummy is already dead, then logs the result.</summary>
    public void TakeDamage(float damage)
    {
        if (isDead)
        {
            return;
        }

        currentHealth = Mathf.Max(currentHealth - damage, 0f);
        Debug.Log($"TargetDummy took {damage} damage, {currentHealth} health remaining");

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    private void Die()
    {
        isDead = true;
        Debug.Log("TargetDummy died");
        gameObject.SetActive(false);
    }
}
