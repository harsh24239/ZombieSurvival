using System.Collections;
using UnityEngine;
using UnityEngine.UI;

[DefaultExecutionOrder(-90)]
public class GameHUDUI : MonoBehaviour
{
    [Header("UI Text References")]
    [SerializeField] private Text waveText;
    [SerializeField] private Text zombiesLeftText;
    [SerializeField] private Text scoreKillsText;
    [SerializeField] private Text ammoText;
    [SerializeField] private Text waveBannerText;
    [SerializeField] private Text headshotPopupText;

    [Header("UI Bar References")]
    [SerializeField] private Image staminaBarFill;
    [SerializeField] private Image hitmarkerImage;
    [SerializeField] private Image crosshairImage;
    [SerializeField] private Image scopeVignetteImage;

    [Header("Wave Summary Panel")]
    [SerializeField] private GameObject waveSummaryCardObj;
    [SerializeField] private Text summaryTitleText;
    [SerializeField] private Text summaryStatsText;
    [SerializeField] private Text summaryCountdownText;

    public Canvas HudCanvas { get; private set; }

    private PlayerController playerController;
    private PlayerHealth playerHealth;
    private Text healthText;
    private Text controlsText;
    private const string WalkControls = "WASD Move   Shift Sprint   E Interact   F Light   M Map   1–3 Weapons   R Reload";
    private const string DriveControls = "WASD Drive   Space Handbrake   H Horn   E Exit   M Map";
    private Coroutine bannerCoroutine;
    private Coroutine hitmarkerCoroutine;
    private Coroutine headshotCoroutine;

    private int totalHeadshotsCount = 0;
    private int currentWaveNum = 1;

    // Dynamically-created weapon name label
    private Text weaponNameText;

    private void Awake()
    {
        EnsureCanvasAndUIElements();
        EnsureSceneBootstrapper();
        EnsureWeaponSwitcher();
        EnsureGameOverScreen();
        EnsureRadarMinimap();
        EnsureHorrorPostProcessing();
        EnsurePlayerFlashlight();
    }

    private void EnsureSceneBootstrapper()
    {
        if (FindAnyObjectByType<SceneBootstrapper>() == null)
        {
            GameObject bsGO = new GameObject("SceneBootstrapper_Auto");
            bsGO.AddComponent<SceneBootstrapper>();
        }
    }

    private void EnsureWeaponSwitcher()
    {
        if (FindAnyObjectByType<WeaponSwitcher>() == null)
        {
            GameObject wsGO = new GameObject("WeaponSwitcher_Auto");
            wsGO.AddComponent<WeaponSwitcher>();
        }
    }

    private void EnsureGameOverScreen()
    {
        if (FindAnyObjectByType<GameOverScreen>() == null)
        {
            GameObject gosGO = new GameObject("GameOverScreen_Auto");
            gosGO.AddComponent<GameOverScreen>();
        }
    }

    private void EnsureRadarMinimap()
    {
        if (FindAnyObjectByType<RadarMinimap>() == null)
        {
            GameObject radarGO = new GameObject("RadarMinimap_Auto");
            radarGO.AddComponent<RadarMinimap>();
        }
    }

    private void EnsureHorrorPostProcessing()
    {
        if (FindAnyObjectByType<HorrorPostProcessing>() == null)
        {
            GameObject ppGO = new GameObject("HorrorPostProcessing_Auto");
            ppGO.AddComponent<HorrorPostProcessing>();
        }
    }

    private void EnsurePlayerFlashlight()
    {
        Camera cam = Camera.main;
        if (cam != null && cam.GetComponent<PlayerFlashlight>() == null)
        {
            cam.gameObject.AddComponent<PlayerFlashlight>();
        }
    }

