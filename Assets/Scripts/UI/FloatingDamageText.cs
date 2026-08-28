using UnityEngine;
using UnityEngine.UI;

public class FloatingDamageText : MonoBehaviour
{
    private static Font defaultFont;
    private Text textComponent;
    private Vector3 floatVelocity = new Vector3(0f, 1.2f, 0f);
    private float lifetime = 0.7f;
    private float timer;
    private Color startColor;

    public static void Spawn(Vector3 worldPosition, float damageAmount, bool isHeadshot)
    {
        GameObject textObj = new GameObject("DamageText_FX");
        textObj.transform.position = worldPosition + Vector3.up * 1.5f + Random.insideUnitSphere * 0.2f;

        Canvas canvas = textObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 100;

        RectTransform rect = textObj.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(200, 50);
        rect.localScale = Vector3.one * 0.015f;

        if (defaultFont == null)
        {
            defaultFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (defaultFont == null)
            {
                defaultFont = Font.CreateDynamicFontFromOSFont("Arial", 24);
            }
        }

        Text txt = textObj.AddComponent<Text>();
        txt.font = defaultFont;
        txt.fontSize = isHeadshot ? 28 : 22;
        txt.fontStyle = isHeadshot ? FontStyle.Bold : FontStyle.Normal;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.color = isHeadshot ? Color.yellow : new Color(1f, 0.35f, 0.15f);
        txt.text = isHeadshot ? $"🎯 {Mathf.RoundToInt(damageAmount)}" : $"{Mathf.RoundToInt(damageAmount)}";

        FloatingDamageText script = textObj.AddComponent<FloatingDamageText>();
        script.textComponent = txt;
        script.startColor = txt.color;
    }

    private void Update()
    {
        timer += Time.deltaTime;
        transform.position += floatVelocity * Time.deltaTime;

        // Face camera
        if (Camera.main != null)
        {
            Vector3 lookDir = transform.position - Camera.main.transform.position;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir);
            }
        }

        if (textComponent != null)
        {
            float alpha = Mathf.Clamp01(1f - (timer / lifetime));
            textComponent.color = new Color(startColor.r, startColor.g, startColor.b, alpha);
        }

        if (timer >= lifetime)
        {
            Destroy(gameObject);
        }
    }
}
