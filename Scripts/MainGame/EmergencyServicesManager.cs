using UnityEngine;
using System.Collections.Generic;

public class EmergencyServicesManager : MonoBehaviour
{
    public static EmergencyServicesManager Instance { get; private set; }

    [Header("Экономика Здания Экстренных Служб")]
    [SerializeField] private double baseStationCost = 50000; // Цена покупки самого депо

    [Header("Базовая стоимость Апгрейда Служб")]
    [SerializeField] private double baseServiceUpgradeCost = 5000; // Старт ценников на пожарных/ЖКХ
    [Header("Баланс Газовой службы и Полиции")]
    [SerializeField] private double baseGasUpgradeCost = 25000;
    [SerializeField] private float gasCostMultiplier = 5f;
    [SerializeField] private double basePoliceUpgradeCost = 10000;
    [SerializeField] private float policeCostMultiplier = 5f;

    public const int MAX_SPECIAL_SERVICE_LEVEL = 5;

    private float gasReactionTimer = 0f;
    private float policeReactionTimer = 0f;
    private const float GAS_MAX_DELAY = 2.0f;
    private const float POLICE_MAX_DELAY = 2.0f;

    public int GasDeptLevel => gasDeptLevel;
    public int PoliceDeptLevel => policeDeptLevel;

    public double CurrentGasUpgradeCost => baseGasUpgradeCost * Mathf.Pow(gasCostMultiplier, gasDeptLevel);
    public double CurrentPoliceUpgradeCost => basePoliceUpgradeCost * Mathf.Pow(policeCostMultiplier, policeDeptLevel);

    [Header("Параметры Ветки Престижа")]
    [Tooltip("Открывает ли престиж здание экстренных служб сразу на старте?")]
    public bool prestigeDepotUnlocked = false;
    public bool prestigeRepairServiceUnlocked = false;
    public bool prestigeFireServiceUnlocked = false;
    public bool prestigePoliceServiceUnlocked = false;
    public bool prestigeGasServiceUnlocked = false;
    public bool prestigeInstantStationUnlocked = false;
    [Tooltip("Стартовый уровень служб из престижа (0 - заблокировано, 1, 2 и т.д.)")]
    public int prestigeBonusStartLvlFireDept = 0;
    public int prestigeBonusStartLvlRepairDept = 0;
    public int prestigeBonusStartLvlGasDept = 0;
    public int prestigeBonusStartLvlPoliceDept = 0;

    // Внутреннее состояние текущей игровой сессии
    private bool isStationPurchased = false;
    private int fireDeptLevel = 0;   // Уровень МЧС (Пожарные)
    private int repairDeptLevel = 0; // Уровень ЖКХ (Ремонтники)
    private int policeDeptLevel = 0; // Задел под будущую Полицию
    private int gasDeptLevel = 0;    // Задел под будущую Газовую службу

    // Таймеры сборов и выездов по ТЗ
    private float fireReactionTimer = 0f;
    private float repairReactionTimer = 0f;
    private const float FIRE_MAX_DELAY = 3.0f;   // 3 секунды на выезд МЧС
    private const float REPAIR_MAX_DELAY = 2.0f; // 2 секунды на сборы ЖКХ

    // Интервал тика обсчета авто-помощи (раз в секунду для WebGL оптимизации)
    private const float TICK_INTERVAL = 1.0f;

    // Свойства для безопасного чтения данных из UI/Магазина
    public bool IsStationPurchased => isStationPurchased;
    public int FireDeptLevel => fireDeptLevel;
    public int RepairDeptLevel => repairDeptLevel;

    public double CurrentFireUpgradeCost
    {
        get
        {
            double calculatedBase = 0;

            if (fireDeptLevel <= 3)
            {
                // Стандартная прогрессия х5 для уровней 0, 1, 2, 3 (макс 1000 * 125 = 125000)
                calculatedBase = baseServiceUpgradeCost * Mathf.Pow(10f, fireDeptLevel);
            }
            else
            {
                // Для 4 уровня и выше: берем зафиксированную базу 125к и умножаем на 2 в степени (уровень - 3)
                calculatedBase = 5000000.0 * Mathf.Pow(2f, fireDeptLevel - 3);
            }
            return calculatedBase;
        }
    }
    public double CurrentRepairUpgradeCost
    {
        get
        {
            double calculatedBase = 0;

            if (repairDeptLevel <= 2)
            {
                calculatedBase = baseServiceUpgradeCost * Mathf.Pow(5f, repairDeptLevel);
            }
            else
            {
                calculatedBase = 125000.0 * Mathf.Pow(2f, repairDeptLevel - 2);
            }
            return calculatedBase;
        }
    }

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (prestigeInstantStationUnlocked)
        {
            isStationPurchased = true;
        }

        if (isStationPurchased)
        {
            if (prestigeBonusStartLvlFireDept > 0) fireDeptLevel = prestigeBonusStartLvlFireDept;
            if (prestigeBonusStartLvlRepairDept > 0) repairDeptLevel = prestigeBonusStartLvlRepairDept;
            if (prestigeBonusStartLvlGasDept > 0) gasDeptLevel = Mathf.Min(prestigeBonusStartLvlGasDept, MAX_SPECIAL_SERVICE_LEVEL);
            if (prestigeBonusStartLvlPoliceDept > 0) policeDeptLevel = Mathf.Min(prestigeBonusStartLvlPoliceDept, MAX_SPECIAL_SERVICE_LEVEL);
        }

