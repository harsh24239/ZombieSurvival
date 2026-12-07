using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Automatically bootstraps required scene components at startup:
///   - ProceduralMapGenerator (city environment)
///   - Night-time atmosphere (fog, moonlight)
///   - Compass HUD
///
/// Created automatically by GameHUDUI.Awake — do not add manually.
/// </summary>
[DefaultExecutionOrder(-100)]
public class SceneBootstrapper : MonoBehaviour
{
    [Header("Map Generation")]
    [Tooltip("Set false if you have a hand-crafted map already placed.")]
    [SerializeField] private bool autoGenerateMap = true;

    [Header("Minimap Compass")]
    [SerializeField] private bool showMiniCompass = true;

    private void Awake()
    {
        if (autoGenerateMap && FindAnyObjectByType<ProceduralMapGenerator>() == null)
        {
            GameObject mapGO = new GameObject("ProceduralCity");
            mapGO.AddComponent<ProceduralMapGenerator>();
        }
    }

    private void Start()
    {
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.15f, 0.19f, 0.24f);
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.0075f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.44f, 0.49f, 0.58f);
        RenderSettings.ambientEquatorColor = new Color(0.27f, 0.32f, 0.39f);
        RenderSettings.ambientGroundColor = new Color(0.20f, 0.21f, 0.25f);

        Light moon = RenderSettings.sun;
        if (moon != null)
        {
            moon.color = new Color(0.72f, 0.82f, 1f);
            moon.intensity = 1.22f;
            moon.shadows = LightShadows.Soft;
        }

        Camera playerCamera = Camera.main;
        ProceduralMapGenerator district = FindAnyObjectByType<ProceduralMapGenerator>();
        if (playerCamera != null && (district == null || !district.ApplyDistrictAtmosphere(playerCamera, moon)))
        {
            playerCamera.clearFlags = CameraClearFlags.SolidColor;
            playerCamera.backgroundColor = RenderSettings.fogColor;
        }

        if (showMiniCompass)
            SpawnCompass();
    }

    private void SpawnCompass()
    {
        // Find existing Canvas created by GameHUDUI
        Canvas canvas = FindAnyObjectByType<GameHUDUI>()?.HudCanvas;
        if (canvas == null) return;

        GameObject compassGO = new GameObject("CompassIndicator");
        compassGO.transform.SetParent(canvas.transform, false);

        RectTransform rt = compassGO.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 1f);
        rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, -10f);
        rt.sizeDelta = new Vector2(300f, 24f);

        compassGO.AddComponent<CompassHUD>();
    }
}

/// <summary>
/// Displays a scrolling cardinal direction compass bar at the top-center of the screen.
/// </summary>
public class CompassHUD : MonoBehaviour
{
    private UnityEngine.UI.Text label;
    private Transform camTrans;

    private void Start()
    {
        Camera cam = Camera.main;
        camTrans = cam != null ? cam.transform : null;

        // Build background panel
        GameObject bg = new GameObject("CompassBG");
        bg.transform.SetParent(transform, false);
        UnityEngine.UI.Image bgImg = bg.AddComponent<UnityEngine.UI.Image>();
        bgImg.color = new Color(0f, 0f, 0f, 0.45f);
        RectTransform bgRt = bg.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero;
        bgRt.anchorMax = Vector2.one;
        bgRt.offsetMin = bgRt.offsetMax = Vector2.zero;

        // Text label
        GameObject textGO = new GameObject("CompassText");
        textGO.transform.SetParent(transform, false);
        label = textGO.AddComponent<UnityEngine.UI.Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 13;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color(0.85f, 0.85f, 0.85f);

        RectTransform tRt = textGO.GetComponent<RectTransform>();
        tRt.anchorMin = Vector2.zero;
        tRt.anchorMax = Vector2.one;
        tRt.offsetMin = tRt.offsetMax = Vector2.zero;
    }

    private void Update()
    {
        if (label == null || camTrans == null) return;

        float yaw = camTrans.eulerAngles.y; // 0-360
        string dir = GetDirectionLabel(yaw);
        label.text = $"{dir}   {Mathf.RoundToInt(yaw) % 360:000}°";
    }

    private string GetDirectionLabel(float yaw)
    {
        if (yaw < 22.5f || yaw >= 337.5f) return "N";
        if (yaw < 67.5f) return "NE";
        if (yaw < 112.5f) return "E";
        if (yaw < 157.5f) return "SE";
        if (yaw < 202.5f) return "S";
        if (yaw < 247.5f) return "SW";
        if (yaw < 292.5f) return "W";
        return "NW";
    }
}
