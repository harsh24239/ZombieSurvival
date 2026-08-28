using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Full-screen Game Over / Score screen shown when the player dies.
/// Displays: Kills, Score, Wave Reached, and High Score (saved via PlayerPrefs).
/// Buttons: Restart (reloads scene) and Quit.
/// Subscribes to PlayerHealth.Death event — works automatically.
/// </summary>
public class GameOverScreen : MonoBehaviour
{
    // ── UI refs (all built at runtime) ────────────────────────────
    private Canvas   canvas;
    private CanvasGroup group;
    private Text     titleText, killsText, scoreText, waveText, highScoreText, tipText;
    private Button   restartBtn, quitBtn;

    private bool isShowing;

    // ── PlayerPrefs key ───────────────────────────────────────────
    private const string HiScoreKey = "ZS_HighScore";
    private const string HiKillsKey = "ZS_HighKills";

    // ─────────────────────────────────────────────────────────────

    private void Awake()
    {
        BuildUI();
        group.alpha = 0f;
        canvas.gameObject.SetActive(false);
    }

    private void Start()
    {
        PlayerHealth ph = FindAnyObjectByType<PlayerHealth>();
        if (ph != null) ph.Death += Show;
    }

    private void OnDestroy()
    {
        PlayerHealth ph = FindAnyObjectByType<PlayerHealth>();
        if (ph != null) ph.Death -= Show;
    }

    // ─────────────────────────────────────────────────────────────
    //  SHOW
    // ─────────────────────────────────────────────────────────────

    private void Show()
    {
        if (isShowing) return;
        isShowing = true;

        // Gather stats from ZombieSpawner singleton
        int kills = ZombieSpawner.Instance != null ? ZombieSpawner.Instance.TotalKills    : 0;
        int score = ZombieSpawner.Instance != null ? ZombieSpawner.Instance.CurrentScore  : 0;
        int wave  = ZombieSpawner.Instance != null ? ZombieSpawner.Instance.CurrentWave   : 1;

        // Update high scores
        int bestScore = PlayerPrefs.GetInt(HiScoreKey, 0);
        int bestKills = PlayerPrefs.GetInt(HiKillsKey, 0);
        if (score > bestScore) { bestScore = score; PlayerPrefs.SetInt(HiScoreKey, bestScore); }
        if (kills > bestKills) { bestKills = kills; PlayerPrefs.SetInt(HiKillsKey, bestKills); }
        PlayerPrefs.Save();

        // Populate text
        killsText.text     = $"ZOMBIES KILLED\n<size=52><b>{kills}</b></size>";
        scoreText.text     = $"SCORE\n<size=52><b>{score:N0}</b></size>";
        waveText.text      = $"WAVES SURVIVED\n<size=52><b>{wave}</b></size>";
        highScoreText.text = $"HIGH SCORE  {bestScore:N0}   •   BEST KILLS  {bestKills}";

        bool isNewBest = score >= bestScore || kills >= bestKills;
        tipText.text = isNewBest ? "🏆  NEW PERSONAL BEST!" : "Press  RESTART  to try again";

        canvas.gameObject.SetActive(true);

        // Unlock cursor
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible   = true;

        StartCoroutine(FadeIn());
    }

    private IEnumerator FadeIn()
    {
        float t = 0f;
        while (t < 1.2f)
        {
            t += Time.unscaledDeltaTime;
            group.alpha = Mathf.Clamp01(t / 1.2f);
            yield return null;
        }
    }

    // ─────────────────────────────────────────────────────────────
    //  BUTTONS
    // ─────────────────────────────────────────────────────────────

    private void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void Quit()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // ─────────────────────────────────────────────────────────────
    //  BUILD UI
    // ─────────────────────────────────────────────────────────────

    private void BuildUI()
    {
        // Dedicated canvas (above everything)
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode  = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        gameObject.AddComponent<CanvasScaler>();
        gameObject.AddComponent<GraphicRaycaster>();

        group = gameObject.AddComponent<CanvasGroup>();
        group.interactable = true;
        group.blocksRaycasts = true;

        // Full-screen dark overlay
        Image bg = MakeImage("BG", transform, new Color(0.02f, 0.01f, 0.01f, 0.97f));
        StretchFull(bg.rectTransform);

        // Vertical red stripe accent left
        Image stripe = MakeImage("Stripe", transform, new Color(0.72f, 0.06f, 0.06f, 0.90f));
        RectTransform sr = stripe.rectTransform;
        sr.anchorMin = new Vector2(0f, 0f); sr.anchorMax = new Vector2(0f, 1f);
        sr.pivot     = new Vector2(0f, 0.5f);
        sr.offsetMin = sr.offsetMax = Vector2.zero;
        sr.sizeDelta = new Vector2(6f, 0f);

        // ── Title ────────────────────────────────────────────────
        titleText = MakeText("Title", transform,
            "<color=#CC1111>GAME</color>  <color=#FFFFFF>OVER</color>",
            72, FontStyle.Bold, TextAnchor.UpperCenter);
        Anchor(titleText.rectTransform, new Vector2(0.5f,1f), new Vector2(0.5f,1f),
               new Vector2(0f,-80f), new Vector2(700f, 90f));

        // ── Stats row ────────────────────────────────────────────
        killsText = MakeText("Kills", transform, "", 20, FontStyle.Normal, TextAnchor.MiddleCenter);
        killsText.color = new Color(0.90f, 0.30f, 0.30f);
        Anchor(killsText.rectTransform, new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f),
               new Vector2(-280f, 80f), new Vector2(240f, 120f));

