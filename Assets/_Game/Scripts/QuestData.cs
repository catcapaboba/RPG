using UnityEngine;

public enum QuestGoalType
{
    CollectItems = 0,
    DefeatEnemies = 1
}

/// <summary>
/// ScriptableObject defining a quest, its objective, dialogues, rewards, and optional follow-up quest.
/// </summary>
[CreateAssetMenu(fileName = "NewQuest", menuName = "RPG/Quest Data")]
public class QuestData : ScriptableObject
{
    [Header("Identity")]
    public string questId = "quest_crystals";
    public string title = "Лісові кристали";
    [TextArea] public string description = "Збери 3 лісові кристали для Старости табору.";

    [Header("Dialogue")]
    [TextArea] public string introText = "Вітаю, мандрівнику! Принеси мені 3 кристали — отримаєш золото і досвід!";
    [TextArea] public string progressText = "Знайдено ще не все. Повертайся, коли виконаєш завдання!";
    [TextArea] public string completeText = "Чудова робота! Ось твоя нагорода, герою.";

    [Header("Objective")]
    public QuestGoalType goalType = QuestGoalType.CollectItems;
    public ItemData requiredItem;
    public string requiredEnemyNameFilter = "";
    [Min(1)] public int requiredAmount = 3;

    [Header("Rewards")]
    public int rewardCoins = 75;
    public int rewardXp = 80;
    public ItemData rewardItem;
    [Min(1)] public int rewardItemCount = 1;

    [Header("Chain")]
    public QuestData nextQuest;
}
