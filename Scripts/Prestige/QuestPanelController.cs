using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class QuestPanelController : MonoBehaviour
{
    [Header("Список карточек заданий")]
    [SerializeField] private Transform questsContentContainer; // Content внутри ScrollView панели Престижа
    [SerializeField] private QuestCardUI questCardPrefab;
    [SerializeField] private TextMeshProUGUI currentPrestigePointsText; // Отображение текущих ОП в шапке панели

    [Header("Кнопка перехода в сцену Prestige (в самом низу)")]
    [SerializeField] private Button enterPrestigeButton;
    [SerializeField] private TextMeshProUGUI enterPrestigeButtonText;

    private Dictionary<string, QuestCardUI> spawnedCards = new Dictionary<string, QuestCardUI>();
    private float evalTimer = 0f;
    private bool isConfirmingPrestige = false;

    private void Start()
    {
        if (enterPrestigeButton != null)
        {
            enterPrestigeButton.onClick.AddListener(OnEnterPrestigeButtonClicked);
        }

        RebuildQuestCards();
        ResetConfirmationState();
    }

    private void OnEnable()
    {
        ResetConfirmationState();
        bool currentDarkTheme = UIManager.Instance != null ? UIManager.Instance.IsDarkTheme : (PlayerPrefs.GetInt("Game_IsDarkTheme", 0) == 1);
        ApplyThemeToAllCards(currentDarkTheme);
        RefreshAllCardsUI();
    }

    private void Update()
    {
        if (MetaProgressionManager.Instance == null) return;

        // Когда панель заданий открыта на экране — обновляем шкалы прогресса в реальном времени
        if (questsContentContainer != null && questsContentContainer.gameObject.activeInHierarchy)
        {
            RefreshAllCardsUI();
        }
    }

    public void RebuildQuestCards()
    {
        if (MetaProgressionManager.Instance == null || questsContentContainer == null || questCardPrefab == null) return;

        foreach (var kvp in spawnedCards)
        {
            if (kvp.Value != null) Destroy(kvp.Value.gameObject);
        }
        spawnedCards.Clear();

        bool currentDarkTheme = UIManager.Instance != null ? UIManager.Instance.IsDarkTheme : (PlayerPrefs.GetInt("Game_IsDarkTheme", 0) == 1);

        foreach (var branch in MetaProgressionManager.Instance.questBranches)
        {
            if (!MetaProgressionManager.Instance.IsBranchUnlocked(branch)) continue;

            var state = MetaProgressionManager.Instance.GetBranchState(branch.branchId);
            if (state.currentStageIndex >= branch.stages.Count) continue; // Вся сюжетная ветка пройдена до конца

            QuestCardUI card = Instantiate(questCardPrefab, questsContentContainer);
            card.ApplyTheme(currentDarkTheme);
            spawnedCards[branch.branchId] = card;
        }

        RefreshAllCardsUI();
    }

    public void ApplyThemeToAllCards(bool isDarkTheme)
    {
        foreach (var kvp in spawnedCards)
        {
            if (kvp.Value != null)
            {
                kvp.Value.ApplyTheme(isDarkTheme);
            }
        }
    }

    public void RefreshAllCardsUI()
    {
        if (MetaProgressionManager.Instance == null) return;

        if (currentPrestigePointsText != null)
        {
            currentPrestigePointsText.text = $" У Вас: {UIManager.FormatNumber(MetaProgressionManager.Instance.PrestigePoints, false)} <sprite name=\"VladoniaCoin Blueberry_0\">";
        }

        foreach (var branch in MetaProgressionManager.Instance.questBranches)
        {
            if (!spawnedCards.TryGetValue(branch.branchId, out QuestCardUI card) || card == null) continue;

            var state = MetaProgressionManager.Instance.GetBranchState(branch.branchId);
            if (state.currentStageIndex >= branch.stages.Count) continue;

            QuestStageData stage = branch.stages[state.currentStageIndex];
            double curVal = state.isCompletedThisRun ? stage.targetValue : MetaProgressionManager.Instance.GetCurrentValueForQuest(stage.conditionType);

            card.UpdateCardVisual(stage, state.isCompletedThisRun, curVal);
        }
    }

    private void OnEnterPrestigeButtonClicked()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();

        if (!isConfirmingPrestige)
        {
            isConfirmingPrestige = true;
            if (enterPrestigeButtonText != null)
            {
                enterPrestigeButtonText.text = "ВЫ УВЕРЕНЫ?\nБашня и коины обнулятся!";
            }
            return;
        }

        if (MetaProgressionManager.Instance != null)
        {
            MetaProgressionManager.Instance.ExecutePrestigeTransition();
        }
    }

    public void ResetConfirmationState()
    {
        isConfirmingPrestige = false;
        if (enterPrestigeButtonText != null)
        {
            enterPrestigeButtonText.text = "Перейти в Престиж";
        }
    }
}
