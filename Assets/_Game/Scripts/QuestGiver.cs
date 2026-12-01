using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// NPC that offers QuestData quests (including chains) with event-driven progress tracking.
/// </summary>
public class QuestGiver : MonoBehaviour, IInteractable
{
    public enum QuestGoal
    {
        CollectItems,
        DefeatEnemies
    }

    [Header("NPC Info")]
    public string npcName = "Староста табору";
    public bool snapToGround = true;
    public float groundOffset = 0.95f;

    [Header("Quest Chain (Preferred)")]
    public List<QuestData> quests = new List<QuestData>();

    [Header("Fallback Single Quest (Legacy Scene Support)")]
    public string questTitle = "Лісові кристали";
    [TextArea] public string introText = "Вітаю, мандрівнику! Біля нашого табору з'явилися дивні кристали та гобліни. Принеси мені 3 кристали — отримаєш золото і досвід!";
    [TextArea] public string progressText = "Знайдено ще не все. Повертайся, коли виконаєш завдання!";
    [TextArea] public string completeText = "Чудова робота! Ось твоя нагорода, герою.";

    public QuestGoal goalType = QuestGoal.CollectItems;
    public ItemData requiredItem;
    public int requiredAmount = 3;
    public int rewardCoins = 75;
    public int rewardXp = 80;

    private QuestData runtimeFallbackQuest;

    public string PromptText => $"Поговорити: {npcName}";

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

        if (quests.Count == 0 && !string.IsNullOrEmpty(questTitle))
        {
            runtimeFallbackQuest = ScriptableObject.CreateInstance<QuestData>();
            runtimeFallbackQuest.questId = $"legacy_{gameObject.name}_{questTitle}";
            runtimeFallbackQuest.title = questTitle;
            runtimeFallbackQuest.description = introText;
            runtimeFallbackQuest.introText = introText;
            runtimeFallbackQuest.progressText = progressText;
            runtimeFallbackQuest.completeText = completeText;
            runtimeFallbackQuest.goalType = goalType == QuestGoal.DefeatEnemies
                ? QuestGoalType.DefeatEnemies
                : QuestGoalType.CollectItems;
            runtimeFallbackQuest.requiredItem = requiredItem;
            runtimeFallbackQuest.requiredAmount = requiredAmount;
            runtimeFallbackQuest.rewardCoins = rewardCoins;
            runtimeFallbackQuest.rewardXp = rewardXp;
            quests.Add(runtimeFallbackQuest);
        }
    }

    public bool CanInteract(GameObject interactor) => true;

    public void Interact(GameObject interactor)
    {
        QuestManager qm = QuestManager.Instance;
        QuestData currentQuest = GetCurrentQuest(qm);

        if (currentQuest == null)
        {
            GameHUD.ShowDialogue(npcName, "Ти вже виконав усі мої завдання. Табір у безпеці завдяки тобі!");
            return;
        }

        if (!qm.IsActive(currentQuest))
        {
            qm.AcceptQuest(currentQuest);
            GameHUD.ShowDialogue(npcName, currentQuest.introText);
            return;
        }

        if (qm.CanComplete(currentQuest))
        {
            qm.CompleteQuest(currentQuest);
            string extra = currentQuest.nextQuest != null
                ? "\n\nПоговори зі мною ще раз — маю наступне доручення."
                : string.Empty;
            GameHUD.ShowDialogue(npcName, currentQuest.completeText + extra);
        }
        else
        {
            int count = qm.GetProgressCount(currentQuest);
            GameHUD.ShowDialogue(npcName, $"{currentQuest.progressText}\n\nПрогрес: {count}/{currentQuest.requiredAmount}");
        }
    }

    private QuestData GetCurrentQuest(QuestManager qm)
    {
        foreach (QuestData q in quests)
        {
            if (q == null) continue;
            if (!qm.IsCompleted(q))
            {
                return q;
            }
            if (q.nextQuest != null && !qm.IsCompleted(q.nextQuest))
            {
                return q.nextQuest;
            }
        }
        return null;
    }
}
