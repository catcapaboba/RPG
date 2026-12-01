using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lightweight world-space floating damage/heal number that faces the camera and fades out.
/// </summary>
public class DamagePopup : MonoBehaviour
{
    private Text label;
    private float elapsed;
    private const float Duration = 0.85f;
    private Vector3 floatVelocity;
    private Color baseColor;

    public static void Spawn(Vector3 worldPos, float amount, bool isHeavy = false, bool isHeal = false)
    {
        GameObject go = new GameObject("DamagePopup");
        go.transform.position = worldPos + new Vector3(Random.Range(-0.25f, 0.25f), 0.35f, Random.Range(-0.25f, 0.25f));

        Canvas canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;

        RectTransform rt = go.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(200f, 80f);
        float scale = isHeavy ? 0.015f : 0.011f;
        go.transform.localScale = Vector3.one * scale;

        GameObject textGo = new GameObject("Text");
        textGo.transform.SetParent(go.transform, false);
        RectTransform trt = textGo.AddComponent<RectTransform>();
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = Vector2.zero;
        trt.offsetMax = Vector2.zero;

        Text text = textGo.AddComponent<Text>();
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        text.font = font;
        text.alignment = TextAnchor.MiddleCenter;
        text.fontSize = isHeavy ? 44 : 34;
        text.fontStyle = isHeavy ? FontStyle.Bold : FontStyle.Normal;

        int rounded = Mathf.RoundToInt(amount);
        text.text = isHeal ? $"+{rounded}" : isHeavy ? $"{rounded}!" : $"-{rounded}";

        Color col = isHeal
            ? new Color(0.35f, 1f, 0.45f, 1f)
            : isHeavy
                ? new Color(1f, 0.72f, 0.18f, 1f)
                : new Color(1f, 0.35f, 0.3f, 1f);
        text.color = col;

        Outline outline = textGo.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
        outline.effectDistance = new Vector2(2f, -2f);

        DamagePopup popup = go.AddComponent<DamagePopup>();
        popup.label = text;
        popup.baseColor = col;
        popup.floatVelocity = new Vector3(Random.Range(-0.3f, 0.3f), isHeavy ? 1.5f : 1.15f, Random.Range(-0.3f, 0.3f));
    }

    private void Update()
    {
        elapsed += Time.deltaTime;
        if (elapsed >= Duration)
        {
            Destroy(gameObject);
            return;
        }

        transform.position += floatVelocity * Time.deltaTime;
        floatVelocity.y = Mathf.Max(0.2f, floatVelocity.y - Time.deltaTime * 0.9f);

        Camera cam = Camera.main;
        if (cam != null)
        {
            transform.rotation = Quaternion.LookRotation(transform.position - cam.transform.position);
        }

        if (label != null)
        {
            Color c = baseColor;
            c.a = 1f - Mathf.Clamp01(elapsed / Duration);
            label.color = c;
        }
    }
}
