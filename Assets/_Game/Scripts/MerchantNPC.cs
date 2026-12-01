using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Interactive merchant NPC selling weapons, potions, and supplies for coins, and buying loot back.
/// </summary>
public class MerchantNPC : MonoBehaviour, IInteractable
{
    [Serializable]
    public class ShopOffer
    {
        public ItemData item;
        [Min(1)] public int price = 25;
        [Tooltip("-1 = безлімітний запас")]
        public int stock = -1;
    }

    [Header("Merchant Info")]
    public string merchantName = "Торговець Богдан";
    [TextArea] public string greeting = "Ласкаво просимо! Маю зілля, мечі та припаси для мандрівників.";
    public bool snapToGround = true;
    public float groundOffset = 0.95f;

    [Header("Stock")]
    public List<ShopOffer> offers = new List<ShopOffer>();

    public string PromptText => $"Торгувати: {merchantName}";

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
    }

    public bool CanInteract(GameObject interactor) => true;

    public void Interact(GameObject interactor)
    {
        GameHUD.ShowShop(this);
    }

    public bool TryBuy(int offerIndex, GameObject buyer)
    {
        if (buyer == null || offerIndex < 0 || offerIndex >= offers.Count) return false;

        ShopOffer offer = offers[offerIndex];
        if (offer.item == null) return false;
        if (offer.stock == 0)
        {
            GameHUD.ShowToast("Товар закінчився!");
            return false;
        }

        PlayerStats stats = buyer.GetComponent<PlayerStats>();
        Inventory inv = buyer.GetComponent<Inventory>();
        if (stats == null || inv == null) return false;

        int finalPrice = offer.price > 0 ? offer.price : Mathf.Max(1, offer.item.buyPrice);
        if (!stats.SpendCoins(finalPrice))
        {
            GameHUD.ShowToast($"Недостатньо монет (потрібно {finalPrice})!");
            return false;
        }

        if (offer.stock > 0)
        {
            offer.stock--;
        }

        inv.AddItem(offer.item, 1);
        GameHUD.ShowToast($"Куплено: {offer.item.itemName} за {finalPrice} монет");
        return true;
    }

    public bool TrySell(int inventorySlotIndex, GameObject seller)
    {
        if (seller == null) return false;

        PlayerStats stats = seller.GetComponent<PlayerStats>();
        Inventory inv = seller.GetComponent<Inventory>();
        if (stats == null || inv == null) return false;
        if (inventorySlotIndex < 0 || inventorySlotIndex >= inv.items.Count) return false;

        Inventory.Slot slot = inv.items[inventorySlotIndex];
        if (slot.item == null || slot.item.itemType == ItemType.QuestItem)
        {
            GameHUD.ShowToast("Квестові предмети продавати не можна!");
            return false;
        }

        if (inv.equippedWeapon == slot.item && slot.count <= 1)
        {
            inv.equippedWeapon = null;
        }

        int value = slot.item.sellPrice > 0 ? slot.item.sellPrice : Mathf.Max(1, slot.item.buyPrice / 2);
        string soldName = slot.item.itemName;
        if (inv.RemoveItem(slot.item, 1))
        {
            stats.AddCoins(value);
            GameHUD.ShowToast($"Продано: {soldName} (+{value} монет)");
            return true;
        }
        return false;
    }
}