        InvokeRepeating(nameof(ExecuteServicesTick), TICK_INTERVAL, TICK_INTERVAL);
    }
    public void RestoreServicesFromSave(bool stationBuilt, int fireLvl, int repairLvl, int gasLvl, int policeLvl)
    {
        isStationPurchased = stationBuilt || prestigeInstantStationUnlocked;
        if (isStationPurchased)
        {
            fireDeptLevel = Mathf.Max(fireLvl, prestigeBonusStartLvlFireDept);
            repairDeptLevel = Mathf.Max(repairLvl, prestigeBonusStartLvlRepairDept);
            gasDeptLevel = Mathf.Min(Mathf.Max(gasLvl, prestigeBonusStartLvlGasDept), MAX_SPECIAL_SERVICE_LEVEL);
            policeDeptLevel = Mathf.Min(Mathf.Max(policeLvl, prestigeBonusStartLvlPoliceDept), MAX_SPECIAL_SERVICE_LEVEL);
        }
    }
    private void ExecuteServicesTick()
    {
        if (!isStationPurchased) return;

        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        foreach (Floor f in allFloors)
        {
            if (!f.IsPlaced) continue;
            f.SetServiceWorkVisual(Floor.ServiceWorkType.None);
        }

        ExecuteGasDepartmentLogic(allFloors);
        ExecuteFireDepartmentLogic(allFloors);
        ExecutePoliceDepartmentLogic(allFloors);
        ExecuteRepairDepartmentLogic(allFloors);
    }

    // --- ЛОГИКА МЧС (ПОЖАРНЫЕ, ЗАДЕРЖКА 3 СЕК.) ---
    private void ExecuteFireDepartmentLogic(Floor[] allFloors)
    {
        if (fireDeptLevel <= 0) return;

        List<Floor> burningFloors = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced && f.IsBurning) burningFloors.Add(f);
        }

        if (burningFloors.Count == 0)
        {
            fireReactionTimer = 0f;
            return;
        }

        foreach (Floor f in burningFloors)
        {
            f.SetServiceWorkVisual(Floor.ServiceWorkType.Fire);
        }

        if (fireReactionTimer < FIRE_MAX_DELAY)
        {
            fireReactionTimer += TICK_INTERVAL;
            return;
        }

        float totalExtinguishPower = fireDeptLevel * 0.15f;
        float firePowerPerFloor = totalExtinguishPower / burningFloors.Count;

        foreach (Floor f in burningFloors)
        {
            int ticks = Mathf.CeilToInt(firePowerPerFloor / 0.10f);
            for (int i = 0; i < ticks; i++)
            {
                f.ExtinguishClick(false);
            }

            if (!f.IsBurning)
            {
                f.SetServiceWorkVisual(Floor.ServiceWorkType.None);
            }
        }
    }

    // --- ЛОГИКА ЖКХ (РЕМОНТНИКИ, ЗАДЕРЖКА 2 СЕК., ТАРИФ 1.0 КОИН ЗА 1 ХП) ---
    private void ExecuteRepairDepartmentLogic(Floor[] allFloors)
    {
        if (repairDeptLevel <= 0) return;

        List<Floor> brokenFloors = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced && f.CurrentHealth < f.MaxHealth && !f.IsBurning)
            {
                brokenFloors.Add(f);
            }
        }

        if (brokenFloors.Count == 0)
        {
            repairReactionTimer = 0f;
            return;
        }

        if (repairReactionTimer < REPAIR_MAX_DELAY)
        {
            repairReactionTimer += TICK_INTERVAL;
            return;
        }

        float totalHealPower = repairDeptLevel * 1f;
        float healPerFloor = totalHealPower / brokenFloors.Count;

        foreach (Floor f in brokenFloors)
        {
            float neededHealth = f.MaxHealth - f.CurrentHealth;
            float healthToApply = Mathf.Min(healPerFloor, neededHealth);

            if (healthToApply <= 0) continue;

            double totalRepairCost = healthToApply * 2.0;

            if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(totalRepairCost, false))
            {
                f.RepairFloor(healthToApply, false);

                if (f.CurrentHealth < f.MaxHealth)
                {
                    f.SetServiceWorkVisual(Floor.ServiceWorkType.Repair);
                }
                else if (!f.IsGasLeaking && !f.IsBurning && !f.IsCrimeActive)
                {
                    f.SetServiceWorkVisual(Floor.ServiceWorkType.None);
                }
            }
            else
            {
                if (!f.IsGasLeaking && !f.IsBurning && !f.IsCrimeActive)
                {
                    f.SetServiceWorkVisual(Floor.ServiceWorkType.None);
                }
                break;
            }
        }
    }
    // --- ЛОГИКА ГАЗОВОЙ СЛУЖБЫ (ЗАДЕРЖКА 2 СЕК., 6 СЕК. ДО ВЗРЫВА) ---
    private void ExecuteGasDepartmentLogic(Floor[] allFloors)
    {
        if (gasDeptLevel <= 0) return;

        List<Floor> leakingFloors = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced && f.IsGasLeaking) leakingFloors.Add(f);
        }

        if (leakingFloors.Count == 0)
        {
            gasReactionTimer = 0f;
            return;
        }

        foreach (Floor f in leakingFloors)
        {
            f.SetServiceWorkVisual(Floor.ServiceWorkType.Gas);
        }

        if (gasReactionTimer < GAS_MAX_DELAY)
        {
            gasReactionTimer += TICK_INTERVAL;
            return;
        }

        // На 1-м уровне перекрывает 0.35 прогресса/сек (успевает закрыть за ~3 сек до взрыва)
        float totalGasFixPower = gasDeptLevel * 0.2f;
        float fixPerFloor = totalGasFixPower / leakingFloors.Count;

        foreach (Floor f in leakingFloors)
        {
            f.FixGasLeakStep(fixPerFloor);
            if (!f.IsGasLeaking)
            {
                f.SetServiceWorkVisual(Floor.ServiceWorkType.None);
            }
        }
    }

    // --- ЛОГИКА ПОЛИЦИИ (ЗАДЕРЖКА 2 СЕК., УСКОРЕНИЕ 60-СЕК. СЛЕДСТВИЯ) ---
    private void ExecutePoliceDepartmentLogic(Floor[] allFloors)
    {
        if (policeDeptLevel <= 0) return;

        List<Floor> crimeFloors = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced && f.IsCrimeActive) crimeFloors.Add(f);
        }

        if (crimeFloors.Count == 0)
        {
            policeReactionTimer = 0f;
            return;
        }

        foreach (Floor f in crimeFloors)
        {
            // Показываем иконку полиции, только если на этаже сейчас не тушат пожар или газ
            if (!f.IsGasLeaking && !f.IsBurning)
            {
                f.SetServiceWorkVisual(Floor.ServiceWorkType.Police);
            }
        }

        if (policeReactionTimer < POLICE_MAX_DELAY)
        {
            policeReactionTimer += TICK_INTERVAL;
            return;
        }

        // Каждый уровень полиции удваивает скорость расследования (2^lvl), деля бонус между делами
        // Так как 1 секунда и так тикает сама в Floor.Update(), полиция докидывает сверху (множитель - 1) сек.
        float speedMultiplier = Mathf.Pow(2f, policeDeptLevel);
        float extraSecondsTotal = Mathf.Max(0f, speedMultiplier - 1f);
        float extraSecondsPerFloor = extraSecondsTotal / crimeFloors.Count;

        foreach (Floor f in crimeFloors)
        {
            f.AdvanceCrimeInvestigation(extraSecondsPerFloor);
            if (!f.IsCrimeActive && !f.IsGasLeaking && !f.IsBurning)
            {
                f.SetServiceWorkVisual(Floor.ServiceWorkType.None);
            }
        }
    }
    // --- МЕТОДЫ ПОКУПКИ И АПГРЕЙДОВ ДЛЯ МАГАЗИНА ---

    public void BuyEmergencyStation()
    {
        if (!prestigeDepotUnlocked || isStationPurchased) return;

        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(baseStationCost))
        {
            isStationPurchased = true;
            UIManager ui = Object.FindAnyObjectByType<UIManager>();
            if (ui != null) ui.UpdateShopUI();
        }
    }

    public void UpgradeFireDepartment()
    {
        if (!prestigeFireServiceUnlocked || !isStationPurchased) return;

        double cost = CurrentFireUpgradeCost;
        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
        {
            fireDeptLevel++;
            UIManager ui = Object.FindAnyObjectByType<UIManager>();
            if (ui != null) ui.UpdateShopUI();
        }
    }

    public void UpgradeRepairDepartment()
    {
        if (!prestigeRepairServiceUnlocked || !isStationPurchased) return;

        double cost = CurrentRepairUpgradeCost;
        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
        {
            repairDeptLevel++;
            UIManager ui = Object.FindAnyObjectByType<UIManager>();
            if (ui != null) ui.UpdateShopUI();
        }
    }

    public void UpgradeGasDepartment()
    {
        if (!prestigeGasServiceUnlocked || !isStationPurchased || gasDeptLevel >= MAX_SPECIAL_SERVICE_LEVEL) return;

        double cost = CurrentGasUpgradeCost;
        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
        {
            gasDeptLevel++;
            UIManager ui = Object.FindAnyObjectByType<UIManager>();
            if (ui != null) ui.UpdateShopUI();
        }
    }

    public void UpgradePoliceDepartment()
    {
        if (!prestigePoliceServiceUnlocked || !isStationPurchased || policeDeptLevel >= MAX_SPECIAL_SERVICE_LEVEL) return;

        double cost = CurrentPoliceUpgradeCost;
        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
        {
            policeDeptLevel++;
            UIManager ui = Object.FindAnyObjectByType<UIManager>();
            if (ui != null) ui.UpdateShopUI();
        }
    }
}
