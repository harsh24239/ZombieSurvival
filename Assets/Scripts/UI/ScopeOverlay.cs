using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Renders a premium scope overlay when the player aims down sights:
///  - Dark vignette panels around the lens circle
///  - Precision crosshair (circle + cross lines + rangefinder marks)
///  - Mil-dot sight lines
///  - Animated scope sway
/// Automatically hooks into PistolController's OnAimStateChanged event.
/// Creates its own Canvas child elements at runtime.
/// </summary>
public class ScopeOverlay : MonoBehaviour
{
    // Canvas elements (all runtime-built)
    private Canvas canvas;
    private CanvasGroup canvasGroup;
    private Image vignetteTop, vignetteBottom, vignetteLeft, vignetteRight;
    private Image lensRing;
    private Image crossCenter;
    private Image crossH, crossV;
    private Image[] milDots;
    private Image[] rangeMarks;

    private bool isAiming = false;
    private float fadeAlpha = 0f;
    private const float FadeSpeed = 10f;

    // Colors
    private static readonly Color VignetteColor = new Color(0f, 0f, 0f, 1f);
    private static readonly Color ReticleColor = new Color(0.05f, 0.85f, 0.20f, 0.90f);
    private static readonly Color LensColor = new Color(0f, 0f, 0f, 0.65f);

    private void Awake()
    {
        BuildUI();
    }

    private void Start()
    {
        WeaponEvents.OnAimStateChanged += HandleAimStateChanged;
        SetAlpha(0f);
    }

    private void OnDestroy()
    {
        WeaponEvents.OnAimStateChanged -= HandleAimStateChanged;
    }

    private void Update()
    {
        float target = isAiming ? 1f : 0f;
        fadeAlpha = Mathf.Lerp(fadeAlpha, target, Time.deltaTime * FadeSpeed);
        SetAlpha(fadeAlpha);

        if (isAiming && canvasGroup != null && fadeAlpha > 0.1f)
        {
            // Subtle scope sway (breathing effect)
            float sway = Mathf.Sin(Time.time * 0.8f) * 1.2f;
            if (crossCenter != null)
            {
                RectTransform rt = crossCenter.rectTransform;
                rt.anchoredPosition = new Vector2(sway * 0.5f, sway * -0.3f);
            }
        }
    }

    private void HandleAimStateChanged(bool aiming)
    {
        isAiming = aiming;
    }

    private void SetAlpha(float a)
    {
        if (canvasGroup != null) canvasGroup.alpha = a;
    }

