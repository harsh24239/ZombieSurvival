using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Shotgun: 6 shells, 8-pellet spread cone, high close-range damage, slow reload.
/// Controls: Left-Click fires, R reloads, Right-Click ADS (tighter spread).
/// Fires WeaponEvents so the HUD always shows the active weapon's ammo.
/// </summary>
public class ShotgunController : MonoBehaviour
{
    // ── Config ────────────────────────────────────────────────────
    [Header("Firing")]
    [SerializeField] private int   pelletsPerShot  = 8;
    [SerializeField] private float damagePerPellet = 18f;
    [SerializeField] private float maxRange        = 28f;
    [SerializeField] private float spreadAngle     = 5.5f;   // degrees per pellet, hip
    [SerializeField] private float adsSpreadAngle  = 2.0f;   // tighter when ADS
    [SerializeField] private float fireInterval    = 0.85f;

    [Header("Ammo")]
    [SerializeField] private int   shellsInMag     = 6;
    [SerializeField] private float reloadTime      = 2.8f;

    // ── State ─────────────────────────────────────────────────────
    private int   currentShells;
    private bool  isReloading;
    private float reloadEndTime;
    private float nextFireTime;
    private bool  isAiming;

    private Transform muzzle;
    private Camera playerCamera;
    private PlayerHealth playerHealth;
    private CameraController camCtrl;

    // ── Materials ─────────────────────────────────────────────────
    private Material flashMat, tracerMat, impactMat;

    private void Awake()
    {
        playerCamera = Camera.main;
        muzzle = transform.Find("Muzzle");
        playerHealth = FindAnyObjectByType<PlayerHealth>();
        camCtrl      = FindAnyObjectByType<CameraController>();
        currentShells = shellsInMag;
        CreateMaterials();
    }

    private void OnEnable()
    {
        WeaponEvents.InvokeAmmoChanged(currentShells, shellsInMag);
        WeaponEvents.InvokeReloadStatus(isReloading);
        isAiming = false;
    }

    private void OnDisable()
    {
        if (!isAiming) return;
        isAiming = false;
        if (camCtrl != null) camCtrl.SetAiming(false);
        WeaponEvents.InvokeAimState(false);
    }

    private void OnDestroy()
    {
        Destroy(flashMat);
        Destroy(tracerMat);
        Destroy(impactMat);
    }

    private void Update()
    {
        if (playerHealth != null && playerHealth.IsDead) return;
        if (Time.timeScale == 0f) return;

        // ADS
        bool aimPress = Mouse.current != null && Mouse.current.rightButton.isPressed;
        if (aimPress != isAiming)
        {
            isAiming = aimPress;
            camCtrl?.SetAiming(isAiming);
            WeaponEvents.InvokeAimState(isAiming);
        }

        // Reload
        if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            TryReload();

        if (isReloading && Time.time >= reloadEndTime)
            FinishReload();

        // Fire
        bool firePress = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        if (firePress && !isReloading && currentShells > 0 && Time.time >= nextFireTime)
            Fire();
    }

    private void Fire()
    {
        nextFireTime = Time.time + fireInterval;
        currentShells--;
        WeaponEvents.InvokeShot();
        WeaponEvents.InvokeAmmoChanged(currentShells, shellsInMag);

        if (playerCamera == null) return;

        SpawnFlash();
        float activeSpread = isAiming ? adsSpreadAngle : spreadAngle;

        for (int i = 0; i < pelletsPerShot; i++)
        {
            // Spread direction in view space
            float yaw   = Random.Range(-activeSpread, activeSpread);
            float pitch = Random.Range(-activeSpread, activeSpread);
            Ray   ray   = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            Vector3 dir = Quaternion.Euler(pitch, yaw, 0f) * ray.direction;

            bool hit = Physics.Raycast(ray.origin, dir, out RaycastHit rh, maxRange, ~0, QueryTriggerInteraction.Ignore);
            if (!hit)
                hit = Physics.SphereCast(ray.origin, 0.18f, dir, out rh, maxRange, ~0, QueryTriggerInteraction.Ignore);

            Vector3 end = hit ? rh.point : ray.origin + dir * maxRange;
            SpawnTracer(ray.origin, end);

            if (hit)
            {
                bool headshot = IsHeadshot(rh);
                ApplyDamage(rh, damagePerPellet, headshot, dir);
                if (i == 0) SpawnImpact(rh.point, rh.normal);
            }
        }

        if (currentShells == 0) TryReload();
    }

