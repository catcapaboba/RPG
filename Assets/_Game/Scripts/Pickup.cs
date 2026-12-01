using UnityEngine;

/// <summary>
/// Collectible world item (coin, potion, weapon, or quest item).
/// </summary>
public class Pickup : MonoBehaviour, IInteractable
{
    public enum Kind
    {
        Coin,
        Item
    }

    public Kind kind = Kind.Coin;
    public int coinAmount = 10;
    public int xpReward = 5;
    public ItemData itemData;
    public int itemAmount = 1;

    [Header("Behavior")]
    public bool pickupOnTouch = true;
    public bool snapToGround = true;
    public float groundOffset = 0.6f;
    public float spinSpeed = 75f;
    public float bobAmplitude = 0.12f;

    private Vector3 basePos;
    private bool collected;

    public string PromptText => kind == Kind.Coin
        ? $"Взяти монети (+{coinAmount})"
        : $"Підібрати {(itemData != null ? itemData.itemName : "предмет")}";

    private void Awake()
    {
        int interactableLayer = LayerMask.NameToLayer("Interactable");
        if (interactableLayer >= 0 && gameObject.layer == 0)
        {
            gameObject.layer = interactableLayer;
        }
    }

    private void Start()
    {
        if (snapToGround)
        {
            GroundSnap.SnapTransform(transform, groundOffset);
        }
        basePos = transform.position;
    }

    private void Update()
    {
        if (spinSpeed != 0f)
        {
            transform.Rotate(Vector3.up, spinSpeed * Time.deltaTime, Space.World);
        }
        if (bobAmplitude > 0f)
        {
            float y = Mathf.Sin(Time.time * 2.5f) * bobAmplitude;
            transform.position = basePos + Vector3.up * y;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!pickupOnTouch || collected) return;
        if (!other.CompareTag("Player")) return;

        Collect(other.gameObject);
    }

    public bool CanInteract(GameObject interactor) => !collected;

    public void Interact(GameObject interactor)
    {
        if (collected) return;
        Collect(interactor);
    }

    private void Collect(GameObject player)
    {
        collected = true;

        PlayerStats stats = player.GetComponent<PlayerStats>();
        Inventory inv = player.GetComponent<Inventory>();

        if (kind == Kind.Coin)
        {
            if (stats != null)
            {
                stats.AddCoins(coinAmount);
                stats.AddXp(xpReward);
            }
        }
        else if (itemData != null)
        {
            if (inv != null)
            {
                inv.AddItem(itemData, itemAmount);
            }
            if (stats != null && xpReward > 0)
            {
                stats.AddXp(xpReward);
            }
        }

        Destroy(gameObject);
    }
}
