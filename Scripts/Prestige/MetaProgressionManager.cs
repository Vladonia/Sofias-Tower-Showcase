using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum QuestConditionType
{
    CurrentHeightMeters,        // Текущая высота башни в метрах (3м / 5м)
    AliveFloorsCount,           // Количество "живых" этажей на башне
    PassiveIncomePerSec,        // Пассивный доход в секунду
    CurrentGoldBalance,         // Накопить сумму VladoniaCoin на балансе
    MaxSingleFloorLevel,        // Прокачать любой этаж до N уровня
    FiresExtinguishedSession,   // Потушить N пожаров за забег
    GasLeaksFixedSession,       // Перекрыть N утечек газа за забег
    CrimesResolvedSession,      // Раскрыть N преступлений за забег
    DronesShotDownSession,      // Сбить N дронов Грюндекса за забег
    MaxWeldedGroupSize,         // Скрепить монолит из N этажей
    SeismicFoundationLevel      // Прокачать сейсмоустойчивый фундамент до N ур.
}

[Serializable]
public class QuestStageData
{
    [TextArea(1, 3)]
    public string titleAndCondition = "Достичь высоты 100м";
    public QuestConditionType conditionType = QuestConditionType.CurrentHeightMeters;
    public double targetValue = 100;
    public double prestigePointsReward = 5;
}

[Serializable]
public class QuestBranchConfig
{
    public string branchId = "branch_height";
    [Tooltip("Опциональный ID перка Престижа, без которого ветка скрыта (например, unlock_antiair)")]
    public string requiredPrestigeUpgradeId = "";
    public int requiredPrestigeUpgradeLevel = 1;
    public List<QuestStageData> stages = new List<QuestStageData>();
}

[Serializable]
public class SavedUpgradeEntry
{
    public string id;
    public int level;
}

[Serializable]
public class SavedQuestBranchEntry
{
    public string branchId;
    public int currentStageIndex;
    public bool isCompletedThisRun;
}

[Serializable]
public class MetaSavePayload
{
    public double prestigePoints;
    public float maxTowerHeightRecord;
    public int maxFloorCountRecord;
    public List<SavedUpgradeEntry> upgrades = new List<SavedUpgradeEntry>();
    public List<SavedQuestBranchEntry> questBranches = new List<SavedQuestBranchEntry>();
}

public class MetaProgressionManager : MonoBehaviour
{
    public static MetaProgressionManager Instance { get; private set; }

    private const string SAVE_KEY = "TowerGame_MetaSave_v1";

    [Header("Настройка всех сюжетных веток заданий")]
    public List<QuestBranchConfig> questBranches = new List<QuestBranchConfig>();

    // Глобальные данные (сохраняются между забегами)
    public double PrestigePoints { get; private set; } = 0;
    public float MaxTowerHeightRecord { get; private set; } = 0f;
    public int MaxFloorCountRecord { get; private set; } = 0;

    private Dictionary<string, int> upgradeLevels = new Dictionary<string, int>();
    private Dictionary<string, SavedQuestBranchEntry> branchProgress = new Dictionary<string, SavedQuestBranchEntry>();

