using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Sets up and controls AAA horror post-processing effects in URP:
///   - Bloom: Glowing red zombie eyes, muzzle flashes, burn barrels, and windows.
///   - Vignette: Dark cinematic edge vignette with dynamic blood-pulse on damage.
///   - Color Adjustments: Desaturated, sinister cold-teal horror color grading with rich contrast.
///   - ACES Tonemapping: High dynamic range filmic curve.
///   - Film Grain: Gritty 35mm horror movie aesthetic.
///   - Chromatic Aberration: Optic lens distortion around periphery and on impact flinch.
///   - Motion Blur: Smooth cinematic camera turns.
///   - Split Toning / Shadows: Cold abyssal shadows with eerie amber highlights.
///   - Dynamic Reactions: Low-health heartbeat pulse, ADS focus zoom, damage screen shock.
/// </summary>
public class HorrorPostProcessing : MonoBehaviour
{
    public static HorrorPostProcessing Instance { get; private set; }

    [Header("Global Volume Settings")]
    [SerializeField] private bool isGlobal = true;
    [SerializeField] private float priority = 100f;

    [Header("Baseline Horror Look")]
    [Range(0f, 3f)]    [SerializeField] private float baseBloomIntensity = 0.45f;
    [Range(0f, 1f)]    [SerializeField] private float baseVignetteIntensity = 0.18f;
    [Range(-50f, 50f)] [SerializeField] private float baseSaturation = -2f;
    [Range(0f, 60f)]   [SerializeField] private float baseContrast = 8f;
    [Range(0f, 1f)]    [SerializeField] private float baseFilmGrain = 0.055f;
    [Range(0f, 1f)]    [SerializeField] private float baseChromaticAberration = 0.025f;

    // Component References
    private Volume volume;
    private VolumeProfile profile;
    private Bloom bloom;
    private Vignette vignette;
    private ColorAdjustments colorAdjustments;
    private Tonemapping tonemapping;
    private FilmGrain filmGrain;
    private ChromaticAberration chromaticAberration;
    private MotionBlur motionBlur;
    private SplitToning splitToning;
    private ShadowsMidtonesHighlights shadowsMidtonesHighlights;

