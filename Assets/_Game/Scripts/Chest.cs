using UnityEngine;

/// <summary>
/// Interactive loot chest that grants coins, XP, and an optional item once without leaking material instances.
/// </summary>
public class Chest : MonoBehaviour, IInteractable
{
    private static readonly int ColorPropId = Shader.PropertyToID("_BaseColor");
    private static readonly int LegacyColorPropId = Shader.PropertyToID("_Color");

    public int coinReward = 35;
    public int xpReward = 25;
    public ItemData itemReward;
    public int itemCount = 1;
    public bool snapToGround = true;
    public float groundOffset = 0.45f;

    private bool opened;

    public string PromptText => opened ? "Скриня порожня" : "Відкрити скриню";

    private void Start()
    {
        if (snapToGround)
        {
            GroundSnap.SnapTransform(transform, groundOffset);
        }
    }

    public bool CanInteract(GameObject interactor) => !opened;

    public void Interact(GameObject interactor)
    {
        if (opened) return;
        opened = true;

        PlayerStats stats = interactor.GetComponent<PlayerStats>();
        if (stats != null)
        {
            stats.AddCoins(coinReward);
            stats.AddXp(xpReward);
        }

        Inventory inv = interactor.GetComponent<Inventory>();
        if (inv != null && itemReward != null)
        {
            inv.AddItem(itemReward, itemCount);
        }

        Renderer rend = GetComponentInChildren<Renderer>();
        if (rend != null)
        {
            MaterialPropertyBlock block = new MaterialPropertyBlock();
            rend.GetPropertyBlock(block);
            Color openedColor = new Color(0.35f, 0.3f, 0.25f, 1f);
            block.SetColor(ColorPropId, openedColor);
            block.SetColor(LegacyColorPropId, openedColor);
            rend.SetPropertyBlock(block);
        }
    }
}
