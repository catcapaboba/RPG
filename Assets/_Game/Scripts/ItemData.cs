using UnityEngine;

public enum ItemType
{
    Potion = 0,
    Weapon = 1,
    QuestItem = 2,
    Misc = 3,
    StaminaPotion = 4
}

/// <summary>
/// ScriptableObject describing an RPG item (potion, stamina potion, weapon, quest item, or misc).
/// </summary>
[CreateAssetMenu(fileName = "NewItem", menuName = "RPG/Item Data")]
public class ItemData : ScriptableObject
{
    public string itemName = "Зілля лікування";
    public ItemType itemType = ItemType.Potion;
    public float power = 35f;
    [Min(0)] public int buyPrice = 25;
    [Min(0)] public int sellPrice = 10;
    [TextArea] public string description = "Відновлює здоров'я.";
}
