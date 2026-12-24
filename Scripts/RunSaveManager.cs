using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[Serializable]
public class SavedFloorRecord
{
    public int floorTypeIndex;
    public int spriteIndex;
    public float posX;
    public float posY;
    public float rotZ;
    public double purchaseCost;
    public float currentHealth;
    public int floorLevel;
    public bool hasAntiAir;
    public double antiAirCost;
    public bool isBurning;
    public bool isGasLeaking;
    public bool isCrimeActive;
    public int weldedGroupId; // -1 если одиночный этаж, >= 0 если в монолите
}

[Serializable]
public class ActiveRunSavePayload
{
    public double gold;
    public float maxTowerHeight;
    public int maxFloorCount;

    public int clickUpgradeLevel;
    public int manualRepairUpgradeLevel;
    public int accountantLevel;
    public int seismicFoundationLevel;

    public bool isStationPurchased;
    public int fireDeptLevel;
    public int repairDeptLevel;
    public int gasDeptLevel;
    public int policeDeptLevel;

    public int sessionFires;
    public int sessionGas;
    public int sessionCrimes;
    public int sessionDrones;
    public int sessionMaxWeld;

    public List<SavedFloorRecord> floors = new List<SavedFloorRecord>();
}

public class RunSaveManager : MonoBehaviour
{
    public static RunSaveManager Instance { get; private set; }

    private const string RUN_SAVE_KEY = "TowerGame_ActiveRun_v1";
    private const float AUTOSAVE_INTERVAL = 30f;

    private float autosaveTimer = 0f;
    private bool isRestoringNow = false;

    public bool HasActiveRunSave => PlayerPrefs.HasKey(RUN_SAVE_KEY);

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

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Update()
    {
        if (isRestoringNow) return;
        if (SceneManager.GetActiveScene().name != "GameScene") return;

        autosaveTimer += Time.deltaTime;
        if (autosaveTimer >= AUTOSAVE_INTERVAL)
        {
            autosaveTimer = 0f;
            SaveActiveRun();
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && SceneManager.GetActiveScene().name == "GameScene")
        {
            SaveActiveRun();
        }
    }

