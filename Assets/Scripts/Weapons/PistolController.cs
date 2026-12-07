using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

/// <summary>
/// Handles hitscan firing for the placeholder first-person pistol.
/// </summary>
public sealed class PistolController : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Camera used as the raycast origin and forward direction. Defaults to Camera.main if not assigned.")]
    [SerializeField] private Camera playerCamera;

    [Tooltip("Barrel exit point. Used as the muzzle flash position and tracer start point.")]
    [SerializeField] private Transform muzzle;

    [Header("Firing")]
    [SerializeField, Min(0.1f)] private float maxRange = 100f;
    [SerializeField, Min(0.1f)] private float shotsPerSecond = 3f;
    [SerializeField] private LayerMask hittableLayers = ~0;

    [Tooltip("Damage applied to any hit object implementing IDamageable.")]
    [SerializeField, Min(0f)] private float damage = 25f;

    [Header("Ammo")]
    [SerializeField, Min(1)] private int magazineSize = 12;
    [SerializeField, Min(0.01f)] private float reloadDuration = 1.5f;

    [Header("Visual Feedback")]
    [SerializeField] private string impactTargetRootName = "TargetDummy";
    [SerializeField, Min(0.01f)] private float muzzleFlashDuration = 0.07f;
    [SerializeField, Min(0.01f)] private float tracerDuration = 0.045f;
    [SerializeField, Min(0.01f)] private float impactEffectDuration = 0.1f;

    private const float DebugRayDuration = 0.1f;
    private const float MuzzleFlashScale = 0.045f;
    private const float TracerWidth = 0.015f;
    private const float ImpactEffectScale = 0.16f;

    private float secondsBetweenShots;
    private float nextAllowedFireTime;

    private int currentAmmo;
    private bool isReloading;
    private float reloadEndTime;

    private Material muzzleFlashMaterial;
    private Material tracerMaterial;
    private Material impactEffectMaterial;

    private PlayerHealth playerHealth;
    private CameraController cameraController;
    private bool isAiming;

    public static event System.Action<int, int> OnAmmoChanged;
    public static event System.Action<bool> OnReloadStatusChanged;
    public static event System.Action<Vector3> OnHitTarget;
    public static event System.Action<bool> OnAimStateChanged;
    public static event System.Action OnHeadshotHit;

    public int CurrentAmmo => currentAmmo;
    public int MagazineSize => magazineSize;
    public bool IsReloading => isReloading;
    public bool IsAiming => isAiming;

    private void Awake()
    {
        if (playerCamera == null)
        {
            playerCamera = Camera.main;
        }

        playerHealth = FindAnyObjectByType<PlayerHealth>();
        cameraController = FindAnyObjectByType<CameraController>();

        RecalculateFireInterval();
        CreateRuntimeMaterials();

        currentAmmo = magazineSize;
    }

    private void OnEnable()
    {
        PublishState();
    }

    public void SetViewModelMuzzle(Transform muzzleTransform) => muzzle = muzzleTransform;

    public void PublishState()
    {
        OnAmmoChanged?.Invoke(currentAmmo, magazineSize);
        WeaponEvents.InvokeAmmoChanged(currentAmmo, magazineSize);
        OnReloadStatusChanged?.Invoke(isReloading);
        WeaponEvents.InvokeReloadStatus(isReloading);
    }

    private void OnDisable()
    {
        if (laserLine != null) laserLine.enabled = false;
        if (!isAiming) return;
        isAiming = false;
        if (cameraController != null) cameraController.SetAiming(false);
        OnAimStateChanged?.Invoke(false);
        WeaponEvents.InvokeAimState(false);
    }

    private void OnDestroy()
    {
        if (laserLine != null) Destroy(laserLine.gameObject);
        Destroy(muzzleFlashMaterial);
        Destroy(tracerMaterial);
        Destroy(impactEffectMaterial);
    }

    private void OnValidate()
    {
        RecalculateFireInterval();
    }

    private LineRenderer laserLine;

    private void UpdateLaserSight()
    {
        if (!isAiming || playerCamera == null)
        {
            if (laserLine != null) laserLine.enabled = false;
            return;
        }

        if (laserLine == null)
        {
            GameObject laserObj = new GameObject("LaserSight_FX");
            laserLine = laserObj.AddComponent<LineRenderer>();
            laserLine.material = tracerMaterial;
            laserLine.startWidth = 0.015f;
            laserLine.endWidth = 0.005f;
            laserLine.startColor = Color.red;
            laserLine.endColor = new Color(1f, 0f, 0f, 0.4f);
            laserLine.positionCount = 2;
        }

        laserLine.enabled = true;
        Vector3 startPos = muzzle != null ? muzzle.position : playerCamera.transform.position + playerCamera.transform.right * 0.2f - playerCamera.transform.up * 0.15f;
        Vector3 dir = playerCamera.transform.forward;

        Vector3 endPos = startPos + dir * maxRange;
        if (Physics.Raycast(startPos, dir, out RaycastHit hit, maxRange))
        {
            endPos = hit.point;
        }

        laserLine.SetPosition(0, startPos);
        laserLine.SetPosition(1, endPos);
    }

    private void Update()
    {
        if (Time.timeScale == 0f)
        {
            if (laserLine != null) laserLine.enabled = false;
            return;
        }

        if (IsPointerOverUI())
        {
            if (laserLine != null) laserLine.enabled = false;
            return;
        }

        if (playerHealth != null && playerHealth.IsDead)
        {
            if (laserLine != null) laserLine.enabled = false;
            return;
        }

        // Aim Down Sights (ADS)
        bool aimPressed = Mouse.current != null && Mouse.current.rightButton.isPressed;
        if (aimPressed != isAiming)
        {
            isAiming = aimPressed;
            if (cameraController != null)
            {
                cameraController.SetAiming(isAiming);
            }
            OnAimStateChanged?.Invoke(isAiming);
            WeaponEvents.InvokeAimState(isAiming);
        }

        UpdateLaserSight();

        if (IsReloadPressed())
        {
            TryStartReload();
        }

        if (isReloading && Time.time >= reloadEndTime)
        {   
            FinishReload();
        }

        if (IsFirePressed() && CanFire())
        {
            Fire();
        }
    }

    /// <summary>
    /// Returns true when the mouse pointer is currently over a UI element.
    /// This prevents UI button clicks from also firing the pistol.
    /// </summary>
    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null)
        {
            return false;
        }

        return EventSystem.current.IsPointerOverGameObject();
    }

    private bool IsReloadPressed()
    {
        return Keyboard.current != null &&
               Keyboard.current.rKey.wasPressedThisFrame;
    }

    private void TryStartReload()
    {
        if (isReloading || currentAmmo == magazineSize)
        {
            return;
        }

        isReloading = true;
        reloadEndTime = Time.time + reloadDuration;

        OnReloadStatusChanged?.Invoke(true);
        WeaponEvents.InvokeReloadStatus(true);
        Debug.Log("Pistol reloading...");
    }

    private void FinishReload()
    {
        isReloading = false;
        currentAmmo = magazineSize;

        OnReloadStatusChanged?.Invoke(false);
        OnAmmoChanged?.Invoke(currentAmmo, magazineSize);
        WeaponEvents.InvokeReloadStatus(false);
        WeaponEvents.InvokeAmmoChanged(currentAmmo, magazineSize);
        Debug.Log("Pistol reload complete");
    }

    private bool IsFirePressed()
    {
        return Mouse.current != null &&
               Mouse.current.leftButton.wasPressedThisFrame;
    }

    private bool CanFire()
    {
        if (isReloading || currentAmmo <= 0)
        {
            return false;
        }

        return Time.time >= nextAllowedFireTime;
    }

    private void Fire()
    {
        if (playerHealth != null && playerHealth.IsDead)
        {
            return;
        }

        if (IsPointerOverUI())
        {
            return;
        }

        nextAllowedFireTime = Time.time + secondsBetweenShots;
        currentAmmo--;
        WeaponEvents.InvokeShot();

        OnAmmoChanged?.Invoke(currentAmmo, magazineSize);
        WeaponEvents.InvokeAmmoChanged(currentAmmo, magazineSize);

        if (playerCamera == null)
        {
            Debug.LogWarning("PistolController: no camera assigned or found, cannot fire.");
            return;
        }

        // Use ViewportPointToRay so aim EXACTLY matches crosshair centre
        Ray aimRay  = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        Vector3 origin    = aimRay.origin;
        Vector3 direction = aimRay.direction;

        Debug.DrawRay(origin, direction * maxRange, Color.red, DebugRayDuration);

        // Forgiving Hitscan: Primary Raycast, Fallback SphereCast for player accessibility
        bool didHit = Physics.Raycast(
            origin,
            direction,
            out RaycastHit hit,
            maxRange,
            hittableLayers,
            QueryTriggerInteraction.Ignore
        );

        if (!didHit)
        {
            didHit = Physics.SphereCast(
                origin,
                0.40f,  // generous radius so zombies are easier to hit
                direction,
                out hit,
                maxRange,
                hittableLayers,
                QueryTriggerInteraction.Ignore
            );
        }

        Vector3 tracerEndPoint = didHit ? hit.point : origin + (direction * maxRange);

        SpawnMuzzleFlash();
        SpawnTracer(tracerEndPoint);

        if (didHit)
        {
            Debug.Log($"Pistol hit: {hit.collider.gameObject.name}");

            bool isHeadshot = CheckHeadshot(hit);
            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable == null)
            {
                damageable = hit.collider.GetComponent<IDamageable>();
            }
            if (damageable == null)
            {
                damageable = hit.collider.GetComponentInChildren<IDamageable>();
            }

            if (damageable != null)
            {
                if (isHeadshot)
                {
                    OnHeadshotHit?.Invoke();
                    WeaponEvents.InvokeHeadshot();
                }

                WeaponEvents.InvokeHitTarget(hit.point);
                OnHitTarget?.Invoke(hit.point);

                if (damageable is ZombieHealth zombieHealth)
                {
                    zombieHealth.TakeDamage(damage, isHeadshot, direction);
                }
                else
                {
                    damageable.TakeDamage(damage * (isHeadshot ? 2.5f : 1f));
                }

                SpawnImpactEffect(hit.point, hit.normal);
            }
            else if (hit.collider.transform.root.name == impactTargetRootName)
            {
                SpawnImpactEffect(hit.point, hit.normal);
            }
        }
        else
        {
            Debug.Log("Pistol missed");
        }
    }

    private bool CheckHeadshot(RaycastHit hit)
    {
        if (hit.collider == null) return false;

        string colName = hit.collider.gameObject.name.ToLower();
        if (colName.Contains("head")) return true;

        Bounds bounds = hit.collider.bounds;
        float hitHeightRatio = (hit.point.y - bounds.min.y) / Mathf.Max(bounds.size.y, 0.001f);
        return hitHeightRatio >= 0.72f;
    }

    private void RecalculateFireInterval()
    {
        secondsBetweenShots =
            1f / Mathf.Max(shotsPerSecond, 0.01f);
    }

    private void CreateRuntimeMaterials()
    {
        Shader unlitShader =
            Shader.Find("Universal Render Pipeline/Unlit");

        muzzleFlashMaterial =
            new Material(unlitShader)
            {
                color = new Color(1f, 0.92f, 0.55f, 1f)
            };

        tracerMaterial =
            new Material(unlitShader)
            {
                color = new Color(1f, 0.85f, 0.4f, 1f)
            };

        impactEffectMaterial =
            new Material(unlitShader)
            {
                color = new Color(1f, 0.55f, 0.15f, 1f)
            };
    }

    private void SpawnMuzzleFlash()
    {
        if (muzzle == null)
        {
            return;
        }

        GameObject flash =
            GameObject.CreatePrimitive(
                PrimitiveType.Sphere
            );

        flash.name = "MuzzleFlash_FX";

        Destroy(
            flash.GetComponent<Collider>()
        );

        flash.transform.SetPositionAndRotation(
            muzzle.position,
            muzzle.rotation
        );

        flash.transform.localScale =
            Vector3.one * MuzzleFlashScale;

        MeshRenderer renderer =
            flash.GetComponent<MeshRenderer>();

        renderer.sharedMaterial =
            muzzleFlashMaterial;

        renderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;

        renderer.receiveShadows = false;

        Light flashLight =
            flash.AddComponent<Light>();

        flashLight.type =
            LightType.Point;

        flashLight.color =
            new Color(1f, 0.85f, 0.5f);

        flashLight.intensity = 2.2f;
        flashLight.range = 1.8f;

        Destroy(
            flash,
            muzzleFlashDuration
        );
    }

    private void SpawnTracer(Vector3 endPoint)
    {
        Vector3 startPoint =
            muzzle != null
                ? muzzle.position
                : playerCamera.transform.position;

        GameObject tracer =
            new GameObject("BulletTracer_FX");

        LineRenderer line =
            tracer.AddComponent<LineRenderer>();

        line.material = tracerMaterial;
        line.useWorldSpace = true;
        line.positionCount = 2;

        line.SetPosition(0, startPoint);
        line.SetPosition(1, endPoint);

        line.startWidth = TracerWidth;
        line.endWidth = TracerWidth;

        line.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;

        line.receiveShadows = false;
        line.numCapVertices = 4;

        Destroy(
            tracer,
            tracerDuration
        );
    }

    private void SpawnImpactEffect(
        Vector3 position,
        Vector3 normal)
    {
        GameObject impact =
            GameObject.CreatePrimitive(
                PrimitiveType.Sphere
            );

        impact.name = "ImpactEffect_FX";

        Destroy(
            impact.GetComponent<Collider>()
        );

        impact.transform.position = position;

        impact.transform.rotation =
            Quaternion.LookRotation(normal);

        impact.transform.localScale =
            Vector3.one * ImpactEffectScale;

        MeshRenderer renderer =
            impact.GetComponent<MeshRenderer>();

        renderer.sharedMaterial =
            impactEffectMaterial;

        renderer.shadowCastingMode =
            UnityEngine.Rendering.ShadowCastingMode.Off;

        renderer.receiveShadows = false;

        Destroy(
            impact,
            impactEffectDuration
        );
    }
}