    private void Start()
    {
        playerController = FindAnyObjectByType<PlayerController>();
        playerHealth = FindAnyObjectByType<PlayerHealth>();

        // Subscribe to unified weapon events (works for Pistol + Shotgun + AR)
        WeaponEvents.OnAmmoChanged        += HandleAmmoChanged;
        WeaponEvents.OnReloadStatusChanged += HandleReloadStatusChanged;
        WeaponEvents.OnHitTarget           += HandleHitTarget;
        WeaponEvents.OnAimStateChanged     += HandleAimStateChanged;
        WeaponEvents.OnHeadshotHit         += HandleHeadshotHit;
        WeaponEvents.OnWeaponSwitched      += HandleWeaponSwitched;

        ZombieSpawner.OnWaveStarted         += HandleWaveStarted;
        ZombieSpawner.OnWaveCompleted       += HandleWaveCompleted;
        ZombieSpawner.OnZombiesCountChanged += HandleZombiesCountChanged;
        ZombieSpawner.OnScoreChanged        += HandleScoreChanged;
        ZombieSpawner.OnInterWaveCountdown  += HandleInterWaveCountdown;

        if (hitmarkerImage   != null) hitmarkerImage.gameObject.SetActive(false);
        if (waveBannerText   != null) waveBannerText.gameObject.SetActive(false);
        if (headshotPopupText!= null) headshotPopupText.gameObject.SetActive(false);
        if (scopeVignetteImage != null) scopeVignetteImage.gameObject.SetActive(false);
        if (waveSummaryCardObj != null) waveSummaryCardObj.SetActive(false);

        BuildWeaponNameLabel();
        waveText.text = "WAVE 01";
        zombiesLeftText.text = "Wave incoming";
        scoreKillsText.text = "0 kills   •   0 score";
    }

    private void OnDestroy()
    {
        WeaponEvents.OnAmmoChanged        -= HandleAmmoChanged;
        WeaponEvents.OnReloadStatusChanged -= HandleReloadStatusChanged;
        WeaponEvents.OnHitTarget           -= HandleHitTarget;
        WeaponEvents.OnAimStateChanged     -= HandleAimStateChanged;
        WeaponEvents.OnHeadshotHit         -= HandleHeadshotHit;
        WeaponEvents.OnWeaponSwitched      -= HandleWeaponSwitched;

        ZombieSpawner.OnWaveStarted         -= HandleWaveStarted;
        ZombieSpawner.OnWaveCompleted       -= HandleWaveCompleted;
        ZombieSpawner.OnZombiesCountChanged -= HandleZombiesCountChanged;
        ZombieSpawner.OnScoreChanged        -= HandleScoreChanged;
        ZombieSpawner.OnInterWaveCountdown  -= HandleInterWaveCountdown;
    }

    private void Update()
    {
        if (playerController != null && staminaBarFill != null)
        {
            float stamina = playerController.CurrentStamina / playerController.MaxStamina;
            if (staminaBarFill.sprite != null && staminaBarFill.type == Image.Type.Filled)
                staminaBarFill.fillAmount = stamina;
            else
                staminaBarFill.rectTransform.anchorMax = new Vector2(stamina, 1f);
        }
    }

    private void LateUpdate()
    {
        if (playerHealth == null || healthText == null) return;

        int health = Mathf.CeilToInt(playerHealth.CurrentHealth);
        if (health == displayedHealth) return;
        displayedHealth = health;
        healthText.text = $"HEALTH   {health:000}";
        healthText.color = health <= 25 ? new Color(1f, 0.38f, 0.33f) : Color.white;
    }

    private int displayedHealth = -1;

    private void HandleWeaponSwitched(string weaponName)
    {
        if (weaponNameText != null)
            weaponNameText.text = weaponName;
    }