    private void OnApplicationQuit()
    {
        if (SceneManager.GetActiveScene().name == "GameScene")
        {
            SaveActiveRun();
        }
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (scene.name == "GameScene" && HasActiveRunSave)
        {
            StartCoroutine(RestoreRunAfterSceneInitRoutine());
        }
    }
    public void SaveActiveRun()
    {
        if (isRestoringNow) return;
        if (SceneManager.GetActiveScene().name != "GameScene") return;
        if (GameManager.Instance == null) return;

        ActiveRunSavePayload payload = new ActiveRunSavePayload
        {
            gold = GameManager.Instance.Gold,
            maxTowerHeight = GameManager.Instance.MaxTowerHeight,
            maxFloorCount = GameManager.Instance.MaxFloorCount
        };

        if (UpgradeManager.Instance != null)
        {
            payload.clickUpgradeLevel = UpgradeManager.Instance.ClickUpgradeLevel;
            payload.manualRepairUpgradeLevel = UpgradeManager.Instance.ManualRepairUpgradeLevel;
            payload.accountantLevel = UpgradeManager.Instance.AutoclickerLevel;
        }

        TowerBuilder builder = UnityEngine.Object.FindAnyObjectByType<TowerBuilder>();
        if (builder != null)
        {
            payload.seismicFoundationLevel = builder.SeismicFoundationLevel;
        }

        if (EmergencyServicesManager.Instance != null)
        {
            payload.isStationPurchased = EmergencyServicesManager.Instance.IsStationPurchased;
            payload.fireDeptLevel = EmergencyServicesManager.Instance.FireDeptLevel;
            payload.repairDeptLevel = EmergencyServicesManager.Instance.RepairDeptLevel;
            payload.gasDeptLevel = EmergencyServicesManager.Instance.GasDeptLevel;
            payload.policeDeptLevel = EmergencyServicesManager.Instance.PoliceDeptLevel;
        }

        if (MetaProgressionManager.Instance != null)
        {
            payload.sessionFires = MetaProgressionManager.Instance.SessionFiresExtinguished;
            payload.sessionGas = MetaProgressionManager.Instance.SessionGasLeaksFixed;
            payload.sessionCrimes = MetaProgressionManager.Instance.SessionCrimesResolved;
            payload.sessionDrones = MetaProgressionManager.Instance.SessionDronesShotDown;
            payload.sessionMaxWeld = MetaProgressionManager.Instance.SessionMaxWeldedSize;
        }

        // Сохраняем все установленные этажи снизу вверх и фиксируем их монолитные связки
        Floor[] allFloors = UnityEngine.Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        List<Floor> placedFloors = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f != null && f.IsPlaced) placedFloors.Add(f);
        }
        placedFloors.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));

        Dictionary<WeldedGroupController, int> groupToId = new Dictionary<WeldedGroupController, int>();
        int nextGroupId = 0;

        foreach (Floor f in placedFloors)
        {
            int gId = -1;
            if (f.CurrentWeldedGroup != null)
            {
                if (!groupToId.TryGetValue(f.CurrentWeldedGroup, out gId))
                {
                    gId = nextGroupId++;
                    groupToId[f.CurrentWeldedGroup] = gId;
                }
            }

            float rotZ = f.transform.eulerAngles.z;
            if (rotZ > 180f) rotZ -= 360f;

            payload.floors.Add(new SavedFloorRecord
            {
                floorTypeIndex = f.savedFloorTypeIndex,
                spriteIndex = f.savedSpriteIndex,
                posX = f.transform.position.x,
                posY = f.transform.position.y,
                rotZ = rotZ,
                purchaseCost = f.PurchaseCost,
                currentHealth = f.CurrentHealth,
                floorLevel = f.FloorLevel,
                hasAntiAir = f.HasAntiAirInstalled,
                antiAirCost = f.PaidAntiAirCost,
                isBurning = f.IsBurning,
                isGasLeaking = f.IsGasLeaking,
                isCrimeActive = f.IsCrimeActive,
                weldedGroupId = gId
            });
        }

        string json = JsonUtility.ToJson(payload);
        PlayerPrefs.SetString(RUN_SAVE_KEY, json);
        PlayerPrefs.Save();
    }

    private System.Collections.IEnumerator RestoreRunAfterSceneInitRoutine()
    {
        isRestoringNow = true;
        // Ждём 1 кадр, чтобы Start() всех менеджеров сцены завершился
        yield return null;

        if (!PlayerPrefs.HasKey(RUN_SAVE_KEY))
        {
            isRestoringNow = false;
            yield break;
        }

        string json = PlayerPrefs.GetString(RUN_SAVE_KEY);
        ActiveRunSavePayload payload = JsonUtility.FromJson<ActiveRunSavePayload>(json);
        if (payload == null)
        {
            isRestoringNow = false;
            yield break;
        }

        if (GameManager.Instance != null)
        {
            GameManager.Instance.RestoreEconomyFromSave(payload.gold, payload.maxTowerHeight, payload.maxFloorCount);
        }

        if (UpgradeManager.Instance != null)
        {
            UpgradeManager.Instance.RestoreUpgradesFromSave(payload.clickUpgradeLevel, payload.manualRepairUpgradeLevel, payload.accountantLevel);
        }

        TowerBuilder builder = UnityEngine.Object.FindAnyObjectByType<TowerBuilder>();
        if (builder != null)
        {
            builder.SetSeismicFoundationLevelFromSave(payload.seismicFoundationLevel);
            builder.ActiveFloorCount = 0;
        }

        if (EmergencyServicesManager.Instance != null)
        {
            EmergencyServicesManager.Instance.RestoreServicesFromSave(
                payload.isStationPurchased,
                payload.fireDeptLevel,
                payload.repairDeptLevel,
                payload.gasDeptLevel,
                payload.policeDeptLevel
            );
        }

        if (MetaProgressionManager.Instance != null)
        {
            MetaProgressionManager.Instance.RestoreSessionStatsFromSave(
                payload.sessionFires,
                payload.sessionGas,
                payload.sessionCrimes,
                payload.sessionDrones,
                payload.sessionMaxWeld
            );
        }

        // Спавним все сохранённые этажи башни
        Dictionary<int, List<Floor>> restoredWeldedGroups = new Dictionary<int, List<Floor>>();

        if (builder != null && builder.AvailableFloorTypes != null && builder.AvailableFloorTypes.Length > 0)
        {
            foreach (var rec in payload.floors)
            {
                int typeIdx = Mathf.Clamp(rec.floorTypeIndex, 0, builder.AvailableFloorTypes.Length - 1);
                FloorType fType = builder.AvailableFloorTypes[typeIdx];
                if (fType.floorPrefab == null) continue;

                Vector3 pos = new Vector3(rec.posX, rec.posY, 0f);
                Quaternion rot = Quaternion.Euler(0f, 0f, rec.rotZ);
                GameObject floorObj = Instantiate(fType.floorPrefab, pos, rot);

                if (floorObj.TryGetComponent<SpriteRenderer>(out var sr))
                {
                    if (fType.floorSpritesPool != null && fType.floorSpritesPool.Length > 0)
                    {
                        int sIdx = Mathf.Clamp(rec.spriteIndex, 0, fType.floorSpritesPool.Length - 1);
                        sr.sprite = fType.floorSpritesPool[sIdx];
                    }
                    sr.color = fType.color;
                }

                if (floorObj.TryGetComponent<Floor>(out var floorComp))
                {
                    floorComp.savedFloorTypeIndex = typeIdx;
                    floorComp.savedSpriteIndex = rec.spriteIndex;
                    floorComp.RestoreFloorFromSave(
                        fType,
                        rec.purchaseCost,
                        rec.currentHealth,
                        rec.floorLevel,
                        rec.hasAntiAir,
                        rec.antiAirCost,
                        rec.isBurning,
                        rec.isGasLeaking,
                        rec.isCrimeActive
                    );

                    builder.ActiveFloorCount++;

                    if (rec.weldedGroupId >= 0)
                    {
                        if (!restoredWeldedGroups.ContainsKey(rec.weldedGroupId))
                        {
                            restoredWeldedGroups[rec.weldedGroupId] = new List<Floor>();
                        }
                        restoredWeldedGroups[rec.weldedGroupId].Add(floorComp);
                    }
                }
            }
        }

        // Восстанавливаем монолитные связки этажей
        if (TowerWeldManager.Instance != null)
        {
            foreach (var kvp in restoredWeldedGroups)
            {
                TowerWeldManager.Instance.RestoreWeldedGroupFromSave(kvp.Value);
            }
        }

        if (UIManager.Instance != null) UIManager.Instance.UpdateShopUI();
        if (CameraFollow.Instance != null) CameraFollow.Instance.GoToTop();

        isRestoringNow = false;
    }

    public void ClearRunSave()
    {
        PlayerPrefs.DeleteKey(RUN_SAVE_KEY);
        PlayerPrefs.Save();
    }
}