        scoreText = MakeText("Score", transform, "", 20, FontStyle.Normal, TextAnchor.MiddleCenter);
        scoreText.color = new Color(1f, 0.85f, 0.25f);
        Anchor(scoreText.rectTransform, new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f),
               new Vector2(0f, 80f), new Vector2(240f, 120f));

        waveText = MakeText("Wave", transform, "", 20, FontStyle.Normal, TextAnchor.MiddleCenter);
        waveText.color = new Color(0.40f, 0.85f, 1.00f);
        Anchor(waveText.rectTransform, new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f),
               new Vector2(280f, 80f), new Vector2(240f, 120f));

        // Divider line
        Image div = MakeImage("Divider", transform, new Color(0.5f,0.5f,0.5f,0.30f));
        Anchor(div.rectTransform, new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f),
               new Vector2(0f, 18f), new Vector2(650f, 1.5f));

        // ── High score ────────────────────────────────────────────
        highScoreText = MakeText("HiScore", transform, "", 15, FontStyle.Normal, TextAnchor.MiddleCenter);
        highScoreText.color = new Color(0.70f, 0.70f, 0.70f);
        Anchor(highScoreText.rectTransform, new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f),
               new Vector2(0f, -30f), new Vector2(650f, 36f));

        // ── Tip / personal best ───────────────────────────────────
        tipText = MakeText("Tip", transform, "", 17, FontStyle.Italic, TextAnchor.MiddleCenter);
        tipText.color = new Color(1f, 0.85f, 0.35f);
        Anchor(tipText.rectTransform, new Vector2(0.5f,0.5f), new Vector2(0.5f,0.5f),
               new Vector2(0f, -75f), new Vector2(600f, 36f));

        // ── Buttons ───────────────────────────────────────────────
        restartBtn = MakeButton("Restart", transform, "RESTART",
            new Color(0.72f, 0.06f, 0.06f), new Color(0.90f, 0.12f, 0.12f),
            new Vector2(-100f, -160f), new Vector2(200f, 52f));
        restartBtn.onClick.AddListener(Restart);

        quitBtn = MakeButton("Quit", transform, "QUIT",
            new Color(0.18f, 0.18f, 0.20f), new Color(0.28f, 0.28f, 0.32f),
            new Vector2(100f, -160f), new Vector2(200f, 52f));
        quitBtn.onClick.AddListener(Quit);
    }

    // ─────────────────────────────────────────────────────────────
    //  UI HELPERS
    // ─────────────────────────────────────────────────────────────

    private Image MakeImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    private Text MakeText(string name, Transform parent, string content,
                           int size, FontStyle style, TextAnchor anchor)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font      = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text      = content;
        t.fontSize  = size;
        t.fontStyle = style;
        t.alignment = anchor;
        t.color     = Color.white;
        t.supportRichText = true;
        return t;
    }

    private Button MakeButton(string name, Transform parent, string label,
                               Color normalColor, Color hoverColor,
                               Vector2 offset, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img    = go.AddComponent<Image>();
        img.color    = normalColor;
        Button btn   = go.AddComponent<Button>();

        ColorBlock cb        = btn.colors;
        cb.normalColor       = normalColor;
        cb.highlightedColor  = hoverColor;
        cb.pressedColor      = Color.Lerp(normalColor, Color.black, 0.3f);
        cb.selectedColor     = hoverColor;
        btn.colors           = cb;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot     = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = size;

        // Label
        Text lbl    = MakeText(name + "_Label", go.transform, label, 18, FontStyle.Bold, TextAnchor.MiddleCenter);
        lbl.color   = Color.white;
        StretchFull(lbl.rectTransform);

        return btn;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static void Anchor(RectTransform rt, Vector2 ancMin, Vector2 ancMax,
                                Vector2 pos, Vector2 size)
    {
        rt.anchorMin = ancMin; rt.anchorMax = ancMax;
        rt.pivot     = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }
}