    private void BuildWeaponNameLabel()
    {
        Canvas canvas = HudCanvas;
        if (canvas == null) return;

        GameObject go = new GameObject("WeaponNameLabel");
        go.transform.SetParent(canvas.transform, false);
        weaponNameText = go.AddComponent<Text>();
        weaponNameText.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        weaponNameText.fontSize  = 18;
        weaponNameText.fontStyle = FontStyle.Bold;
        weaponNameText.alignment = TextAnchor.LowerRight;
        weaponNameText.color     = new Color(0.85f, 0.85f, 0.85f, 0.90f);
        weaponNameText.text      = "PISTOL";

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(1f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot     = new Vector2(1f, 0f);
        rt.anchoredPosition = new Vector2(-24f, 68f);
        rt.sizeDelta = new Vector2(220f, 28f);
    }

    public void SetVehicleDisplay(bool driving)
    {
        if (crosshairImage != null) crosshairImage.enabled = !driving;
        if (ammoText != null) ammoText.enabled = !driving;
        if (weaponNameText != null) weaponNameText.enabled = !driving;
        if (controlsText != null) controlsText.text = driving ? DriveControls : WalkControls;
    }

    public void SetExplorationDisplay()
    {
        waveText.text = "DISTRICT";
        zombiesLeftText.text = "Scavenge supplies";
    }

    private void HandleWaveStarted(int wave)
    {
        currentWaveNum = wave;
        if (waveText != null) waveText.text = $"WAVE {wave}";
        if (waveSummaryCardObj != null) waveSummaryCardObj.SetActive(false);

        ShowBanner($"WAVE {wave} STARTED!");
    }

    private void HandleWaveCompleted(int wave)
    {
        ShowBanner($"WAVE {wave} CLEARED!");

        if (waveSummaryCardObj != null)
        {
            waveSummaryCardObj.SetActive(true);
            if (summaryTitleText != null) summaryTitleText.text = $"WAVE {wave} CLEARED!";
            UpdateSummaryStatsText();
        }
    }

    private void HandleInterWaveCountdown(float seconds)
    {
        if (seconds > 0f)
        {
            if (waveSummaryCardObj != null && !waveSummaryCardObj.activeSelf)
            {
                waveSummaryCardObj.SetActive(true);
            }

            if (summaryCountdownText != null)
            {
                summaryCountdownText.text = $"Next Wave in: {Mathf.CeilToInt(seconds)}s";
            }
        }
        else
        {
            if (waveSummaryCardObj != null)
            {
                waveSummaryCardObj.SetActive(false);
            }
        }
    }

    private void UpdateSummaryStatsText()
    {
        if (summaryStatsText == null) return;

        int kills = ZombieSpawner.Instance != null ? ZombieSpawner.Instance.TotalKills : 0;
        int score = ZombieSpawner.Instance != null ? ZombieSpawner.Instance.CurrentScore : 0;

        summaryStatsText.text = $"Total Kills: {kills}\nHeadshots: 🎯 {totalHeadshotsCount}\nTotal Score: {score}";
    }

    private void HandleZombiesCountChanged(int active, int totalRemaining)
    {
        if (zombiesLeftText != null)
        {
            zombiesLeftText.text = $"Zombies Left: {totalRemaining}";
        }
    }

    private void HandleScoreChanged(int kills, int score)
    {
        if (scoreKillsText != null)
        {
            scoreKillsText.text = $"Kills: {kills} | Score: {score}";
        }
        UpdateSummaryStatsText();
    }

    private void HandleAmmoChanged(int current, int max)
    {
        if (ammoText != null)
        {
            ammoText.text = $"{current} / {max}";
            ammoText.color = current == 0 ? Color.red : Color.white;
        }
    }

    private void HandleReloadStatusChanged(bool isReloading)
    {
        if (ammoText != null && isReloading)
        {
            ammoText.text = "RELOADING...";
            ammoText.color = Color.yellow;
        }
    }

    private void HandleHitTarget(Vector3 hitPoint)
    {
        if (hitmarkerImage == null) return;

        if (hitmarkerCoroutine != null) StopCoroutine(hitmarkerCoroutine);
        hitmarkerCoroutine = StartCoroutine(HitmarkerFlashRoutine());
    }

    private void HandleHeadshotHit()
    {
        totalHeadshotsCount++;
        if (headshotPopupText == null) return;

        if (headshotCoroutine != null) StopCoroutine(headshotCoroutine);
        headshotCoroutine = StartCoroutine(HeadshotPopupRoutine());
    }

    private void HandleAimStateChanged(bool isAiming)
    {
        if (scopeVignetteImage != null)
        {
            scopeVignetteImage.gameObject.SetActive(isAiming);
        }

        if (crosshairImage != null)
        {
            RectTransform rect = crosshairImage.rectTransform;
            rect.sizeDelta = isAiming ? new Vector2(3, 3) : new Vector2(6, 6);
            crosshairImage.color = new Color(1f, 1f, 1f, isAiming ? 0.65f : 0.9f);
        }
    }

    private IEnumerator HitmarkerFlashRoutine()
    {
        hitmarkerImage.gameObject.SetActive(true);
        hitmarkerImage.color = Color.red;
        yield return new WaitForSeconds(0.08f);
        hitmarkerImage.gameObject.SetActive(false);
    }

    private IEnumerator HeadshotPopupRoutine()
    {
        headshotPopupText.gameObject.SetActive(true);
        headshotPopupText.text = "🎯 HEADSHOT!";
        headshotPopupText.color = Color.yellow;
        yield return new WaitForSeconds(0.6f);
        headshotPopupText.gameObject.SetActive(false);
    }

    private void ShowBanner(string text)
    {
        if (waveBannerText == null) return;

        if (bannerCoroutine != null) StopCoroutine(bannerCoroutine);
        bannerCoroutine = StartCoroutine(BannerRoutine(text));
    }

    private IEnumerator BannerRoutine(string text)
    {
        waveBannerText.gameObject.SetActive(true);
        waveBannerText.text = text;
        yield return new WaitForSeconds(2.5f);
        waveBannerText.gameObject.SetActive(false);
    }

    private void EnsureCanvasAndUIElements()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas == null && waveText != null)
            canvas = waveText.GetComponentInParent<Canvas>();

