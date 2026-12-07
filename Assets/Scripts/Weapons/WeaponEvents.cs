using UnityEngine;

/// <summary>
/// Shared static event bus for all weapons.
/// Weapons fire these instead of their own static events.
/// HUD components subscribe here — not to a specific weapon class.
/// </summary>
public static class WeaponEvents
{
    // (currentAmmo, maxAmmo)
    public static event System.Action<int, int> OnAmmoChanged;
    // true = reloading started, false = reload complete
    public static event System.Action<bool> OnReloadStatusChanged;
    // world-space hit point
    public static event System.Action<Vector3> OnHitTarget;
    // true = ADS/aiming, false = hip-fire
    public static event System.Action<bool> OnAimStateChanged;
    // headshot confirmed
    public static event System.Action OnHeadshotHit;
    public static event System.Action OnShotFired;
    // name of newly active weapon
    public static event System.Action<string> OnWeaponSwitched;

    public static void InvokeAmmoChanged(int cur, int max)       => OnAmmoChanged?.Invoke(cur, max);
    public static void InvokeReloadStatus(bool reloading)        => OnReloadStatusChanged?.Invoke(reloading);
    public static void InvokeHitTarget(Vector3 point)            => OnHitTarget?.Invoke(point);
    public static void InvokeAimState(bool aiming)               => OnAimStateChanged?.Invoke(aiming);
    public static void InvokeShot()                              => OnShotFired?.Invoke();
    public static void InvokeHeadshot()                          => OnHeadshotHit?.Invoke();
    public static void InvokeWeaponSwitched(string weaponName)   => OnWeaponSwitched?.Invoke(weaponName);
}
