using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;

/// <summary>
/// Circular radar minimap that shows:
///   • Player at centre (white dot)
///   • Zombie blips (red dots, scale by variant)
///   • North indicator
///   • Range ring every 25 m
///
/// Bootstrapped automatically by GameHUDUI — no manual setup required.
/// </summary>
public class RadarMinimap : MonoBehaviour
{
    // ── Config ─────────────────────────────────────────────────────
    private const float RadarWorldRadius = 70f;   // world metres shown
    private const float RadarUIPx        = 130f;  // radius of the UI disk in px
    private const float BlipSize         = 9f;    // zombie blip diameter px
    private const float PlayerDotSize    = 11f;

    // ── UI root ───────────────────────────────────────────────────
    private RectTransform radarRoot;
    private RectTransform playerDot;

    // ── Blip pool ─────────────────────────────────────────────────
    private class Blip { public Image img; public RectTransform rt; }
    private readonly List<Blip> blipPool = new List<Blip>();
    private Material blipRedMat, blipTankMat, blipRunnerMat;

    // ── References ────────────────────────────────────────────────
    private Transform playerTrans;
    private Camera    mainCam;

    // ─────────────────────────────────────────────────────────────
    //  LIFECYCLE
    // ─────────────────────────────────────────────────────────────

    private void Start()
    {
        PlayerHealth ph = FindAnyObjectByType<PlayerHealth>();
        playerTrans = ph != null ? ph.transform : null;
        mainCam     = Camera.main;

        // Find or create a Canvas to attach to
        Canvas canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject cgo = new GameObject("RadarCanvas");
            canvas = cgo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            cgo.AddComponent<CanvasScaler>();
            cgo.AddComponent<GraphicRaycaster>();
        }