    private void TryReload()
    {
        if (isReloading || currentShells == shellsInMag) return;
        isReloading   = true;
        reloadEndTime = Time.time + reloadTime;
        WeaponEvents.InvokeReloadStatus(true);
    }

    private void FinishReload()
    {
        isReloading   = false;
        currentShells = shellsInMag;
        WeaponEvents.InvokeReloadStatus(false);
        WeaponEvents.InvokeAmmoChanged(currentShells, shellsInMag);
    }

    // ── Damage helper ─────────────────────────────────────────────
    private void ApplyDamage(RaycastHit rh, float dmg, bool headshot, Vector3 dir)
    {
        IDamageable d = rh.collider.GetComponentInParent<IDamageable>()
                     ?? rh.collider.GetComponent<IDamageable>()
                     ?? rh.collider.GetComponentInChildren<IDamageable>();
        if (d == null) return;

        if (headshot) WeaponEvents.InvokeHeadshot();
        WeaponEvents.InvokeHitTarget(rh.point);

        if (d is ZombieHealth zh)
            zh.TakeDamage(dmg, headshot, dir);
        else
            d.TakeDamage(dmg * (headshot ? 2.5f : 1f));
    }

    private bool IsHeadshot(RaycastHit rh)
    {
        string n = rh.collider.gameObject.name.ToLower();
        if (n.Contains("head")) return true;
        Bounds b = rh.collider.bounds;
        return b.size.y > 0.01f && (rh.point.y - b.min.y) / b.size.y >= 0.72f;
    }

    // ── VFX ───────────────────────────────────────────────────────
    private void SpawnFlash()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "SG_Flash";
        Destroy(go.GetComponent<Collider>());
        if (muzzle != null)
            go.transform.position = muzzle.position;
        else if (playerCamera != null)
            go.transform.position = playerCamera.transform.position
                                  + playerCamera.transform.forward * 0.5f
                                  + playerCamera.transform.right   * 0.15f
                                  - playerCamera.transform.up      * 0.12f;
        go.transform.localScale = Vector3.one * 0.06f;
        go.GetComponent<Renderer>().sharedMaterial = flashMat;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point; l.intensity = 2.5f; l.range = 2f;
        l.color = new Color(1f, 0.82f, 0.4f);
        Destroy(go, 0.06f);
    }

    private void SpawnTracer(Vector3 from, Vector3 to)
    {
        GameObject go = new GameObject("SG_Tracer");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.material = tracerMat;
        lr.useWorldSpace = true;
        lr.positionCount = 2;
        lr.SetPosition(0, from); lr.SetPosition(1, to);
        lr.startWidth = lr.endWidth = 0.012f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(go, 0.04f);
    }

    private void SpawnImpact(Vector3 pos, Vector3 normal)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "SG_Impact";
        Destroy(go.GetComponent<Collider>());
        go.transform.position   = pos;
        go.transform.localScale = Vector3.one * 0.22f;
        go.GetComponent<Renderer>().sharedMaterial = impactMat;
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(go, 0.10f);
    }

    private void CreateMaterials()
    {
        Shader u = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        flashMat  = new Material(u) { color = new Color(1f,0.90f,0.50f) };
        tracerMat = new Material(u) { color = new Color(1f,0.78f,0.30f) };
        impactMat = new Material(u) { color = new Color(1f,0.48f,0.10f) };
    }
}