    private void BuildUI()
    {
        // Parent Canvas
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 99;
        gameObject.AddComponent<CanvasScaler>();

        canvasGroup = gameObject.AddComponent<CanvasGroup>();
        canvasGroup.interactable = false;
        canvasGroup.blocksRaycasts = false;

        // === VIGNETTE PANELS (top/bottom/left/right masking outside lens) ===
        float screenW = Screen.width;
        float screenH = Screen.height;
        float lensRadius = Mathf.Min(screenW, screenH) * 0.38f;

        // Lens "hole" — we simulate this with 4 vignette border panels + dark ring around the scope circle
        float edgeW = (screenW - lensRadius * 2f) * 0.5f + 20f;
        float edgeH = (screenH - lensRadius * 2f) * 0.5f + 20f;

        vignetteLeft = MakePanel("Vignette_L", VignetteColor,
            new Vector2(-screenW * 0.5f + edgeW * 0.5f, 0f),
            new Vector2(edgeW, screenH));

        vignetteRight = MakePanel("Vignette_R", VignetteColor,
            new Vector2(screenW * 0.5f - edgeW * 0.5f, 0f),
            new Vector2(edgeW, screenH));

        vignetteTop = MakePanel("Vignette_T", VignetteColor,
            new Vector2(0f, screenH * 0.5f - edgeH * 0.5f),
            new Vector2(screenW - edgeW * 2f, edgeH));

        vignetteBottom = MakePanel("Vignette_B", VignetteColor,
            new Vector2(0f, -screenH * 0.5f + edgeH * 0.5f),
            new Vector2(screenW - edgeW * 2f, edgeH));

        // Lens outer ring (thick dark edge)
        lensRing = MakeCircle("LensRing", new Color(0f, 0f, 0f, 0.82f), Vector2.zero, lensRadius * 2f + 24f);

        // Lens inner dark glass tint
        MakeCircle("LensGlass", LensColor, Vector2.zero, lensRadius * 2f);

        // === RETICLE ===
        // Outer precision circle
        MakeRingOutline("ReticleCircle_Outer", ReticleColor, Vector2.zero, lensRadius * 0.72f, 1.5f);
        // Inner mil ring
        MakeRingOutline("ReticleCircle_Inner", ReticleColor * 0.7f, Vector2.zero, lensRadius * 0.28f, 1f);

        // Crosshair lines (leave gap in center)
        float gapSize = lensRadius * 0.05f;
        float lineLen = lensRadius * 0.34f;
        float lineW = 1.5f;

        crossH = MakeLine("Cross_H",  ReticleColor, new Vector2(gapSize + lineLen * 0.5f, 0f),   new Vector2(lineLen, lineW));
        MakeLine("Cross_HL", ReticleColor, new Vector2(-gapSize - lineLen * 0.5f, 0f),            new Vector2(lineLen, lineW));
        crossV = MakeLine("Cross_V",  ReticleColor, new Vector2(0f, gapSize + lineLen * 0.5f),   new Vector2(lineW, lineLen));
        MakeLine("Cross_VL", ReticleColor, new Vector2(0f, -gapSize - lineLen * 0.5f),           new Vector2(lineW, lineLen));

        // Center dot
        crossCenter = MakeCircle("ReticleCenter", ReticleColor, Vector2.zero, 3.5f);

        // Mil-dots (4 dots on the horizontal line)
        milDots = new Image[4];
        float[] milPositions = { 0.15f, 0.28f, -0.15f, -0.28f };
        for (int i = 0; i < 4; i++)
        {
            milDots[i] = MakeCircle($"MilDot_{i}", ReticleColor,
                new Vector2(milPositions[i] * lensRadius, 0f), 3f);
        }

        // Range marks on vertical (below center)
        rangeMarks = new Image[3];
        float[] rangePos = { -0.15f, -0.28f, -0.42f };
        float[] rangeWidths = { 16f, 12f, 8f };
        for (int i = 0; i < 3; i++)
        {
            rangeMarks[i] = MakeLine($"RangeMark_{i}", ReticleColor * 0.8f,
                new Vector2(0f, rangePos[i] * lensRadius),
                new Vector2(rangeWidths[i], lineW));
        }
    }

    // ======================== UI HELPERS ========================

    private Image MakePanel(string name, Color color, Vector2 anchoredPos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = size;
        return img;
    }

    private Image MakeCircle(string name, Color color, Vector2 anchoredPos, float diameter)
    {
        return MakePanel(name, color, anchoredPos, new Vector2(diameter, diameter));
    }

    private Image MakeRingOutline(string name, Color color, Vector2 pos, float outerD, float lineW)
    {
        // Simulate ring by placing segments (top/right/bottom/left)
        float r = outerD * 0.5f;
        Image dummy = MakePanel(name + "_T", color, pos + new Vector2(0f, r),   new Vector2(outerD, lineW));
        MakePanel(name + "_B", color, pos + new Vector2(0f, -r),   new Vector2(outerD, lineW));
        MakePanel(name + "_L", color, pos + new Vector2(-r, 0f),   new Vector2(lineW, outerD));
        MakePanel(name + "_R", color, pos + new Vector2(r, 0f),    new Vector2(lineW, outerD));
        return dummy;
    }

    private Image MakeLine(string name, Color color, Vector2 pos, Vector2 size)
    {
        return MakePanel(name, color, pos, size);
    }
}
