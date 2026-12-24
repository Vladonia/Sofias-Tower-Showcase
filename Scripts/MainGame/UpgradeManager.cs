using UnityEngine;
using TMPro;

public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance { get; private set; }

    [Header("UI Элементы Карточки Автокликера")]
    [SerializeField] private TextMeshProUGUI levelText;          // Текст уровня (Уровень: Х)
    [SerializeField] private TextMeshProUGUI incomeText;         // Текст дохода (Доход: +Х/сек)
    [SerializeField] private TextMeshProUGUI priceButtonText;    // Текст на кнопке цены (Цена: Х)

    [Header("Базовые Настройки Автокликера")]
    [SerializeField] private double baseAutoclickerCost = 1000;  // Базовая цена открытия = 1000
    [Header("UI Элементы: Ручной Клик Фарма")]
    [SerializeField] private TextMeshProUGUI clickLevelText;
    [SerializeField] private TextMeshProUGUI clickPowerText;
    [SerializeField] private TextMeshProUGUI clickPriceButtonText;
    [SerializeField] private double baseClickUpgradeCost = 5000;
    [SerializeField] private float clickCostMultiplier = 2f;

    [Header("UI Элементы: Ручной Ремонт (Сила Ключа)")]
    [SerializeField] private TextMeshProUGUI manualRepairLevelText;
    [SerializeField] private TextMeshProUGUI manualRepairPowerText;
    [SerializeField] private TextMeshProUGUI manualRepairPriceButtonText;
    [SerializeField] private double baseManualRepairUpgradeCost = 10000;
    [SerializeField] private float manualRepairCostMultiplier = 10f;

    [Header("Задел Престижа для Ручных Апгрейдов")]
    public int prestigeStartClickLevel = 1;
    public double prestigeClickMultiplierBase = 2.0; // Базово x2 за уровень; в Престиже качается до x3, x4, x5
    public int prestigeStartManualRepairLevel = 1;

    private int clickUpgradeLevel = 1;
    private int manualRepairUpgradeLevel = 1;

    public double CurrentClickPower => System.Math.Pow(prestigeClickMultiplierBase, clickUpgradeLevel - 1);
    public double CurrentClickUpgradeCost => baseClickUpgradeCost * Mathf.Pow(clickCostMultiplier, clickUpgradeLevel - 1) * prestigeDiscountMultiplier;
    public double CurrentManualRepairUpgradeCost => baseManualRepairUpgradeCost * Mathf.Pow(manualRepairCostMultiplier, manualRepairUpgradeLevel - 1) * prestigeDiscountMultiplier;

    // Текущий живой уровень автокликера в этой игровой сессии
    private int autoclickerLevel = 0;

    // Переменная для хранения фактически начисленного пассивного дохода сессии
    private double currentAllocatedIncome = 0;

    [Header("Параметры Ветки Престижа «Верный сотрудник»")]
    [Tooltip("Стартовый уровень из престижа. Если открыт 1-й грейд = 1, если вкачан дальше = 2, 5 и т.д.")]
    public bool prestigeAccountantUnlocked = false;
    public int prestigeStartLevel = 0;

    [Tooltip("Сколько дохода дает ОДИН уровень кликера. Базово = 1. Если вкачан престиж на урон/доход = 2, 3...")]
    public int prestigeIncomeBonus = 1;

    [Tooltip("Множитель скидки из престижа. 1.0 = без скидки. 0.8 = скидка 20%")]
    public float prestigeDiscountMultiplier = 1.0f;

    public int ClickUpgradeLevel => clickUpgradeLevel;
    public int ManualRepairUpgradeLevel => manualRepairUpgradeLevel;

    public void RestoreUpgradesFromSave(int savedClickLvl, int savedRepairLvl, int savedAccountantLvl)
    {
        if (GameManager.Instance != null && currentAllocatedIncome > 0)
        {
            GameManager.Instance.AddPassiveIncome(-currentAllocatedIncome);
            currentAllocatedIncome = 0;
        }

        clickUpgradeLevel = Mathf.Max(savedClickLvl, Mathf.Max(1, prestigeStartClickLevel));
        if (GameManager.Instance != null) GameManager.Instance.SetGoldPerClick(CurrentClickPower);

        manualRepairUpgradeLevel = Mathf.Max(savedRepairLvl, Mathf.Max(1, prestigeStartManualRepairLevel));
        RepairManager rm = Object.FindAnyObjectByType<RepairManager>();
        if (rm != null) rm.SetHealthPerClick(manualRepairUpgradeLevel);

        autoclickerLevel = Mathf.Max(savedAccountantLvl, prestigeStartLevel);
        if (autoclickerLevel > 0)
        {
            currentAllocatedIncome = CurrentAutoclickerIncome;
            if (GameManager.Instance != null) GameManager.Instance.AddPassiveIncome(currentAllocatedIncome);
        }

        UpdateAllUpgradesUI();
    }
    public double CurrentUpgradeCost
    {
        get
        {
            double calculatedBase = 0;

            if (autoclickerLevel <= 3)
            {
                // Стандартная прогрессия х5 для уровней 0, 1, 2, 3 (макс 1000 * 125 = 125000)
                calculatedBase = baseAutoclickerCost * Mathf.Pow(5f, autoclickerLevel);
            }
            else
            {
                // Для 4 уровня и выше: берем зафиксированную базу 125к и умножаем на 2 в степени (уровень - 3)
                calculatedBase = 125000.0 * Mathf.Pow(2f, autoclickerLevel - 3);
            }

            // Накладываем скидку престижа на итоговый результат
            return calculatedBase * prestigeDiscountMultiplier;
        }
    }

    // Формула расчета текущего дохода: уровень * бонус_престижа
    public double CurrentAutoclickerIncome => autoclickerLevel * prestigeIncomeBonus;

    public int AutoclickerLevel => autoclickerLevel;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        autoclickerLevel = prestigeStartLevel;

        if (autoclickerLevel > 0)
        {
            currentAllocatedIncome = CurrentAutoclickerIncome;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddPassiveIncome(currentAllocatedIncome);
            }
        }

        clickUpgradeLevel = Mathf.Max(1, prestigeStartClickLevel);
        if (GameManager.Instance != null)
        {
            GameManager.Instance.SetGoldPerClick(CurrentClickPower);
        }

        manualRepairUpgradeLevel = Mathf.Max(1, prestigeStartManualRepairLevel);
        RepairManager rm = Object.FindAnyObjectByType<RepairManager>();
        if (rm != null)
        {
            rm.SetHealthPerClick(manualRepairUpgradeLevel);
        }

        UpdateAllUpgradesUI();
    }

    // МЕТОД ДЛЯ КНОПКИ: Вызывается при тапе по кнопке покупки/апгрейда в магазине
    public void BuyAutoclickerUpgrade()
    {
        if (!prestigeAccountantUnlocked) return;
        double cost = CurrentUpgradeCost;

        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
        {
            // 1. Изымаем старый пассивный доход автокликера из GameManager (защита от багов суммирования)
            if (GameManager.Instance.GoldPerSecond >= currentAllocatedIncome)
            {
                GameManager.Instance.AddPassiveIncome(-currentAllocatedIncome);
            }

            // 2. Повышаем уровень Помощника
            autoclickerLevel++;

            // 3. Вычисляем новый доход и отправляем в глобальную кассу
            currentAllocatedIncome = CurrentAutoclickerIncome;
            GameManager.Instance.AddPassiveIncome(currentAllocatedIncome);

            // 4. Обновляем визуальное состояние карточки в магазине
            UpdateAutoclickerUI();

            Debug.Log($"💼 «Помощник в бухгалтерии» улучшен до {autoclickerLevel} уровня! Цена: {System.Math.Floor(cost)}");
        }
    }
    public void BuyClickPowerUpgrade()
    {
        double cost = CurrentClickUpgradeCost;

        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
        {
            clickUpgradeLevel++;
            GameManager.Instance.SetGoldPerClick(CurrentClickPower);
            UpdateAllUpgradesUI();
        }
    }

    public void BuyManualRepairUpgrade()
    {
        double cost = CurrentManualRepairUpgradeCost;

        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
        {
            manualRepairUpgradeLevel++;
            RepairManager rm = Object.FindAnyObjectByType<RepairManager>();
            if (rm != null)
            {
                rm.SetHealthPerClick(manualRepairUpgradeLevel);
            }
            UpdateAllUpgradesUI();
        }
    }

    public void UpdateAllUpgradesUI()
    {
        UpdateAutoclickerUI();

        if (clickLevelText != null) clickLevelText.text = $"{clickUpgradeLevel} ур.";
        if (clickPowerText != null) clickPowerText.text = $"+{UIManager.FormatNumber(CurrentClickPower, false)}/клик";
        if (clickPriceButtonText != null) clickPriceButtonText.text = $"{UIManager.FormatNumber(CurrentClickUpgradeCost, false)} <sprite=1>";

        if (manualRepairLevelText != null) manualRepairLevelText.text = $"{manualRepairUpgradeLevel} ур.";
        if (manualRepairPowerText != null) manualRepairPowerText.text = $"+{UIManager.FormatNumber(manualRepairUpgradeLevel, false)} ХП/клик";
        if (manualRepairPriceButtonText != null) manualRepairPriceButtonText.text = $"{UIManager.FormatNumber(CurrentManualRepairUpgradeCost, false)} <sprite=1>";
    }

    // Обновление интерфейса карточки апгрейда
    public void UpdateAutoclickerUI()
    {
        if (levelText != null)
        {
            levelText.text = autoclickerLevel == 0 ? "Не нанят" : $"{autoclickerLevel} ур.";
        }

        // Доход автокликера: передаем false
        if (incomeText != null)
        {
            string formattedIncome = UIManager.FormatNumber(CurrentAutoclickerIncome, false);
            incomeText.text = $"+{formattedIncome}/сек";
        }

        // Ценник автокликера на кнопке: передаем false
        if (priceButtonText != null)
        {
            string formattedCost = UIManager.FormatNumber(CurrentUpgradeCost, false);
            priceButtonText.text = $"{formattedCost} <sprite=1>";
        }
    }
}
