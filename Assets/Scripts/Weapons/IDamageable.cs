/// <summary>
/// Implemented by any object that can receive hitscan/projectile damage.
/// Keeping this generic lets weapon scripts (e.g. <see cref="PistolController"/>)
/// deal damage without knowing the concrete target type (target dummy, zombie, etc.).
/// </summary>
public interface IDamageable
{
    /// <summary>Applies the given amount of damage to the implementing object.</summary>
    void TakeDamage(float damage);
}
