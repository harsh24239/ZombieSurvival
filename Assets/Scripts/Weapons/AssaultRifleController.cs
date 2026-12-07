using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Assault Rifle: 30-round mag, full-auto (hold left mouse), medium damage, fast fire rate.
/// Right-click = ADS (reduces FOV and tightens spread slightly).
/// Fires WeaponEvents so the HUD stays in sync.
/// </summary>
public class AssaultRifleController : MonoBehaviour
{
    [Header("Firing")]
    [SerializeField] private float damage        = 22f;
    [SerializeField] private float maxRange      = 90f;
    [SerializeField] private float fireRate      = 600f;   // RPM → autoFire
    [SerializeField] private float hipSpread     = 1.8f;   // degrees
    [SerializeField] private float adsSpread     = 0.4f;

    [Header("Ammo")]
    [SerializeField] private int   magazineSize  = 30;
    [SerializeField] private float reloadTime    = 2.2f;

    // ── State ──────────────────────────────────────────────────────
    private int   currentAmmo;
    private bool  isReloading;
    private float reloadEndTime;
    private float nextFireTime;
    private bool  isFiring;    // left mouse held
    private bool  isAiming;

    private Transform muzzle;
    private Camera         playerCamera;
    private PlayerHealth   playerHealth;
    private CameraController camCtrl;

    // ── Materials ─────────────────────────────────────────────────
    private Material flashMat, tracerMat, impactMat;

    private void Awake()
    {
        playerCamera = Camera.main;
        muzzle = transform.Find("Muzzle");
        playerHealth = FindAnyObjectByType<PlayerHealth>();
        camCtrl      = FindAnyObjectByType<CameraController>();
        currentAmmo  = magazineSize;
        CreateMaterials();
    }

    private void OnEnable()
    {
        WeaponEvents.InvokeAmmoChanged(currentAmmo, magazineSize);
        WeaponEvents.InvokeReloadStatus(isReloading);
        isAiming  = false;
        isFiring  = false;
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

        // ADS toggle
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

        // Full-auto fire (hold left mouse)
        isFiring = Mouse.current != null && Mouse.current.leftButton.isPressed;
        if (isFiring && !isReloading && currentAmmo > 0 && Time.time >= nextFireTime)
            Fire();
    }

    private void Fire()
    {
        float interval = 60f / Mathf.Max(fireRate, 1f);
        nextFireTime = Time.time + interval;
        currentAmmo--;
        WeaponEvents.InvokeShot();
        WeaponEvents.InvokeAmmoChanged(currentAmmo, magazineSize);

        if (playerCamera == null) return;

        SpawnFlash();

        float spread = isAiming ? adsSpread : hipSpread;
        Ray   ray    = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 dir  = Quaternion.Euler(
            Random.Range(-spread, spread),
            Random.Range(-spread, spread), 0f) * ray.direction;

        bool hit = Physics.Raycast(ray.origin, dir, out RaycastHit rh, maxRange, ~0, QueryTriggerInteraction.Ignore);

        Vector3 end = hit ? rh.point : ray.origin + dir * maxRange;
        SpawnTracer(ray.origin, end);

        if (hit)
        {
            bool hs = IsHeadshot(rh);
            ApplyDamage(rh, damage, hs, dir);
            SpawnImpact(rh.point, rh.normal);
        }

        if (currentAmmo == 0) TryReload();
    }

    private void TryReload()
    {
        if (isReloading || currentAmmo == magazineSize) return;
        isReloading   = true;
        reloadEndTime = Time.time + reloadTime;
        WeaponEvents.InvokeReloadStatus(true);
    }

    private void FinishReload()
    {
        isReloading = false;
        currentAmmo = magazineSize;
        WeaponEvents.InvokeReloadStatus(false);
        WeaponEvents.InvokeAmmoChanged(currentAmmo, magazineSize);
    }

    private void ApplyDamage(RaycastHit rh, float dmg, bool headshot, Vector3 dir)
    {
        IDamageable d = rh.collider.GetComponentInParent<IDamageable>()
                     ?? rh.collider.GetComponent<IDamageable>()
                     ?? rh.collider.GetComponentInChildren<IDamageable>();
        if (d == null) return;

        if (headshot) WeaponEvents.InvokeHeadshot();
        WeaponEvents.InvokeHitTarget(rh.point);

        if (d is ZombieHealth zh) zh.TakeDamage(dmg, headshot, dir);
        else                      d.TakeDamage(dmg * (headshot ? 2.5f : 1f));
    }

    private bool IsHeadshot(RaycastHit rh)
    {
        if (rh.collider.gameObject.name.ToLower().Contains("head")) return true;
        Bounds b = rh.collider.bounds;
        return b.size.y > 0.01f && (rh.point.y - b.min.y) / b.size.y >= 0.72f;
    }

    private void SpawnFlash()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "AR_Flash";
        Destroy(go.GetComponent<Collider>());
        if (muzzle != null)
            go.transform.position = muzzle.position;
        else if (playerCamera != null)
            go.transform.position = playerCamera.transform.position
                                  + playerCamera.transform.forward * 0.6f
                                  + playerCamera.transform.right   * 0.12f
                                  - playerCamera.transform.up      * 0.10f;
        go.transform.localScale = Vector3.one * 0.09f;
        go.GetComponent<Renderer>().sharedMaterial = flashMat;
        Light l = go.AddComponent<Light>();
        l.type = LightType.Point; l.intensity = 6f; l.range = 3.5f;
        l.color = new Color(1f, 0.85f, 0.45f);
        Destroy(go, 0.055f);
    }

    private void SpawnTracer(Vector3 from, Vector3 to)
    {
        GameObject go = new GameObject("AR_Tracer");
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.material = tracerMat; lr.useWorldSpace = true; lr.positionCount = 2;
        lr.SetPosition(0, from); lr.SetPosition(1, to);
        lr.startWidth = lr.endWidth = 0.010f;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(go, 0.04f);
    }

    private void SpawnImpact(Vector3 pos, Vector3 normal)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.name = "AR_Impact";
        Destroy(go.GetComponent<Collider>());
        go.transform.position   = pos;
        go.transform.localScale = Vector3.one * 0.14f;
        go.GetComponent<Renderer>().sharedMaterial = impactMat;
        go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        Destroy(go, 0.09f);
    }

    private void CreateMaterials()
    {
        Shader u = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        flashMat  = new Material(u) { color = new Color(1f, 0.92f, 0.55f) };
        tracerMat = new Material(u) { color = new Color(0.9f, 0.95f, 1.0f) };
        impactMat = new Material(u) { color = new Color(1f, 0.55f, 0.15f) };
    }
}
