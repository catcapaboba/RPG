using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Central event-driven tracker for active and completed quests.
/// </summary>
public class QuestManager : MonoBehaviour
{
    [Serializable]
    public class ActiveQuestState
    {
        public QuestData data;
        public int killCount;

        public int GetCurrentCount(Inventory inventory)
        {
            if (data == null) return 0;
            if (data.goalType == QuestGoalType.DefeatEnemies)
            {
                return killCount;
            }
            return inventory != null ? inventory.GetItemCount(data.requiredItem) : 0;
        }

        public bool IsGoalMet(Inventory inventory)
        {
            return data != null && GetCurrentCount(inventory) >= data.requiredAmount;
        }
    }

    private static QuestManager instance;
    public static QuestManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<QuestManager>();
                if (instance == null)
                {
                    GameObject go = new GameObject("QuestManager");
                    instance = go.AddComponent<QuestManager>();
                }
            }
            return instance;
        }
    }

    private readonly List<ActiveQuestState> activeQuests = new List<ActiveQuestState>();
    private readonly HashSet<string> completedQuestIds = new HashSet<string>();

    private Inventory playerInventory;
    private PlayerStats playerStats;

    public IReadOnlyList<ActiveQuestState> ActiveQuests => activeQuests;
    public event Action OnQuestsChanged;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        BindPlayer();
    }

    private void OnEnable()
    {
        EnemyAI.OnAnyEnemyKilled += HandleEnemyKilled;
        BindPlayer();
        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged += HandleInventoryChanged;
        }
    }

    private void OnDisable()
    {
        EnemyAI.OnAnyEnemyKilled -= HandleEnemyKilled;
        if (playerInventory != null)
        {
            playerInventory.OnInventoryChanged -= HandleInventoryChanged;
        }
    }

    public bool IsActive(QuestData quest)
    {
        if (quest == null) return false;
        return activeQuests.Exists(q => q.data == quest);
    }

    public bool IsCompleted(QuestData quest)
    {
        if (quest == null) return false;
        string id = string.IsNullOrEmpty(quest.questId) ? quest.title : quest.questId;
        return completedQuestIds.Contains(id);
    }

    public int GetProgressCount(QuestData quest)
    {
        ActiveQuestState state = activeQuests.Find(q => q.data == quest);
        return state != null ? state.GetCurrentCount(playerInventory) : 0;
    }

    public bool CanComplete(QuestData quest)
    {
        ActiveQuestState state = activeQuests.Find(q => q.data == quest);
        return state != null && state.IsGoalMet(playerInventory);
    }

    public void AcceptQuest(QuestData quest)
    {
        if (quest == null || IsActive(quest) || IsCompleted(quest)) return;

        BindPlayer();
        activeQuests.Add(new ActiveQuestState { data = quest, killCount = 0 });
        GameHUD.ShowToast($"Новий квест: {quest.title}");
        OnQuestsChanged?.Invoke();
    }

    public bool CompleteQuest(QuestData quest)
    {
        ActiveQuestState state = activeQuests.Find(q => q.data == quest);
        if (state == null || !state.IsGoalMet(playerInventory)) return false;

        BindPlayer();

        if (quest.goalType == QuestGoalType.CollectItems && playerInventory != null && quest.requiredItem != null)
        {
            playerInventory.RemoveItem(quest.requiredItem, quest.requiredAmount);
        }

        activeQuests.Remove(state);
        string id = string.IsNullOrEmpty(quest.questId) ? quest.title : quest.questId;
        completedQuestIds.Add(id);

        if (playerStats != null)
        {
            if (quest.rewardCoins > 0) playerStats.AddCoins(quest.rewardCoins);
            if (quest.rewardXp > 0) playerStats.AddXp(quest.rewardXp);
        }

        if (playerInventory != null && quest.rewardItem != null)
        {
            playerInventory.AddItem(quest.rewardItem, quest.rewardItemCount);
        }

        GameHUD.ShowToast($"Квест виконано: {quest.title}!");
        OnQuestsChanged?.Invoke();
        return true;
    }

    public string GetTrackerSummary()
    {
        if (activeQuests.Count == 0)
        {
            return completedQuestIds.Count > 0
                ? "Усі поточні завдання виконано!"
                : "Поговори з Старостою табору [E]";
        }

        BindPlayer();
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        for (int i = 0; i < activeQuests.Count; i++)
        {
            ActiveQuestState state = activeQuests[i];
            int current = Mathf.Min(state.GetCurrentCount(playerInventory), state.data.requiredAmount);
            string doneTag = current >= state.data.requiredAmount ? " (Готово!)" : string.Empty;
            if (i > 0) sb.Append('\n');
            sb.Append($"• {state.data.title}: {current}/{state.data.requiredAmount}{doneTag}");
        }
        return sb.ToString();
    }

    private void HandleInventoryChanged()
    {
        if (activeQuests.Exists(q => q.data.goalType == QuestGoalType.CollectItems))
        {
            OnQuestsChanged?.Invoke();
        }
    }

    private void HandleEnemyKilled(EnemyAI enemy)
    {
        bool changed = false;
        foreach (ActiveQuestState state in activeQuests)
        {
            if (state.data.goalType != QuestGoalType.DefeatEnemies) continue;
            if (!string.IsNullOrEmpty(state.data.requiredEnemyNameFilter) &&
                (enemy == null || !enemy.enemyName.Contains(state.data.requiredEnemyNameFilter)))
            {
                continue;
            }

            if (state.killCount < state.data.requiredAmount)
            {
                state.killCount++;
                changed = true;
            }
        }

        if (changed)
        {
            OnQuestsChanged?.Invoke();
        }
    }

    private void BindPlayer()
    {
        if (playerInventory != null && playerStats != null) return;

        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null)
        {
            PlayerStats found = FindFirstObjectByType<PlayerStats>();
            if (found != null) player = found.gameObject;
        }

        if (player != null)
        {
            if (playerInventory == null) playerInventory = player.GetComponent<Inventory>();
            if (playerStats == null) playerStats = player.GetComponent<PlayerStats>();
        }
    }
}