    // Сессионные счётчики (сбрасываются при переходе в Престиж)
    public int SessionFiresExtinguished { get; private set; }
    public int SessionGasLeaksFixed { get; private set; }
    public int SessionCrimesResolved { get; private set; }
    public int SessionDronesShotDown { get; private set; }
    public int SessionMaxWeldedSize { get; private set; } = 1;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadProgress();
        }
        else
        {
            Destroy(gameObject);
        }
        ApplyPurchasedUpgradesToGameScene();
    }
    private float questEvalTimer = 0f;

    private void Update()
    {
        if (SceneManager.GetActiveScene().name != "GameScene") return;

        questEvalTimer += Time.deltaTime;
        if (questEvalTimer >= 0.5f)
        {
            questEvalTimer = 0f;
            EvaluateAllQuests();
        }
    }
    public void RestoreSessionStatsFromSave(int fires, int gas, int crimes, int drones, int maxWeld)
    {
        SessionFiresExtinguished = fires;
        SessionGasLeaksFixed = gas;
        SessionCrimesResolved = crimes;
        SessionDronesShotDown = drones;
        SessionMaxWeldedSize = Mathf.Max(1, maxWeld);
    }
    // --- УПРАВЛЕНИЕ ОЧКАМИ И ПЕРКАМИ ПРЕСТИЖА ---

    public void AddPrestigePoints(double amount)
    {
        PrestigePoints += amount;
        SaveProgress();
    }

    public bool TrySpendPrestigePoints(double amount)
    {
        if (PrestigePoints >= amount)
        {
            PrestigePoints -= amount;
            SaveProgress();
            return true;
        }
        return false;
    }

    public int GetUpgradeLevel(string upgradeId)
    {
        if (string.IsNullOrEmpty(upgradeId)) return 0;
        return upgradeLevels.TryGetValue(upgradeId, out int lvl) ? lvl : 0;
    }

    public void SetUpgradeLevel(string upgradeId, int level)
    {
        if (string.IsNullOrEmpty(upgradeId)) return;
        upgradeLevels[upgradeId] = level;
        SaveProgress();
    }

    // --- СЕССИОННЫЕ СОБЫТИЯ ДЛЯ ЗАДАНИЙ ---

    public void RegisterFireExtinguished() { SessionFiresExtinguished++; }
    public void RegisterGasLeakFixed() { SessionGasLeaksFixed++; }
    public void RegisterCrimeResolved() { SessionCrimesResolved++; }
    public void RegisterDroneShotDown() { SessionDronesShotDown++; }
    public void RegisterWeldedGroupSize(int size)
    {
        if (size > SessionMaxWeldedSize) SessionMaxWeldedSize = size;
    }

    public void UpdateGlobalRecords(float height, int floors)
    {
        bool changed = false;
        if (height > MaxTowerHeightRecord) { MaxTowerHeightRecord = height; changed = true; }
        if (floors > MaxFloorCountRecord) { MaxFloorCountRecord = floors; changed = true; }
        if (changed) SaveProgress();
    }

    // --- ЛОГИКА СЮЖЕТНЫХ ЗАДАНИЙ ---

    public SavedQuestBranchEntry GetBranchState(string branchId)
    {
        if (!branchProgress.TryGetValue(branchId, out var entry))
        {
            entry = new SavedQuestBranchEntry
            {
                branchId = branchId,
                currentStageIndex = 0,
                isCompletedThisRun = false
            };
            branchProgress[branchId] = entry;
        }
        return entry;
    }

    public bool IsBranchUnlocked(QuestBranchConfig branch)
    {
        if (branch == null) return false;
        if (string.IsNullOrEmpty(branch.requiredPrestigeUpgradeId)) return true;

        int curLvl = GetUpgradeLevel(branch.requiredPrestigeUpgradeId);
        return curLvl >= branch.requiredPrestigeUpgradeLevel;
    }

    public double GetCurrentValueForQuest(QuestConditionType type)
    {
        switch (type)
        {
            case QuestConditionType.CurrentHeightMeters:
                return UIManager.Instance != null ? UIManager.Instance.GetCurrentTowerHeightMeters() : 0;

            case QuestConditionType.AliveFloorsCount:
                TowerBuilder tb = UnityEngine.Object.FindAnyObjectByType<TowerBuilder>();
                return tb != null ? tb.ActiveFloorCount : 0;

            case QuestConditionType.PassiveIncomePerSec:
                return GameManager.Instance != null ? GameManager.Instance.EffectiveGoldPerSecond : 0;

            case QuestConditionType.CurrentGoldBalance:
                return GameManager.Instance != null ? GameManager.Instance.Gold : 0;

            case QuestConditionType.MaxSingleFloorLevel:
                int maxLvl = 1;
                Floor[] floors = UnityEngine.Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
                foreach (Floor f in floors)
                {
                    if (f != null && f.IsPlaced && f.FloorLevel > maxLvl) maxLvl = f.FloorLevel;
                }
                return maxLvl;

            case QuestConditionType.FiresExtinguishedSession:
                return SessionFiresExtinguished;

            case QuestConditionType.GasLeaksFixedSession:
                return SessionGasLeaksFixed;

            case QuestConditionType.CrimesResolvedSession:
                return SessionCrimesResolved;

            case QuestConditionType.DronesShotDownSession:
                return SessionDronesShotDown;

            case QuestConditionType.MaxWeldedGroupSize:
                return SessionMaxWeldedSize;

            case QuestConditionType.SeismicFoundationLevel:
                TowerBuilder tbFound = UnityEngine.Object.FindAnyObjectByType<TowerBuilder>();
                return tbFound != null ? tbFound.SeismicFoundationLevel : 0;

            default:
                return 0;
        }
    }

    // Проверяет прогресс всех открытых веток и автоматически начисляет ОП при выполнении
    public void EvaluateAllQuests()
    {
        bool anyCompletedNow = false;

        foreach (var branch in questBranches)
        {
            if (!IsBranchUnlocked(branch)) continue;

            var state = GetBranchState(branch.branchId);
            if (state.isCompletedThisRun) continue;
            if (state.currentStageIndex >= branch.stages.Count) continue;

            QuestStageData currentStage = branch.stages[state.currentStageIndex];
            double currentVal = GetCurrentValueForQuest(currentStage.conditionType);

            if (currentVal >= currentStage.targetValue)
            {
                state.isCompletedThisRun = true;
                PrestigePoints += currentStage.prestigePointsReward;
                anyCompletedNow = true;
            }
        }

        if (anyCompletedNow)
        {
            SaveProgress();
            if (SoundManager.Instance != null) SoundManager.Instance.PlayQuestComplete();
            if (UIManager.Instance != null)
            {
                UIManager.Instance.NotifyQuestCompleted();
            }
        }
    }
    // Проверяет, выполнены ли ВСЕ открытые в текущем забеге задания
    public bool AreAllAvailableQuestsCompleted()
    {
        bool hasAnyActiveBranch = false;

        foreach (var branch in questBranches)
        {
            if (!IsBranchUnlocked(branch)) continue;

            var state = GetBranchState(branch.branchId);
            if (state.currentStageIndex >= branch.stages.Count) continue; // Ветка уже полностью пройдена до конца игры

            hasAnyActiveBranch = true;
            if (!state.isCompletedThisRun)
            {
                return false; // Найдено хотя бы одно ещё не выполненное задание в текущем забеге
            }
        }

        return hasAnyActiveBranch;
    }

    // --- ПЕРЕХОД В ПРЕСТИЖ И СБРОС СЕССИИ ---

    public void ExecutePrestigeTransition()
    {
        // 1. Все выполненные в этом забеге ветки переключаем на следующую сюжетную главу
        foreach (var branch in questBranches)
        {
            var state = GetBranchState(branch.branchId);
            if (state.isCompletedThisRun)
            {
                state.currentStageIndex++;
                state.isCompletedThisRun = false;
            }
        }

        // 2. Сбрасываем сессионные счётчики
        SessionFiresExtinguished = 0;
        SessionGasLeaksFixed = 0;
        SessionCrimesResolved = 0;
        SessionDronesShotDown = 0;
        SessionMaxWeldedSize = 1;

        // 3. Обнуляем кошелёк и пассивный доход текущей башни
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ResetSessionEconomy();
        }

        SaveProgress();
        if (RunSaveManager.Instance != null) RunSaveManager.Instance.ClearRunSave();

        // 4. Загружаем сцену Престижа
        if (SceneTransitionManager.Instance != null)
            SceneTransitionManager.Instance.LoadSceneWithTransition("Prestige", SceneTransitionManager.TransitionStyle.PrestigeOuroboros);
        else
            SceneManager.LoadScene("Prestige");
    }

    // Возврат из сцены Prestige обратно в строительство
    public void ReturnToGameScene()
    {
        SaveProgress();
        if (SceneTransitionManager.Instance != null)
            SceneTransitionManager.Instance.LoadSceneWithTransition("GameScene", SceneTransitionManager.TransitionStyle.ConstructionBlocks);
        else
            SceneManager.LoadScene("GameScene");
    }

    // --- СОХРАНЕНИЕ И ЗАГРУЗКА (PlayerPrefs + JSON) ---

    public void SaveProgress()
    {
        MetaSavePayload payload = new MetaSavePayload
        {
            prestigePoints = PrestigePoints,
            maxTowerHeightRecord = MaxTowerHeightRecord,
            maxFloorCountRecord = MaxFloorCountRecord
        };

        foreach (var kvp in upgradeLevels)
        {
            payload.upgrades.Add(new SavedUpgradeEntry { id = kvp.Key, level = kvp.Value });
        }

        foreach (var kvp in branchProgress)
        {
            payload.questBranches.Add(kvp.Value);
        }

        string json = JsonUtility.ToJson(payload);
        PlayerPrefs.SetString(SAVE_KEY, json);
        PlayerPrefs.Save();
    }

    public void LoadProgress()
    {
        if (!PlayerPrefs.HasKey(SAVE_KEY)) return;

        string json = PlayerPrefs.GetString(SAVE_KEY);
        MetaSavePayload payload = JsonUtility.FromJson<MetaSavePayload>(json);
        if (payload == null) return;

        PrestigePoints = payload.prestigePoints;
        MaxTowerHeightRecord = payload.maxTowerHeightRecord;
        MaxFloorCountRecord = payload.maxFloorCountRecord;

        upgradeLevels.Clear();
        foreach (var u in payload.upgrades)
        {
            upgradeLevels[u.id] = u.level;
        }

        branchProgress.Clear();
        foreach (var b in payload.questBranches)
        {
            branchProgress[b.branchId] = b;
        }
    }

    // Удобный метод для сброса сохранений при тестировании
    [ContextMenu("Сбросить весь прогресс Престижа")]
    public void WipeAllSaveData()
    {
        PlayerPrefs.DeleteKey(SAVE_KEY);
        PrestigePoints = 0;
        MaxTowerHeightRecord = 0f;
        MaxFloorCountRecord = 0;
        upgradeLevels.Clear();
        branchProgress.Clear();
    }
    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "GameScene")
        {
            ApplyPurchasedUpgradesToGameScene();

            if (GameManager.Instance != null && GameManager.Instance.Gold <= 0)
            {
                GameManager.Instance.ResetSessionEconomy();
            }
        }
    }

    // Применяет купленные в дереве Престижа перки к менеджерам основной сцены
    public void ApplyPurchasedUpgradesToGameScene()
    {
        // 1. ЭКОНОМИКА (UpgradeManager)
        UpgradeManager upg = UnityEngine.Object.FindAnyObjectByType<UpgradeManager>();
        if (upg != null)
        {
            int clickLvl = GetUpgradeLevel("eco_click_start");
            if (clickLvl > 0) upg.prestigeStartClickLevel = 1 + clickLvl;

            int clickMultLvl = GetUpgradeLevel("eco_click_multiplier");
            if (clickMultLvl > 0) upg.prestigeClickMultiplierBase = 2.0 + Mathf.Min(3, clickMultLvl);

            int repairLvl = GetUpgradeLevel("eco_repair_start");
            if (repairLvl > 0) upg.prestigeStartManualRepairLevel = 1 + repairLvl;

            upg.prestigeAccountantUnlocked = GetUpgradeLevel("eco_accountant_unlock") > 0;

            int accountantBonusLvl = GetUpgradeLevel("eco_accountant_bonus");
            if (accountantBonusLvl > 0) upg.prestigeIncomeBonus = 1 + accountantBonusLvl;

            int accountantStartLvl = GetUpgradeLevel("eco_accountant_start");
            if (accountantStartLvl > 0) upg.prestigeStartLevel = accountantStartLvl;
        }

        // 2. СТРОИТЕЛЬСТВО И ЗАЩИТА
        TowerWeldManager weld = UnityEngine.Object.FindAnyObjectByType<TowerWeldManager>();
        if (weld != null)
        {
            weld.prestigeWeldingUnlocked = GetUpgradeLevel("build_weld") > 0;
        }

        TowerBuilder builder = UnityEngine.Object.FindAnyObjectByType<TowerBuilder>();
        if (builder != null)
        {
            builder.prestigeSeismicFoundationUnlocked = GetUpgradeLevel("build_foundation") > 0;
        }

        RepairManager repair = UnityEngine.Object.FindAnyObjectByType<RepairManager>();
        if (repair != null)
        {
            int floorCapBonus = GetUpgradeLevel("build_floor_cap");
            repair.prestigeMaxFloorLevelCap = Mathf.Min(10, 5 + floorCapBonus);
            repair.prestigeAntiAirUnlocked = GetUpgradeLevel("build_antiair") > 0;
        }

        // 3. ЭКСТРЕННЫЕ СЛУЖБЫ (EmergencyServicesManager)
        EmergencyServicesManager ems = UnityEngine.Object.FindAnyObjectByType<EmergencyServicesManager>();
        if (ems != null)
        {
            ems.prestigeDepotUnlocked = GetUpgradeLevel("ems_depot_unlock") > 0;
            ems.prestigeRepairServiceUnlocked = GetUpgradeLevel("ems_repair_unlock") > 0;
            ems.prestigeFireServiceUnlocked = GetUpgradeLevel("ems_fire_unlock") > 0;
            ems.prestigePoliceServiceUnlocked = GetUpgradeLevel("ems_police_unlock") > 0;
            ems.prestigeGasServiceUnlocked = GetUpgradeLevel("ems_gas_unlock") > 0;

            int fullReadinessLvl = GetUpgradeLevel("ems_master_start");
            if (fullReadinessLvl > 0)
            {
                ems.prestigeDepotUnlocked = true;
                ems.prestigeInstantStationUnlocked = true;
                ems.prestigeBonusStartLvlFireDept = fullReadinessLvl;
                ems.prestigeBonusStartLvlRepairDept = fullReadinessLvl;
                ems.prestigeBonusStartLvlGasDept = fullReadinessLvl;
                ems.prestigeBonusStartLvlPoliceDept = fullReadinessLvl;
            }
        }
    }
}