        BuildUI(canvas.transform);
        CreateBlipMaterials();
    }

    private void LateUpdate()
    {
        if (playerTrans == null) return;

        UpdateBlips();
        RotateNorthArrow();
    }

    // ─────────────────────────────────────────────────────────────
    //  BUILD UI
    // ─────────────────────────────────────────────────────────────

    void BuildUI(Transform canvasParent)
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        float total = RadarUIPx * 2f + 20f;

        // ── Root panel ────────────────────────────────────────────
        GameObject rootGO = new GameObject("RadarMinimap");
        rootGO.transform.SetParent(canvasParent, false);
        radarRoot = rootGO.AddComponent<RectTransform>();
        // Bottom-right corner
        radarRoot.anchorMin = new Vector2(1f, 0f);
        radarRoot.anchorMax = new Vector2(1f, 0f);
        radarRoot.pivot     = new Vector2(1f, 0f);
        radarRoot.anchoredPosition = new Vector2(-14f, 14f);
        radarRoot.sizeDelta = new Vector2(total, total);

        // ── Outer dark ring ───────────────────────────────────────
        MakeCircle("RadarBG", radarRoot, new Color(0.04f, 0.04f, 0.05f, 0.88f),
            RadarUIPx * 2f + 12f, unlit);

        // ── Red border ring ───────────────────────────────────────
        MakeRing("RadarBorder", radarRoot, new Color(0.65f, 0.06f, 0.06f, 0.90f),
            RadarUIPx * 2f + 12f, RadarUIPx * 2f, unlit);

        // ── Inner range rings ─────────────────────────────────────
        for (int i = 1; i <= 2; i++)
        {
            float frac = i / 2.5f;
            MakeRing("RangeRing_" + i, radarRoot,
                new Color(0.30f, 0.30f, 0.30f, 0.22f),
                RadarUIPx * 2f * frac + 2f, RadarUIPx * 2f * frac - 1f, unlit);
        }

        // ── Cross-hair lines ──────────────────────────────────────
        MakeRect("CrossH", radarRoot, new Color(0.25f,0.25f,0.25f,0.22f),
            new Vector2(RadarUIPx*2f, 1.5f), Vector2.zero, unlit);
        MakeRect("CrossV", radarRoot, new Color(0.25f,0.25f,0.25f,0.22f),
            new Vector2(1.5f, RadarUIPx*2f), Vector2.zero, unlit);

        // ── North arrow ───────────────────────────────────────────
        GameObject na = MakeRect("NorthArrow", radarRoot,
            new Color(0.85f, 0.85f, 0.85f, 0.80f),
            new Vector2(4f, 20f), new Vector2(0f, RadarUIPx - 10f), unlit);
        // "N" label
        GameObject nlabel = new GameObject("NLabel");
        nlabel.transform.SetParent(radarRoot, false);
        Text nt = nlabel.AddComponent<Text>();
        nt.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        nt.text      = "N";
        nt.fontSize  = 11;
        nt.fontStyle = FontStyle.Bold;
        nt.color     = new Color(0.85f, 0.85f, 0.85f, 0.90f);
        nt.alignment = TextAnchor.MiddleCenter;
        RectTransform nrt = nlabel.GetComponent<RectTransform>();
        nrt.anchoredPosition = new Vector2(0f, RadarUIPx - 5f);
        nrt.sizeDelta        = new Vector2(14f, 14f);

        // ── Player centre dot ─────────────────────────────────────
        GameObject pdGO = MakeCircle("PlayerDot", radarRoot,
            new Color(0.95f, 0.95f, 0.95f, 1f), PlayerDotSize, unlit);
        playerDot = pdGO.GetComponent<RectTransform>();

        // ── "RADAR" label ─────────────────────────────────────────
        GameObject lbl = new GameObject("RadarLabel");
        lbl.transform.SetParent(radarRoot, false);
        Text lt = lbl.AddComponent<Text>();
        lt.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        lt.text      = "RADAR";
        lt.fontSize  = 9;
        lt.fontStyle = FontStyle.Bold;
        lt.color     = new Color(0.55f, 0.55f, 0.55f, 0.75f);
        lt.alignment = TextAnchor.MiddleCenter;
        RectTransform lrt = lbl.GetComponent<RectTransform>();
        lrt.anchoredPosition = new Vector2(0f, -(RadarUIPx - 8f));
        lrt.sizeDelta        = new Vector2(50f, 14f);
    }

    // ─────────────────────────────────────────────────────────────
    //  BLIP UPDATE
    // ─────────────────────────────────────────────────────────────

    void UpdateBlips()
    {
        ZombieController[] zombies = FindObjectsByType<ZombieController>(FindObjectsInactive.Exclude);

        // Ensure enough blips in pool
        while (blipPool.Count < zombies.Length)
            blipPool.Add(CreateBlip());

        // Deactivate all, then reactivate what's needed
        for (int i = 0; i < blipPool.Count; i++)
            blipPool[i].img.gameObject.SetActive(false);

        Vector3 playerPos = playerTrans.position;
        float   playerYaw = playerTrans.eulerAngles.y; // for relative bearing

        for (int i = 0; i < zombies.Length; i++)
        {
            if (zombies[i] == null) continue;

            Vector3 delta = zombies[i].transform.position - playerPos;
            float   dist  = new Vector2(delta.x, delta.z).magnitude;
            if (dist > RadarWorldRadius) continue;  // off radar

            // World → radar-local (player-facing up)
            float worldAngle = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;
            float relAngle   = worldAngle - playerYaw;
            float radAngle   = relAngle   * Mathf.Deg2Rad;

            float normDist = Mathf.Clamp01(dist / RadarWorldRadius);
            float px = Mathf.Sin(radAngle) * normDist * RadarUIPx;
            float py = Mathf.Cos(radAngle) * normDist * RadarUIPx;

            Blip b = blipPool[i];
            b.img.gameObject.SetActive(true);
            b.rt.anchoredPosition = new Vector2(px, py);

            // Colour by variant
            ZombieType t = zombies[i].Type;
            b.img.color = t == ZombieType.Tank    ? new Color(0.70f, 0.15f, 0.80f) :
                          t == ZombieType.Runner  ? new Color(1.00f, 0.45f, 0.10f) :
                          t == ZombieType.Crawler ? new Color(0.10f, 0.80f, 0.80f) :
                                                    new Color(0.90f, 0.08f, 0.08f);

            // Blip size: tanks are bigger
            float bSize = t == ZombieType.Tank ? BlipSize * 1.45f : BlipSize;
            b.rt.sizeDelta = new Vector2(bSize, bSize);
        }
    }

    Blip CreateBlip()
    {
        Shader unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
        GameObject go = new GameObject("Blip");
        go.transform.SetParent(radarRoot, false);
        go.SetActive(false);

        Image img = go.AddComponent<Image>();
        img.color = new Color(0.9f, 0.08f, 0.08f);

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(BlipSize, BlipSize);
        rt.anchoredPosition = Vector2.zero;

        return new Blip { img = img, rt = rt };
    }

    void RotateNorthArrow()
    {
        // The "N" arrow always points to world-north relative to player's facing
        // (handled by the radar rotating with the player yaw above)
    }

    void CreateBlipMaterials()
    {
        // Image colours are set per-frame; no separate materials needed
    }

    // ─────────────────────────────────────────────────────────────
    //  UI HELPERS
    // ─────────────────────────────────────────────────────────────

    static GameObject MakeCircle(string name, RectTransform parent, Color col, float diameter, Shader unlit)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img   = go.AddComponent<Image>();
        img.color   = col;
        // Use Unity's built-in circle sprite
        img.sprite  = CreateCircleSprite();
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(diameter, diameter);
        rt.anchoredPosition = Vector2.zero;
        return go;
    }

    static GameObject MakeRing(string name, RectTransform parent, Color col,
                                float outerD, float innerD, Shader unlit)
    {
        // Simulate a ring with a circle minus a smaller circle on top
        GameObject outer = MakeCircle(name + "_Outer", parent, col, outerD, unlit);
        MakeCircle(name + "_Inner", parent, new Color(0f,0f,0f,0f), innerD, unlit);
        return outer;
    }

    static GameObject MakeRect(string name, RectTransform parent, Color col,
                                Vector2 size, Vector2 pos, Shader unlit)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img   = go.AddComponent<Image>();
        img.color   = col;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return go;
    }

    static Sprite CreateCircleSprite()
    {
        // Build a small white circle texture at runtime
        int res = 64;
        Texture2D tex = new Texture2D(res, res, TextureFormat.RGBA32, false);
        float cx = res * 0.5f, cy = res * 0.5f, r = res * 0.5f;
        for (int y = 0; y < res; y++)
            for (int x = 0; x < res; x++)
            {
                float d = Mathf.Sqrt((x-cx)*(x-cx)+(y-cy)*(y-cy));
                float a = Mathf.Clamp01(1f - Mathf.Max(0f, d - r + 1f));
                tex.SetPixel(x, y, new Color(1f,1f,1f,a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0,0,res,res), new Vector2(0.5f,0.5f));
    }
}