        if (canvas == null)
        {
            GameObject canvasObj = new GameObject("HUDCanvas");
            canvasObj.transform.SetParent(transform, false);
            canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
        }

        HudCanvas = canvas;
        Font defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (defaultFont == null) defaultFont = Font.CreateDynamicFontFromOSFont("Arial", 14);

        healthText = CreateTextElement("Health", canvas.transform, new Vector2(24, 46),
            Vector2.zero, Vector2.zero, TextAnchor.LowerLeft, 23, Color.white, defaultFont);
        controlsText = CreateTextElement("Controls", canvas.transform, new Vector2(24, 10),
            Vector2.zero, Vector2.zero, TextAnchor.LowerLeft, 13, new Color(0.80f, 0.84f, 0.85f), defaultFont);
        controlsText.text = WalkControls;

        // Top-Left Panel
        if (waveText == null)
            waveText = CreateTextElement("WaveText", canvas.transform, new Vector2(24, -22), new Vector2(0, 1), new Vector2(0, 1), TextAnchor.UpperLeft, 28, Color.yellow, defaultFont);

        if (zombiesLeftText == null)
            zombiesLeftText = CreateTextElement("ZombiesLeftText", canvas.transform, new Vector2(24, -60), new Vector2(0, 1), new Vector2(0, 1), TextAnchor.UpperLeft, 20, Color.white, defaultFont);

        if (scoreKillsText == null)
            scoreKillsText = CreateTextElement("ScoreKillsText", canvas.transform, new Vector2(24, -87), new Vector2(0, 1), new Vector2(0, 1), TextAnchor.UpperLeft, 18, Color.cyan, defaultFont);

        // Bottom-Right Ammo
        if (ammoText == null)
            ammoText = CreateTextElement("AmmoText", canvas.transform, new Vector2(-24, 30), new Vector2(1, 0), new Vector2(1, 0), TextAnchor.LowerRight, 36, Color.white, defaultFont);

