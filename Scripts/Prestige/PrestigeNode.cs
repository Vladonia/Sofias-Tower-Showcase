using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Button))]
public class PrestigeNode : MonoBehaviour
{
    [Header("Идентификатор и Текст")]
    public string upgradeId; // Уникальный ключ для будущего сохранения (например, "eco_autoclicker_start")
    public string upgradeName = "Название улучшения";
    [TextArea(2, 4)]
    public string description = "Описание эффекта улучшения";

    [Header("Уровни и Экономика (Очки Престижа)")]
    [Min(1)]
    [Tooltip("1 = покупается за 1 клик. Больше 1 = качается по уровням (0/5 -> 5/5)")]
    public int maxLevel = 1;
    public double baseCost = 1;
    public float costMultiplier = 2f;

    [Header("Связи и Условия Разблокировки")]
    [Tooltip("Предыдущие узлы, которые должны быть исследованы для открытия этого")]
    public PrestigeNode[] prerequisiteNodes;

    [Tooltip("Галочка: следующий узел откроется уже на 1-м уровне. Без галочки: только после полной прокачки (МАКС)")]
    public bool unlockNextOnFirstLevel = false;

    [Tooltip("Ломаные линии (UILineConnector), выходящие ИЗ этого узла к следующим")]
    public UILineConnector[] outgoingLines;

    [Header("Визуал кнопки (Опционально)")]
    [SerializeField] private Image nodeIconImage;
    [SerializeField] private Color lockedTint = new Color(0.45f, 0.45f, 0.45f, 1f);
    [SerializeField] private Color availableTint = Color.white;
    [SerializeField] private Color maxedTint = new Color(1f, 0.9f, 0.5f, 1f);

    private int currentLevel = 0;
    private Button buttonComponent;

    public int CurrentLevel => currentLevel;
    public bool IsMaxed => currentLevel >= maxLevel;
    public bool ProvidesUnlockToNext => unlockNextOnFirstLevel ? (currentLevel >= 1) : IsMaxed;

    public double CurrentCost => System.Math.Floor(baseCost * Mathf.Pow(costMultiplier, currentLevel));

    private void Awake()
    {
        buttonComponent = GetComponent<Button>();
        buttonComponent.onClick.AddListener(OnNodeClicked);

        if (nodeIconImage == null)
        {
            nodeIconImage = GetComponent<Image>();
        }
    }

    private void OnNodeClicked()
    {
        if (PrestigeTreeManager.Instance != null)
        {
            PrestigeTreeManager.Instance.SelectNode(this);
        }
    }

    // Проверяет, выполнены ли условия всех входящих веток (например, все 4 службы вкачаны)
    public bool IsUnlocked()
    {
        if (prerequisiteNodes == null || prerequisiteNodes.Length == 0) return true;

        foreach (PrestigeNode prereq in prerequisiteNodes)
        {
            if (prereq != null && !prereq.ProvidesUnlockToNext)
            {
                return false;
            }
        }
        return true;
    }

    public void SetLevel(int lvl)
    {
        currentLevel = Mathf.Clamp(lvl, 0, maxLevel);
        RefreshNodeVisuals();
    }

    public void IncrementLevel()
    {
        if (currentLevel < maxLevel)
        {
            currentLevel++;
            RefreshNodeVisuals();
        }
    }

    // Возвращает строку прогресса для нижней панели ("Уже исследовано" или "0/5", "4/5")
    public string GetStatusString()
    {
        if (IsMaxed)
        {
            return "Уже исследовано";
        }
        return $"{currentLevel}/{maxLevel}";
    }

    public void RefreshNodeVisuals()
    {
        bool unlocked = IsUnlocked();

        if (nodeIconImage != null)
        {
            if (IsMaxed) nodeIconImage.color = maxedTint;
            else if (unlocked) nodeIconImage.color = availableTint;
            else nodeIconImage.color = lockedTint;
        }

        // Красим выходящие ломаные линии в акцентный #F0442E, если этот узел открыл путь дальше
        if (outgoingLines != null)
        {
            bool lineActive = ProvidesUnlockToNext;
            foreach (UILineConnector line in outgoingLines)
            {
                if (line != null)
                {
                    line.SetUnlocked(lineActive);
                }
            }
        }
    }
}