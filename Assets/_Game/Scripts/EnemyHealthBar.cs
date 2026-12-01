using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// World-space health bar floating above an EnemyAI instance.
/// </summary>
public class EnemyHealthBar : MonoBehaviour
{
    private EnemyAI enemy;
    private GameObject canvasGo;
    private Image fillImage;
    private Text nameText;
    private Camera mainCam;

    public void Initialize(EnemyAI owner, float heightOffset = 1.55f)
    {
        enemy = owner;

        canvasGo = new GameObject("EnemyHP_Canvas");
        canvasGo.transform.SetParent(owner.transform, false);
        canvasGo.transform.localPosition = new Vector3(0f, heightOffset, 0f);
        canvasGo.transform.localScale = Vector3.one * 0.01f;

        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 15;

        RectTransform crt = canvasGo.GetComponent<RectTransform>();
        crt.sizeDelta = new Vector2(180f, 44f);

        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");

        GameObject nameGo = new GameObject("Name");
        nameGo.transform.SetParent(canvasGo.transform, false);
        RectTransform nrt = nameGo.AddComponent<RectTransform>();
        nrt.anchorMin = new Vector2(0f, 0.45f);
        nrt.anchorMax = new Vector2(1f, 1f);
        nrt.offsetMin = Vector2.zero;
        nrt.offsetMax = Vector2.zero;
        nameText = nameGo.AddComponent<Text>();
        nameText.font = font;
        nameText.text = owner.enemyName;
        nameText.fontSize = 18;
        nameText.alignment = TextAnchor.MiddleCenter;
        nameText.color = Color.white;
        Outline outline = nameGo.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.9f);

        GameObject bgGo = new GameObject("BG");
        bgGo.transform.SetParent(canvasGo.transform, false);
        RectTransform brt = bgGo.AddComponent<RectTransform>();
        brt.anchorMin = new Vector2(0.05f, 0.08f);
        brt.anchorMax = new Vector2(0.95f, 0.42f);
        brt.offsetMin = Vector2.zero;
        brt.offsetMax = Vector2.zero;
        Image bg = bgGo.AddComponent<Image>();
        bg.color = new Color(0.1f, 0.1f, 0.12f, 0.88f);

        GameObject fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(bgGo.transform, false);
        RectTransform frt = fillGo.AddComponent<RectTransform>();
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(2f, 2f);
        frt.offsetMax = new Vector2(-2f, -2f);
        fillImage = fillGo.AddComponent<Image>();
        fillImage.color = new Color(0.88f, 0.22f, 0.22f, 1f);
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = (int)Image.OriginHorizontal.Left;
        fillImage.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f));
    }

    private void LateUpdate()
    {
        if (enemy == null || canvasGo == null) return;

        if (enemy.IsDead)
        {
            canvasGo.SetActive(false);
            return;
        }

        if (mainCam == null) mainCam = Camera.main;
        if (mainCam == null) return;

        float dist = Vector3.Distance(mainCam.transform.position, enemy.transform.position);
        bool visible = dist <= 22f && (enemy.Health < enemy.MaxHealth || dist <= 12f);
        canvasGo.SetActive(visible);

        if (!visible) return;

        canvasGo.transform.rotation = Quaternion.LookRotation(canvasGo.transform.position - mainCam.transform.position);
        if (fillImage != null)
        {
            fillImage.fillAmount = enemy.MaxHealth > 0f ? enemy.Health / enemy.MaxHealth : 0f;
        }
        if (nameText != null && nameText.text != enemy.enemyName)
        {
            nameText.text = enemy.enemyName;
        }
    }
}
