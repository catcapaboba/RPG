using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Slot-based inventory supporting healing/stamina potions, weapons, and quest items.
/// </summary>
public class Inventory : MonoBehaviour
{
    [Serializable]
    public class Slot
    {
        public ItemData item;
        public int count;
    }

    public List<Slot> items = new List<Slot>();
    public ItemData equippedWeapon;

    private PlayerStats stats;

    public event Action OnInventoryChanged;

    public float EquippedDamageBonus => equippedWeapon != null ? equippedWeapon.power : 0f;

    private void Awake()
    {
        stats = GetComponent<PlayerStats>();
    }

    public void AddItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return;

        Slot existing = items.Find(s => s.item == item);
        if (existing != null)
        {
            existing.count += amount;
        }
        else
        {
            items.Add(new Slot { item = item, count = amount });
        }

        if (item.itemType == ItemType.Weapon && (equippedWeapon == null || item.power > equippedWeapon.power))
        {
            equippedWeapon = item;
            GameHUD.ShowToast($"Екіпіровано: {item.itemName} (+{item.power} шкоди)");
        }
        else
        {
            GameHUD.ShowToast($"+{amount} {item.itemName}");
        }

        OnInventoryChanged?.Invoke();
    }

    public int GetItemCount(ItemData item)
    {
        if (item == null) return 0;
        Slot slot = items.Find(s => s.item == item);
        return slot != null ? slot.count : 0;
    }

    public bool RemoveItem(ItemData item, int amount = 1)
    {
        if (item == null || amount <= 0) return false;

        Slot slot = items.Find(s => s.item == item);
        if (slot == null || slot.count < amount) return false;

        slot.count -= amount;
        if (slot.count <= 0)
        {
            items.Remove(slot);
        }

        OnInventoryChanged?.Invoke();
        return true;
    }

    public bool UseSlot(int index)
    {
        if (index < 0 || index >= items.Count) return false;

        Slot slot = items[index];
        if (slot.item == null) return false;

        switch (slot.item.itemType)
        {
            case ItemType.Potion:
                if (stats != null && stats.Heal(slot.item.power))
                {
                    GameHUD.ShowToast($"Використано: {slot.item.itemName} (+{slot.item.power} HP)");
                    DamagePopup.Spawn(transform.position + Vector3.up * 1.4f, slot.item.power, false, true);
                    RemoveItem(slot.item, 1);
                    return true;
                }
                GameHUD.ShowToast("Здоров'я вже повне!");
                return false;

            case ItemType.StaminaPotion:
                if (stats != null && stats.RestoreStamina(slot.item.power))
                {
                    GameHUD.ShowToast($"Використано: {slot.item.itemName} (+{slot.item.power} стаміни)");
                    RemoveItem(slot.item, 1);
                    return true;
                }
                GameHUD.ShowToast("Стаміна вже повна!");
                return false;

            case ItemType.Weapon:
                equippedWeapon = slot.item;
                GameHUD.ShowToast($"Зброя: {slot.item.itemName} (+{slot.item.power} шкоди)");
                OnInventoryChanged?.Invoke();
                return true;

            default:
                return false;
        }
    }

    public bool UseFirstPotion()
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i].item != null && items[i].item.itemType == ItemType.Potion)
            {
                return UseSlot(i);
            }
        }
        GameHUD.ShowToast("Немає зілля лікування!");
        return false;
    }
}