        // Top-Center Banner
        if (waveBannerText == null)
            waveBannerText = CreateTextElement("WaveBannerText", canvas.transform, new Vector2(0, -120), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), TextAnchor.UpperCenter, 32, Color.yellow, defaultFont);

        // Headshot Popup Text
        if (headshotPopupText == null)
            headshotPopupText = CreateTextElement("HeadshotPopupText", canvas.transform, new Vector2(0, 80), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter, 26, Color.yellow, defaultFont);

        // Crosshair
        if (crosshairImage == null)
        {
            GameObject crosshairObj = new GameObject("CrosshairDot");
            crosshairObj.transform.SetParent(canvas.transform, false);
            RectTransform rect = crosshairObj.AddComponent<RectTransform>();
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(6, 6);
            crosshairImage = crosshairObj.AddComponent<Image>();
            crosshairImage.color = new Color(1f, 1f, 1f, 0.8f);
        }

        // Hitmarker
        if (hitmarkerImage == null)
        {
            GameObject hitObj = new GameObject("Hitmarker");
            hitObj.transform.SetParent(canvas.transform, false);
            RectTransform rect = hitObj.AddComponent<RectTransform>();
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(18, 18);
            hitmarkerImage = hitObj.AddComponent<Image>();
            hitmarkerImage.color = Color.clear;
            for (int i = 0; i < 4; i++)
            {
                var tick = new GameObject("Hit Tick").AddComponent<Image>();
                tick.transform.SetParent(rect, false);
                tick.color = new Color(1f, 0.76f, 0.52f);
                tick.raycastTarget = false;
                float angle = 45f + i * 90f;
                tick.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
                tick.rectTransform.anchoredPosition = Quaternion.Euler(0f, 0f, angle) * Vector3.right * 9f;
                tick.rectTransform.sizeDelta = new Vector2(7f, 2f);
            }
            hitObj.SetActive(false);
        }

        // Stamina Bar
        if (staminaBarFill == null)
        {
            GameObject bgObj = new GameObject("StaminaBar_BG");
            bgObj.transform.SetParent(canvas.transform, false);
            RectTransform bgRect = bgObj.AddComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0, 0);
            bgRect.anchorMax = new Vector2(0, 0);
            bgRect.pivot = Vector2.zero;
            bgRect.anchoredPosition = new Vector2(24, 36);
            bgRect.sizeDelta = new Vector2(160, 10);
            Image bgImage = bgObj.AddComponent<Image>();
            bgImage.color = new Color(0.1f, 0.1f, 0.1f, 0.6f);

            GameObject fillObj = new GameObject("StaminaBar_Fill");
            fillObj.transform.SetParent(bgObj.transform, false);
            RectTransform fillRect = fillObj.AddComponent<RectTransform>();
            fillRect.anchorMin = new Vector2(0, 0);
            fillRect.anchorMax = new Vector2(1, 1);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            staminaBarFill = fillObj.AddComponent<Image>();
            staminaBarFill.raycastTarget = false;
            staminaBarFill.color = new Color(0.2f, 0.8f, 1f, 0.9f);
        }

        // Wave Summary Card
        if (waveSummaryCardObj == null)
        {
            waveSummaryCardObj = new GameObject("WaveSummaryCard");
            waveSummaryCardObj.transform.SetParent(canvas.transform, false);
            RectTransform cardRect = waveSummaryCardObj.AddComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.anchoredPosition = Vector2.zero;
            cardRect.sizeDelta = new Vector2(340, 220);

            Image cardBg = waveSummaryCardObj.AddComponent<Image>();
            cardBg.color = new Color(0.05f, 0.05f, 0.08f, 0.88f);

            summaryTitleText = CreateTextElement("SummaryTitle", waveSummaryCardObj.transform, new Vector2(0, 80), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter, 24, Color.yellow, defaultFont);
            summaryStatsText = CreateTextElement("SummaryStats", waveSummaryCardObj.transform, new Vector2(0, 10), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter, 18, Color.white, defaultFont);
            summaryCountdownText = CreateTextElement("SummaryCountdown", waveSummaryCardObj.transform, new Vector2(0, -70), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter, 16, Color.cyan, defaultFont);

            waveSummaryCardObj.SetActive(false);
        }
    }

    private Text CreateTextElement(string name, Transform parent, Vector2 pos, Vector2 anchorMin, Vector2 anchorMax, TextAnchor alignment, int fontSize, Color color, Font font)
    {
        GameObject textObj = new GameObject(name);
        textObj.transform.SetParent(parent, false);
        RectTransform rect = textObj.AddComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = anchorMin;
        rect.anchoredPosition = pos;
        rect.sizeDelta = new Vector2(350, 50);

        Text txt = textObj.AddComponent<Text>();
        txt.font = font;
        txt.fontSize = fontSize;
        txt.alignment = alignment;
        txt.color = color;
        txt.raycastTarget = false;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        return txt;
    }
}
