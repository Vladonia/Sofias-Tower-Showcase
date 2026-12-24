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
    [SerializeField] private int maxFloorCount = 0;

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
    public void UpdateMaxHeight(float currentHeight)
    {
        if (currentHeight > maxTowerHeight)
        {
            maxTowerHeight = currentHeight;
        }
    }
    public double Gold => gold;
    public double GoldPerClick => goldPerClick;
    public double GoldPerSecond => goldPerSecond;

    private void Awake()
    {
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
    public void ClickBuild()
    {
        double adMult = (MonetizationManager.Instance != null && MonetizationManager.Instance.IsDoubleIncomeActive) ? 2.0 : 1.0;
        AddGold(goldPerClick * adMult);
    }
    public void AddGold(double amount)
    {
        gold += amount;
    }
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
    public void AddPassiveIncome(double amount)
    {
        goldPerSecond += amount;
    }

    public void ApplyPenalty(double amount)
    {
        gold -= amount;
        if (gold < 0) gold = 0;
        Debug.Log($"Штраф за потерю этажа: {System.Math.Floor(amount)} золота! Текущий баланс: {System.Math.Floor(gold)}");
    }
}
