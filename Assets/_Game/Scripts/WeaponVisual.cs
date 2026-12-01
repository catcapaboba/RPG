using UnityEngine;

/// <summary>
/// Renders a simple first-person weapon model in the player's hand and animates swings.
/// </summary>
public class WeaponVisual : MonoBehaviour
{
    private static readonly int ColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorPropId = Shader.PropertyToID("_Color");

    public Transform weaponPivot;
    private Inventory inventory;
    private Renderer bladeRenderer;
    private Renderer guardRenderer;
    private GameObject swordRoot;
    private GameObject fistRoot;

    private Vector3 restLocalPos = new Vector3(0.42f, -0.34f, 0.65f);
    private Vector3 restLocalEuler = new Vector3(14f, -18f, 8f);
    private float swingTimer;
    private float swingDuration = 0.28f;
    private bool heavySwing;

    private void Awake()
    {
        inventory = GetComponentInParent<Inventory>();
        BuildVisuals();
    }

    private void OnEnable()
    {
        if (inventory != null)
        {
            inventory.OnInventoryChanged += RefreshWeaponAppearance;
        }
        RefreshWeaponAppearance();
    }

    private void OnDisable()
    {
        if (inventory != null)
        {
            inventory.OnInventoryChanged -= RefreshWeaponAppearance;
        }
    }

    private void Update()
    {
        if (weaponPivot == null) return;

        if (swingTimer > 0f)
        {
            swingTimer = Mathf.Max(0f, swingTimer - Time.deltaTime);
            float t = 1f - (swingTimer / swingDuration);
            float curve = Mathf.Sin(t * Mathf.PI);

            Vector3 swingPosOffset = heavySwing
                ? new Vector3(-0.34f * curve, -0.05f * curve, 0.36f * curve)
                : new Vector3(-0.24f * curve, -0.08f * curve, 0.25f * curve);
            Vector3 swingRotOffset = heavySwing
                ? new Vector3(68f * curve, -42f * curve, 58f * curve)
                : new Vector3(52f * curve, -28f * curve, 38f * curve);

            weaponPivot.localPosition = restLocalPos + swingPosOffset;
            weaponPivot.localRotation = Quaternion.Euler(restLocalEuler + swingRotOffset);
        }
        else
        {
            float bob = Mathf.Sin(Time.time * 2.2f) * 0.008f;
            weaponPivot.localPosition = Vector3.Lerp(weaponPivot.localPosition, restLocalPos + Vector3.up * bob, Time.deltaTime * 14f);
            weaponPivot.localRotation = Quaternion.Slerp(weaponPivot.localRotation, Quaternion.Euler(restLocalEuler), Time.deltaTime * 14f);
        }
    }

    public void PlaySwing(bool isHeavy)
    {
        heavySwing = isHeavy;
        swingDuration = isHeavy ? 0.36f : 0.24f;
        swingTimer = swingDuration;
    }

    public void RefreshWeaponAppearance()
    {
        ItemData weapon = inventory != null ? inventory.equippedWeapon : null;
        bool hasWeapon = weapon != null;

        if (swordRoot != null) swordRoot.SetActive(hasWeapon);
        if (fistRoot != null) fistRoot.SetActive(!hasWeapon);

        if (hasWeapon && bladeRenderer != null)
        {
            Color bladeColor = weapon.power >= 40f
                ? new Color(0.55f, 0.82f, 1f, 1f)
                : weapon.power >= 28f
                    ? new Color(0.86f, 0.9f, 0.96f, 1f)
                    : new Color(0.66f, 0.7f, 0.75f, 1f);

            SetRendererColor(bladeRenderer, bladeColor);
            if (guardRenderer != null)
            {
                Color guardColor = weapon.power >= 40f
                    ? new Color(0.92f, 0.74f, 0.22f, 1f)
                    : new Color(0.42f, 0.31f, 0.2f, 1f);
                SetRendererColor(guardRenderer, guardColor);
            }
        }
    }

    private void BuildVisuals()
    {
        if (weaponPivot == null)
        {
            GameObject pivotGo = new GameObject("WeaponPivot");
            pivotGo.transform.SetParent(transform, false);
            pivotGo.transform.localPosition = restLocalPos;
            pivotGo.transform.localRotation = Quaternion.Euler(restLocalEuler);
            weaponPivot = pivotGo.transform;
        }

        // Sword model
        swordRoot = new GameObject("EquippedSword");
        swordRoot.transform.SetParent(weaponPivot, false);

        GameObject grip = CreatePart("Grip", swordRoot.transform, PrimitiveType.Cylinder,
            new Vector3(0f, -0.14f, 0f), new Vector3(0.045f, 0.12f, 0.045f), new Color(0.28f, 0.18f, 0.1f, 1f));
        Destroy(grip.GetComponent<Collider>());

        GameObject guard = CreatePart("Guard", swordRoot.transform, PrimitiveType.Cube,
            new Vector3(0f, -0.02f, 0f), new Vector3(0.18f, 0.035f, 0.055f), new Color(0.45f, 0.34f, 0.2f, 1f));
        Destroy(guard.GetComponent<Collider>());
        guardRenderer = guard.GetComponent<Renderer>();

        GameObject blade = CreatePart("Blade", swordRoot.transform, PrimitiveType.Cube,
            new Vector3(0f, 0.3f, 0f), new Vector3(0.055f, 0.6f, 0.02f), new Color(0.72f, 0.76f, 0.82f, 1f));
        Destroy(blade.GetComponent<Collider>());
        bladeRenderer = blade.GetComponent<Renderer>();

        // Fist model when unarmed
        fistRoot = new GameObject("UnarmedFist");
        fistRoot.transform.SetParent(weaponPivot, false);
        GameObject fist = CreatePart("FistMesh", fistRoot.transform, PrimitiveType.Sphere,
            new Vector3(0f, -0.04f, 0.05f), new Vector3(0.12f, 0.12f, 0.14f), new Color(0.84f, 0.67f, 0.54f, 1f));
        Destroy(fist.GetComponent<Collider>());
    }

    private static GameObject CreatePart(string name, Transform parent, PrimitiveType type, Vector3 localPos, Vector3 localScale, Color color)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        Renderer rend = go.GetComponent<Renderer>();
        if (rend != null)
        {
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit != null)
            {
                rend.sharedMaterial = new Material(urpLit);
            }
            SetRendererColor(rend, color);
        }
        return go;
    }

    private static void SetRendererColor(Renderer rend, Color color)
    {
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        rend.GetPropertyBlock(block);
        block.SetColor(ColorPropId, color);
        block.SetColor(LegacyColorPropId, color);
        rend.SetPropertyBlock(block);
    }
}
