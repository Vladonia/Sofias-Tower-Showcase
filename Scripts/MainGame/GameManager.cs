using UnityEngine;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Экономика")]
    [SerializeField] private double gold = 0;
    [SerializeField] private double goldPerClick = 1;
    [SerializeField] private double goldPerSecond = 0;

    [Header("Статистика Рекордов (Глобальная)")]
    [SerializeField] private float maxTowerHeight = 0f;
    [SerializeField] private int maxFloorCount = 0; // Новый рекорд максимального числа этажей

    public float MaxTowerHeight => maxTowerHeight;
    public int MaxFloorCount => maxFloorCount;
    public double EffectiveGoldPerSecond
    {
        get
        {
            double vipMult = MonetizationManager.Instance != null ? MonetizationManager.Instance.CurrentVipIncomeMultiplier : 1.0;
            double adMult = (MonetizationManager.Instance != null && MonetizationManager.Instance.IsDoubleIncomeActive) ? 2.0 : 1.0;
            return goldPerSecond * vipMult * adMult;
        }
    }

    public void ResetSessionEconomy()
    {
        gold = MonetizationManager.Instance != null ? MonetizationManager.Instance.CurrentVipStartCapital : 0;
        goldPerSecond = 0;
    }
    // Метод для обновления рекордов
    public void UpdateRecords(float currentHeight, int currentFloorCount)
    {
        if (currentHeight > maxTowerHeight)
        {
            maxTowerHeight = currentHeight;
        }

        if (currentFloorCount > maxFloorCount)
        {
            maxFloorCount = currentFloorCount;
        }
    }
    // Метод для обновления рекорда высоты
    public void UpdateMaxHeight(float currentHeight)
    {
        if (currentHeight > maxTowerHeight)
        {
            maxTowerHeight = currentHeight;
        }
    }

    // Свойства для безопасного чтения данных из других скриптов
    public double Gold => gold;
    public double GoldPerClick => goldPerClick;
    public double GoldPerSecond => goldPerSecond;

    private void Awake()
    {
        // Делаем синглтон, чтобы легко обращаться к менеджеру из любого скрипта
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        double currentIncome = EffectiveGoldPerSecond;
        if (currentIncome > 0)
        {
            AddGold(currentIncome * Time.deltaTime);
        }
    }
    public void RestoreEconomyFromSave(double savedGold, float savedMaxHeight, int savedMaxFloors)
    {
        gold = savedGold;
        maxTowerHeight = Mathf.Max(maxTowerHeight, savedMaxHeight);
        maxFloorCount = Mathf.Max(maxFloorCount, savedMaxFloors);
    }
    public void SetGoldPerClick(double newAmount)
    {
        goldPerClick = newAmount;
    }

    // Метод для ручного клика по стройке
    public void ClickBuild()
    {
        double adMult = (MonetizationManager.Instance != null && MonetizationManager.Instance.IsDoubleIncomeActive) ? 2.0 : 1.0;
        AddGold(goldPerClick * adMult);
    }

    // Метод для добавления золота (из кликов, этажей или бонусов)
    public void AddGold(double amount)
    {
        gold += amount;
    }

    // Метод для траты золота (покупка этажей, апгрейды)
    public bool TrySpendGold(double amount, bool playPurchaseSound = true)
    {
        if (gold >= amount)
        {
            gold -= amount;
            if (playPurchaseSound && SoundManager.Instance != null) SoundManager.Instance.PlayPurchase();
            return true;
        }
        return false;
    }

    // Метод для изменения пассивного дохода при постройке новых этажей
    public void AddPassiveIncome(double amount)
    {
        goldPerSecond += amount;
    }

    public void ApplyPenalty(double amount)
    {
        gold -= amount;
        if (gold < 0) gold = 0; // Защита, чтобы баланс не уходил в отрицательные значения
        Debug.Log($"Штраф за потерю этажа: {System.Math.Floor(amount)} золота! Текущий баланс: {System.Math.Floor(gold)}");
    }
}