    // Dynamic State
    private PlayerHealth playerHealth;
    private Coroutine damageFlashCoroutine;
    private bool isAiming = false;
    private float targetVignetteIntensity;
    private float currentDamageIntensity = 0f;
    private float dreadLevel = 0f;   // rises when a monster is close
    private Color currentVignetteColor = new Color(0.02f, 0.01f, 0.03f, 1f);
    private readonly Color normalVignetteColor = new Color(0.02f, 0.01f, 0.03f, 1f);
    private readonly Color bloodVignetteColor = new Color(0.85f, 0.05f, 0.05f, 1f);

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        InitializePostProcessing();
    }

    private void Start()
    {
        playerHealth = FindAnyObjectByType<PlayerHealth>();

        // Subscribe to game events for dynamic reactive post-processing
        PlayerHealth.OnAnyDamageTaken += HandlePlayerDamaged;
        WeaponEvents.OnAimStateChanged += HandleAimStateChanged;

        EnsureCameraPostProcessing();
    }

    private void OnDestroy()
    {
        PlayerHealth.OnAnyDamageTaken -= HandlePlayerDamaged;
        WeaponEvents.OnAimStateChanged -= HandleAimStateChanged;
    }

    private void Update()
    {
        if (vignette == null) return;

        // Dread decays slowly; monsters re-register it every 0.4s
        dreadLevel = Mathf.Lerp(dreadLevel, 0f, Time.deltaTime * 0.6f);

        // Base target calculation
        float baseline = isAiming ? (baseVignetteIntensity + 0.08f) : baseVignetteIntensity;

        // Monster dread — closing-in feeling
        if (dreadLevel > 0.01f)
        {
            baseline += dreadLevel * 0.18f;
            if (chromaticAberration != null && damageFlashCoroutine == null)
                chromaticAberration.intensity.Override(baseChromaticAberration + dreadLevel * 0.15f);
        }

        // Low health heartbeat pulse (below 35% health)
        if (playerHealth != null && !playerHealth.IsDead && playerHealth.MaxHealth > 0)
        {
            float hpPercent = playerHealth.CurrentHealth / playerHealth.MaxHealth;
            if (hpPercent < 0.35f)
            {
                float pulseSpeed = Mathf.Lerp(8f, 4f, hpPercent / 0.35f);
                float pulse = (Mathf.Sin(Time.time * pulseSpeed) + 1f) * 0.5f; // 0..1
                float pulseAmount = (1f - (hpPercent / 0.35f)) * 0.22f;

                baseline += pulse * pulseAmount;
                currentVignetteColor = Color.Lerp(normalVignetteColor, bloodVignetteColor, (1f - (hpPercent / 0.35f)) * 0.55f * (0.6f + pulse * 0.4f));

                if (chromaticAberration != null)
                {
                    chromaticAberration.intensity.Override(baseChromaticAberration + (pulse * 0.25f) + currentDamageIntensity);
                }
            }
            else if (damageFlashCoroutine == null)
            {
                currentVignetteColor = Color.Lerp(currentVignetteColor, normalVignetteColor, Time.deltaTime * 6f);
            }
        }

        // Apply smooth vignette intensity & color
        targetVignetteIntensity = Mathf.Clamp01(baseline + currentDamageIntensity);
        vignette.intensity.Override(Mathf.Lerp(vignette.intensity.value, targetVignetteIntensity, Time.deltaTime * 10f));
        vignette.color.Override(currentVignetteColor);
    }

    // ─────────────────────────────────────────────────────────────
    //  INITIALIZATION & PROFILE SETUP
    // ─────────────────────────────────────────────────────────────

    private void InitializePostProcessing()
    {
        volume = GetComponent<Volume>();
        if (volume == null)
        {
            volume = gameObject.AddComponent<Volume>();
        }

        volume.isGlobal = isGlobal;
        volume.priority = priority;

        // Create standalone runtime profile so we never conflict with assets
        profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Horror_Runtime_Profile";
        volume.profile = profile;

        ConfigureBloom();
        ConfigureVignette();
        ConfigureColorAdjustments();
        ConfigureTonemapping();
        ConfigureFilmGrain();
        ConfigureChromaticAberration();
        ConfigureMotionBlur();
        ConfigureSplitToning();
        ConfigureShadowsAndHighlights();

        Debug.Log("HorrorPostProcessing: AAA Horror Post-Processing stack initialized successfully (Bloom, Vignette, Color Grading, Grain, ACES).");
    }

    private void ConfigureBloom()
    {
        if (!profile.TryGet(out bloom))
            bloom = profile.Add<Bloom>(true);

        bloom.active = true;
        bloom.intensity.Override(baseBloomIntensity);
        bloom.threshold.Override(1.05f);
        bloom.scatter.Override(0.55f);
        bloom.tint.Override(new Color(0.96f, 0.92f, 1.0f, 1.0f));
        bloom.highQualityFiltering.Override(true);
    }

    private void ConfigureVignette()
    {
        if (!profile.TryGet(out vignette))
            vignette = profile.Add<Vignette>(true);

        vignette.active = true;
        vignette.color.Override(normalVignetteColor);
        vignette.intensity.Override(baseVignetteIntensity);
        vignette.smoothness.Override(0.44f);
        vignette.rounded.Override(false);
    }

    private void ConfigureColorAdjustments()
    {
        if (!profile.TryGet(out colorAdjustments))
            colorAdjustments = profile.Add<ColorAdjustments>(true);

        colorAdjustments.active = true;
        colorAdjustments.postExposure.Override(0.35f);
        colorAdjustments.contrast.Override(baseContrast);
        colorAdjustments.saturation.Override(baseSaturation);
        colorAdjustments.colorFilter.Override(new Color(0.96f, 0.98f, 1.0f, 1.0f));
    }

    private void ConfigureTonemapping()
    {
        if (!profile.TryGet(out tonemapping))
            tonemapping = profile.Add<Tonemapping>(true);

        tonemapping.active = true;
        tonemapping.mode.Override(TonemappingMode.ACES);
    }

    private void ConfigureFilmGrain()
    {
        if (!profile.TryGet(out filmGrain))
            filmGrain = profile.Add<FilmGrain>(true);

        filmGrain.active = true;
        filmGrain.type.Override(FilmGrainLookup.Medium1);
        filmGrain.intensity.Override(baseFilmGrain);
        filmGrain.response.Override(0.80f);
    }

    private void ConfigureChromaticAberration()
    {
        if (!profile.TryGet(out chromaticAberration))
            chromaticAberration = profile.Add<ChromaticAberration>(true);

        chromaticAberration.active = true;
        chromaticAberration.intensity.Override(baseChromaticAberration);
    }

    private void ConfigureMotionBlur()
    {
        if (!profile.TryGet(out motionBlur))
            motionBlur = profile.Add<MotionBlur>(true);

        motionBlur.active = true;
        motionBlur.quality.Override(MotionBlurQuality.Medium);
        motionBlur.intensity.Override(0.08f);
    }

    private void ConfigureSplitToning()
    {
        if (!profile.TryGet(out splitToning))
            splitToning = profile.Add<SplitToning>(true);

        splitToning.active = true;
        // Soft blue in shadows, warm amber in highlights
        splitToning.shadows.Override(new Color(0.43f, 0.47f, 0.53f, 1.0f));
        splitToning.highlights.Override(new Color(0.57f, 0.53f, 0.48f, 1.0f));
        splitToning.balance.Override(10f);
    }

    private void ConfigureShadowsAndHighlights()
    {
        if (!profile.TryGet(out shadowsMidtonesHighlights))
            shadowsMidtonesHighlights = profile.Add<ShadowsMidtonesHighlights>(true);

        shadowsMidtonesHighlights.active = true;
        shadowsMidtonesHighlights.shadows.Override(new Vector4(0.85f, 0.92f, 1.06f, 0.0f));
        shadowsMidtonesHighlights.highlights.Override(new Vector4(1.06f, 0.98f, 0.88f, 0.0f));
    }

    private void EnsureCameraPostProcessing()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        UniversalAdditionalCameraData camData = cam.GetComponent<UniversalAdditionalCameraData>();
        if (camData != null)
        {
            camData.renderPostProcessing = true;
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  DYNAMIC GAMEPLAY REACTIONS
    //  ─────────────────────────────────────────────────────────────

    /// <summary>Called by monster AI when within dread range (dist in meters).</summary>
    public static void RegisterDread(float distance)
    {
        if (Instance != null)
            Instance.dreadLevel = Mathf.Clamp01(1f - distance / 14f);
    }

    private void HandlePlayerDamaged(float damageAmount)
    {
        if (damageFlashCoroutine != null)
        {
            StopCoroutine(damageFlashCoroutine);
        }
        damageFlashCoroutine = StartCoroutine(DamageFlashRoutine());
    }

    private IEnumerator DamageFlashRoutine()
    {
        currentDamageIntensity = 0.35f;
        currentVignetteColor = bloodVignetteColor;

        if (chromaticAberration != null)
        {
            chromaticAberration.intensity.Override(0.85f);
        }
        if (colorAdjustments != null)
        {
            colorAdjustments.postExposure.Override(-0.30f); // brief darkness impact
        }

        float elapsed = 0f;
        float duration = 0.55f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;

            currentDamageIntensity = Mathf.Lerp(0.35f, 0f, t);
            currentVignetteColor = Color.Lerp(bloodVignetteColor, normalVignetteColor, t);

            if (chromaticAberration != null)
            {
                chromaticAberration.intensity.Override(Mathf.Lerp(0.85f, baseChromaticAberration, t));
            }
            if (colorAdjustments != null)
            {
                colorAdjustments.postExposure.Override(Mathf.Lerp(-0.30f, 0.35f, t));
            }

            yield return null;
        }

        currentDamageIntensity = 0f;
        currentVignetteColor = normalVignetteColor;
        damageFlashCoroutine = null;
    }

    private void HandleAimStateChanged(bool aiming)
    {
        isAiming = aiming;
        if (colorAdjustments != null)
        {
            colorAdjustments.contrast.Override(aiming ? (baseContrast + 8f) : baseContrast);
        }
    }
}
