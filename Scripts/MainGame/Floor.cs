using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class Floor : MonoBehaviour
{
    [Header("Габариты для статистики и заданий")]
    [Tooltip("Обычный этаж = 3м, колонна = 5м")]
    [SerializeField] private float heightInMeters = 3f;
    public float HeightInMeters => heightInMeters;

    [Header("Эффекты сочности и Пыли")]
    [SerializeField] private GameObject dustPrefab;
    [SerializeField] private GameObject explosionPrefab;

    [Header("Настройки Пожара (Прямо в префабе)")]
    [SerializeField] private GameObject fireCanvas;
    [SerializeField] private GameObject fireIconObject;
    [SerializeField] private Image extinguishButtonImage;
    [SerializeField] private RectTransform fireIndicatorRect;
    [SerializeField] private GameObject[] fireSourcesPool;

    [Header("Новая Система Разрушений")]
    [Tooltip("Текстура трещин")]
    [SerializeField] private Texture2D crackTexturePreset;

    [Header("Визуализация Экстренных Служб")]
    [SerializeField] private Image serviceIconImage;
    [SerializeField] private Sprite fireServiceSprite;
    [SerializeField] private Sprite repairServiceSprite;

    [Header("Спрайты Угроз и Служб (В Атлас!)")]
    [SerializeField] private Image threatIconImage;
    [SerializeField] private Sprite fireThreatSprite;
    [SerializeField] private Sprite gasThreatSprite;
    [SerializeField] private Sprite crimeThreatSprite;

    [Space(5)]
    [SerializeField] private Sprite gasServiceSprite;
    [SerializeField] private Sprite policeServiceSprite;

    [Header("Визуализация Уровня (Неоновая Рамка)")]
    [SerializeField] private SpriteRenderer upgradeFrameRenderer;

    [Header("Балконы ПВО (ЗУ-23-2)")]
    [SerializeField] private GameObject leftAntiAirBalcony;
    [SerializeField] private GameObject rightAntiAirBalcony;

    [HideInInspector] public List<Floor> weldedNeighbors = new List<Floor>();
    private WeldedGroupController currentWeldedGroup;
    private float cachedBaseMass = 1f;

    public double PurchaseCost => purchaseCost;
    public WeldedGroupController CurrentWeldedGroup => currentWeldedGroup;
    public float BaseMass => cachedBaseMass;
    private float detachGravityGraceTimer = 0f;

    public void SetWeldedGroup(WeldedGroupController group)
    {
        currentWeldedGroup = group;
    }

    public void RestoreIndividualRigidbody()
    {
        rb2d = GetComponent<Rigidbody2D>();
        if (rb2d == null)
        {
            rb2d = gameObject.AddComponent<Rigidbody2D>();
        }

        rb2d.bodyType = RigidbodyType2D.Dynamic;
        rb2d.mass = cachedBaseMass;
        rb2d.gravityScale = 1f;
        rb2d.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb2d.constraints = RigidbodyConstraints2D.None;
        rb2d.linearVelocity = new Vector2(0f, -0.5f);
        rb2d.WakeUp();

        detachGravityGraceTimer = 0.3f;
    }

    private bool hasAntiAirInstalled = false;
    public bool HasAntiAirInstalled => hasAntiAirInstalled;
    private double paidAntiAirCost = 0;
    public double PaidAntiAirCost => paidAntiAirCost;

    private int floorLevel = 1;
    public int FloorLevel => floorLevel;
    [HideInInspector] public int savedFloorTypeIndex = 0;
    [HideInInspector] public int savedSpriteIndex = 0;

    public double CurrentUpgradeCost => purchaseCost * (floorLevel + 1) * baseGoldGeneration + 1000;

    private bool isGasLeaking = false;
    private float gasLeakTimer = 0f;
    private float gasValveProgress = 0f;
    private const float GAS_DETONATION_TIME = 6.0f;

    private bool isCrimeActive = false;
    private float crimeRemainingTime = 0f;

    public bool IsGasLeaking => isGasLeaking;
    public bool IsCrimeActive => isCrimeActive;

    private Vector3 baseServiceIconScale;
    private bool isServiceIconActive = false;

    private double baseGoldGeneration = 1.5;
    private double currentGoldContribution = 0;
    private double purchaseCost = 0;
    private bool isPlaced = false;
    private bool isCounted = false;

    private float maxHealth = 100f;
    private float currentHealth;
    private string floorName = "Отсек башни";

    private bool isBurning = false;
    private float fireIntensity = 0f;
    private float fireTimer = 0f;
    private float baseFireDamage = 3f;

    private AudioSource localBurningAudio;
    private float burningFadeInProgress = 0f;

    private bool isBlackoutActive = false;
    private SpriteRenderer spriteRenderer;
    private MaterialPropertyBlock propertyBlock;

    private static readonly int BlackoutId = Shader.PropertyToID("_BlackoutMultiplier");
    private static readonly int DamageVisualId = Shader.PropertyToID("_DamageVisual");
    private static readonly int CrackTexId = Shader.PropertyToID("_CrackTex");

    private List<GameObject> activeSources = new List<GameObject>();
    private List<GameObject> inactiveSources = new List<GameObject>();

    public bool IsBurning => isBurning;
    private const float BASE_FIRE_SIZE = 1.0f;
    private const float BASE_FIRE_LIFETIME = 1.2f;
    private const float BASE_LIGHT_SIZE = 0.8f;
    private const float BASE_LIGHT_LIFETIME = 0.7f;

    public bool IsPlaced => isPlaced;
    private Rigidbody2D rb2d;
    public double GoldGeneration => baseGoldGeneration;
    public float CurrentHealth => currentHealth;
    public float MaxHealth => maxHealth;
    public string FloorName => floorName;

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        propertyBlock = new MaterialPropertyBlock();
        rb2d = GetComponent<Rigidbody2D>();
        if (rb2d != null) cachedBaseMass = rb2d.mass;

        localBurningAudio = gameObject.AddComponent<AudioSource>();
        localBurningAudio.playOnAwake = false;
        localBurningAudio.loop = true;
    }

    private void Start()
    {
        UpdateShaderProperties(isBlackoutActive ? 0f : 1f, 0f);

        if (serviceIconImage != null)
        {
            baseServiceIconScale = serviceIconImage.transform.localScale;
            serviceIconImage.gameObject.SetActive(false);
        }
    }

    public void InitFloor(FloorType data, double cost)
    {
        baseGoldGeneration = data.goldGeneration;
        purchaseCost = cost;
        floorName = !string.IsNullOrEmpty(data.name) ? data.name : "Отсек башни";
        maxHealth = data.maxHealth > 0 ? data.maxHealth : 100f;
        currentHealth = maxHealth;

        floorLevel = 1;
        hasAntiAirInstalled = false;
        paidAntiAirCost = 0;
        isBlackoutActive = false;
        isGasLeaking = false;
        isCrimeActive = false;

        if (leftAntiAirBalcony != null) leftAntiAirBalcony.SetActive(false);
        if (rightAntiAirBalcony != null) rightAntiAirBalcony.SetActive(false);

        UpdateShaderProperties(1f, 0f);
        UpdateUpgradeFrameVisual();

        ExtinguishFully();
    }
    public void RestoreFloorFromSave(FloorType data, double cost, float health, int level, bool hasAntiAir, double antiAirCost, bool burning, bool gasLeaking, bool crimeActive)
    {
        InitFloor(data, cost);

        floorLevel = Mathf.Max(1, level);
        for (int i = 1; i != floorLevel; i++)
        {
            maxHealth = Mathf.Round(maxHealth * 1.1f);
            if (i + 1 < 4) baseGoldGeneration *= 1.5;
            else baseGoldGeneration *= 2.0;
        }
        UpdateUpgradeFrameVisual();

        currentHealth = Mathf.Clamp(health, 1f, maxHealth);
        isPlaced = true;
        isCounted = true;

        currentGoldContribution = baseGoldGeneration;
        if (GameManager.Instance != null) GameManager.Instance.AddPassiveIncome(currentGoldContribution);

        if (hasAntiAir)
        {
            hasAntiAirInstalled = true;
            paidAntiAirCost = antiAirCost;
            if (leftAntiAirBalcony != null) leftAntiAirBalcony.SetActive(true);
            if (rightAntiAirBalcony != null) rightAntiAirBalcony.SetActive(true);
        }

        RecalculateIncomeAndVisual();

        if (burning) Ignite();
        if (gasLeaking) StartGasLeak();
        if (crimeActive) StartCrime();
    }
    public bool CanUpgrade(int currentMaxLevelCap)
    {
        return isPlaced && !isBurning && !isGasLeaking && floorLevel < currentMaxLevelCap;
    }

    public void UpgradeFloorLevel()
    {
        floorLevel++;

        float oldMaxHealth = maxHealth;
        maxHealth = Mathf.Round(maxHealth * 1.1f);
        float healthGain = maxHealth - oldMaxHealth;
        currentHealth = Mathf.Min(maxHealth, currentHealth + healthGain);

        if (floorLevel < 4) baseGoldGeneration *= 1.5;
        else baseGoldGeneration *= 2.0;

        RecalculateIncomeAndVisual();
        UpdateUpgradeFrameVisual();
    }

    private void UpdateUpgradeFrameVisual()
    {
        if (upgradeFrameRenderer == null) return;

        if (floorLevel <= 1)
        {
            upgradeFrameRenderer.gameObject.SetActive(false);
            return;
        }

        upgradeFrameRenderer.gameObject.SetActive(true);

        if (floorLevel >= 2 && floorLevel <= 3)
            upgradeFrameRenderer.color = new Color(0.2f, 1.0f, 0.35f, 1f);
        else if (floorLevel >= 4 && floorLevel <= 5)
            upgradeFrameRenderer.color = new Color(0.2f, 0.85f, 1.0f, 1f);
        else if (floorLevel >= 6 && floorLevel <= 7)
            upgradeFrameRenderer.color = new Color(1.0f, 0.25f, 0.25f, 1f);
        else if (floorLevel >= 8 && floorLevel <= 9)
            upgradeFrameRenderer.color = new Color(1.0f, 0.84f, 0.1f, 1f);
        else if (floorLevel >= 10)
            upgradeFrameRenderer.color = new Color(0.8f, 0.3f, 1.0f, 1f);
    }
    public List<Floor> GetSameTierFloors()
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        List<Floor> tier = new List<Floor>();

        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced && Mathf.Abs(f.transform.position.y - transform.position.y) < 0.5f)
            {
                tier.Add(f);
            }
        }

        tier.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));
        return tier;
    }

    public int GetTierNumber()
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        List<Floor> placed = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced) placed.Add(f);
        }

        if (placed.Count == 0) return 1;
        placed.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));

        List<float> tierHeights = new List<float>();
        int myTierIndex = 0;

        foreach (Floor f in placed)
        {
            bool foundTier = false;
            for (int i = 0; i < tierHeights.Count; i++)
            {
                if (Mathf.Abs(tierHeights[i] - f.transform.position.y) < 0.5f)
                {
                    if (f == this) myTierIndex = i;
                    foundTier = true;
                    break;
                }
            }

            if (!foundTier)
            {
                tierHeights.Add(f.transform.position.y);
                if (f == this) myTierIndex = tierHeights.Count - 1;
            }
        }

        return myTierIndex + 1;
    }

    public bool IsTierAntiAirInstalled()
    {
        foreach (Floor f in GetSameTierFloors())
        {
            if (f.HasAntiAirInstalled) return true;
        }
        return false;
    }

    public double GetTierPaidAntiAirCost()
    {
        double total = 0;
        foreach (Floor f in GetSameTierFloors())
        {
            total += f.PaidAntiAirCost;
        }
        return total;
    }

    public bool CanInstallAntiAir()
    {
        if (!isPlaced || IsTierAntiAirInstalled()) return false;

        int myTier = GetTierNumber();
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);

        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced && f.HasAntiAirInstalled)
            {
                int otherTier = f.GetTierNumber();
                if (Mathf.Abs(myTier - otherTier) <= 5)
                {
                    return false;
                }
            }
        }
        return true;
    }

    public void InstallAntiAirBalconies(double costPaid)
    {
        List<Floor> tier = GetSameTierFloors();
        if (tier.Count == 0) return;

        Floor leftMost = tier[0];
        Floor rightMost = tier[tier.Count - 1];

        leftMost.paidAntiAirCost = costPaid;

        if (leftMost == rightMost)
        {
            leftMost.hasAntiAirInstalled = true;
            if (leftMost.leftAntiAirBalcony != null) leftMost.leftAntiAirBalcony.SetActive(true);
            if (leftMost.rightAntiAirBalcony != null) leftMost.rightAntiAirBalcony.SetActive(true);
        }
        else
        {
            leftMost.hasAntiAirInstalled = true;
            if (leftMost.leftAntiAirBalcony != null) leftMost.leftAntiAirBalcony.SetActive(true);
            if (leftMost.rightAntiAirBalcony != null) leftMost.rightAntiAirBalcony.SetActive(false);

            rightMost.hasAntiAirInstalled = true;
            if (rightMost.leftAntiAirBalcony != null) rightMost.leftAntiAirBalcony.SetActive(false);
            if (rightMost.rightAntiAirBalcony != null) rightMost.rightAntiAirBalcony.SetActive(true);
        }
    }

    public void RemoveAntiAirBalconies()
    {
        foreach (Floor f in GetSameTierFloors())
        {
            f.hasAntiAirInstalled = false;
            f.paidAntiAirCost = 0;
            if (f.leftAntiAirBalcony != null) f.leftAntiAirBalcony.SetActive(false);
            if (f.rightAntiAirBalcony != null) f.rightAntiAirBalcony.SetActive(false);
        }
    }

    private void Update()
    {
        // --- 1. МЕХАНИКА ПРОГРЕССИВНОГО ПОЖАРА И ЛОКАЛЬНЫЙ ЗВУК ГОРЕНИЯ ---
        if (isBurning && isPlaced)
        {
            fireTimer += Time.deltaTime;
            fireIntensity += 0.1f * Time.deltaTime;
            fireIntensity = Mathf.Clamp01(fireIntensity);

            UpdateLocalBurningAudio();

            float damageThisFrame = baseFireDamage * fireIntensity * (1f + fireTimer * 0.04f);
            TakeDamage(damageThisFrame * Time.deltaTime);

            CheckFireSpreadingStages();
            UpdateFireVisuals();
        }
        else if (localBurningAudio != null && localBurningAudio.isPlaying)
        {
            localBurningAudio.Stop();
            burningFadeInProgress = 0f;
        }

        // --- 1.2 МЕХАНИКА УТЕЧКИ ГАЗА (6 СЕК ДО ВЗРЫВА) ---
        if (isGasLeaking && isPlaced)
        {
            gasLeakTimer += Time.deltaTime;

            if (!isBurning)
            {
                UpdateGasVisuals();
            }

            if (gasLeakTimer >= GAS_DETONATION_TIME)
            {
                DetonateGasExplosion();
                return;
            }
        }

        // --- 1.3 МЕХАНИКА ПРЕСТУПЛЕНИЯ ---
        if (isCrimeActive && isPlaced)
        {
            crimeRemainingTime -= Time.deltaTime;
            if (crimeRemainingTime <= 0f)
            {
                ResolveCrime();
            }
        }

        // --- 2. АВТОМАТИКА СТАБИЛИЗАЦИИ И ЗАВАЛОВ ---
        if (detachGravityGraceTimer > 0f)
        {
            detachGravityGraceTimer -= Time.deltaTime;
        }
        else if (isPlaced && rb2d != null)
        {
            float currentAngle = transform.eulerAngles.z;
            if (currentAngle > 180f) currentAngle -= 360f;

            if (Mathf.Abs(currentAngle) > 5f || DisasterManager.IsEarthquakeActive)
            {
                if (rb2d.constraints != RigidbodyConstraints2D.None)
                {
                    rb2d.constraints = RigidbodyConstraints2D.None;
                }
            }
            else
            {
                if (rb2d.linearVelocity.magnitude < 0.08f && Mathf.Abs(rb2d.angularVelocity) < 0.08f)
                {
                    if (rb2d.constraints != RigidbodyConstraints2D.FreezePositionX)
                    {
                        rb2d.constraints = RigidbodyConstraints2D.FreezePositionX;
                    }
                }
                else if (rb2d.linearVelocity.y < -0.11f)
                {
                    if (rb2d.constraints != RigidbodyConstraints2D.None)
                    {
                        rb2d.constraints = RigidbodyConstraints2D.None;
                    }
                }
            }
        }

        // --- 3. ПУЛЬСАЦИЯ ИКОНКИ ЭКСТРЕННЫХ СЛУЖБ ---
        if (isServiceIconActive && serviceIconImage != null)
        {
            float pulse = 1f + Mathf.Sin(Time.time * 6f) * 0.15f;
            serviceIconImage.transform.localScale = baseServiceIconScale * pulse;
        }
    }

    private void UpdateLocalBurningAudio()
    {
        if (localBurningAudio == null || SoundManager.Instance == null || SoundManager.Instance.floorBurningLoop == null) return;
        AudioClip clip = SoundManager.Instance.floorBurningLoop.clip;
        if (clip == null) return;

        if (!localBurningAudio.isPlaying)
        {
            localBurningAudio.clip = clip;
            localBurningAudio.volume = 0f;
            burningFadeInProgress = 0f;
            localBurningAudio.Play();
        }

        // 1. Разгон звука горения за 1.0 секунду от 0 до 1
        burningFadeInProgress = Mathf.MoveTowards(burningFadeInProgress, 1f, Time.deltaTime / 1.0f);

        // 2. Динамическая громкость от силы пожара: при max (1.0) = 2x, при 0 = 0
        float intensityMult = fireIntensity * 2.0f;

        // 3. Локальное затухание по 2D-расстоянию от горящего этажа до камеры
        float proximity = SoundManager.Instance.Calculate2DProximity(transform.position, 4f, 20f);

        float baseVol = SoundManager.Instance.WorldVolume * SoundManager.Instance.floorBurningLoop.volumeScale;
        localBurningAudio.volume = baseVol * burningFadeInProgress * intensityMult * proximity;
    }
    private void UpdateThreatVisualAndRaycast()
    {
        bool hasAnyThreat = isGasLeaking || isBurning || isCrimeActive;

        if (fireIconObject != null)
        {
            fireIconObject.SetActive(hasAnyThreat);
        }

        if (threatIconImage != null && hasAnyThreat)
        {
            if (isGasLeaking)
            {
                threatIconImage.sprite = gasThreatSprite;
                UpdateGasVisuals();
            }
            else if (isBurning)
            {
                threatIconImage.sprite = fireThreatSprite;
                UpdateFireVisuals();
            }
            else if (isCrimeActive)
            {
                threatIconImage.sprite = crimeThreatSprite;
                if (fireIndicatorRect != null)
                {
                    fireIndicatorRect.localScale = Vector3.one;
                }
            }
        }

        if (extinguishButtonImage != null)
        {
            extinguishButtonImage.raycastTarget = (isGasLeaking || isBurning);
        }

        UpdateLocalCanvasState();
    }

    private void UpdateGasVisuals()
    {
        if (fireIndicatorRect != null)
        {
            float gasDangerRatio = Mathf.Clamp01(gasLeakTimer / GAS_DETONATION_TIME);
            float dynamicScale = Mathf.Lerp(0.5f, 1.0f, gasDangerRatio);
            fireIndicatorRect.localScale = new Vector3(dynamicScale, dynamicScale, 1f);
        }
    }

    private void UpdateLocalCanvasState()
    {
        if (fireCanvas == null) return;

        bool shouldBeActive = isGasLeaking || isBurning || isCrimeActive || isServiceIconActive;
        if (fireCanvas.activeSelf != shouldBeActive)
        {
            fireCanvas.SetActive(shouldBeActive);
        }
    }

    public void TriggerShortCircuitBlackout()
    {
        if (!isPlaced) return;
        StartCoroutine(BlackoutRoutine());
    }

    private System.Collections.IEnumerator BlackoutRoutine()
    {
        isBlackoutActive = true;
        RecalculateIncomeAndVisual();

        yield return new WaitForSeconds(5f);

        isBlackoutActive = false;
        RecalculateIncomeAndVisual();
    }

    private void UpdateShaderProperties(float blackoutValue, float damageValue)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetFloat(BlackoutId, blackoutValue);
            propertyBlock.SetFloat(DamageVisualId, damageValue);

            if (crackTexturePreset != null)
            {
                propertyBlock.SetTexture(CrackTexId, crackTexturePreset);
            }

            spriteRenderer.SetPropertyBlock(propertyBlock);
        }
    }

    private void ApplyShaderBlackout(float value)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetFloat(BlackoutId, value);
            spriteRenderer.SetPropertyBlock(propertyBlock);
        }
    }

    // --- ГАЗОВАЯ УТЕЧКА И ВЗРЫВ ---
    public void StartGasLeak()
    {
        if (!isPlaced || isGasLeaking) return;

        isGasLeaking = true;
        gasLeakTimer = 0f;
        gasValveProgress = 0f;

        UpdateThreatVisualAndRaycast();

        if (EmergencyServicesManager.Instance == null || EmergencyServicesManager.Instance.GasDeptLevel <= 0)
        {
            if (CameraFollow.Instance != null) CameraFollow.Instance.FocusOnFloor(transform.position.y);
            if (UIAlarmManager.Instance != null) UIAlarmManager.Instance.ActivateGasAlarm();
        }
    }

    public void FixGasLeakStep(float amount = 0.10f)
    {
        if (!isGasLeaking) return;

        if (SoundManager.Instance != null) SoundManager.Instance.PlayGasValveStep();

        gasValveProgress += amount;
        gasLeakTimer = Mathf.Max(0f, gasLeakTimer - (GAS_DETONATION_TIME * amount));
        UpdateGasVisuals();

        if (gasValveProgress >= 1.0f)
        {
            StopGasLeak();
        }
    }

    public void StopGasLeak()
    {
        if (isGasLeaking && MetaProgressionManager.Instance != null) MetaProgressionManager.Instance.RegisterGasLeakFixed();
        isGasLeaking = false;
        gasLeakTimer = 0f;
        gasValveProgress = 0f;

        UpdateThreatVisualAndRaycast();

        if (UIAlarmManager.Instance != null)
        {
            UIAlarmManager.Instance.DeactivateGasAlarm();
        }
        SetServiceWorkVisual(ServiceWorkType.None);
    }

    private void DetonateGasExplosion()
    {
        isGasLeaking = false;
        if (UIAlarmManager.Instance != null) UIAlarmManager.Instance.DeactivateGasAlarm();
        if (SoundManager.Instance != null) SoundManager.Instance.PlayGasExplosion();

        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        List<Floor> sortedFloors = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced) sortedFloors.Add(f);
        }
        sortedFloors.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));

        int myIndex = sortedFloors.IndexOf(this);
        if (myIndex != -1)
        {
            if (myIndex + 1 < sortedFloors.Count) sortedFloors[myIndex + 1].TakeDamage(sortedFloors[myIndex + 1].MaxHealth * 0.75f);
            if (myIndex - 1 >= 0) sortedFloors[myIndex - 1].TakeDamage(sortedFloors[myIndex - 1].MaxHealth * 0.75f);

            if (myIndex + 2 < sortedFloors.Count) sortedFloors[myIndex + 2].TakeDamage(sortedFloors[myIndex + 2].MaxHealth * 0.50f);
            if (myIndex - 2 >= 0) sortedFloors[myIndex - 2].TakeDamage(sortedFloors[myIndex - 2].MaxHealth * 0.50f);
        }

        TakeDamage(maxHealth);
    }

    // --- ПРЕСТУПЛЕНИЕ И РАССЛЕДОВАНИЕ ---
    public void StartCrime()
    {
        if (!isPlaced || isCrimeActive) return;

        isCrimeActive = true;
        crimeRemainingTime = 60.0f;

        RecalculateIncomeAndVisual();
        UpdateThreatVisualAndRaycast();
    }

    public void AdvanceCrimeInvestigation(float secondsToSubtract)
    {
        if (!isCrimeActive) return;

        crimeRemainingTime -= secondsToSubtract;
        if (crimeRemainingTime <= 0f)
        {
            ResolveCrime();
        }
    }

    public void ResolveCrime()
    {
        isCrimeActive = false;
        crimeRemainingTime = 0f;

        RecalculateIncomeAndVisual();
        UpdateThreatVisualAndRaycast();
        SetServiceWorkVisual(ServiceWorkType.None);
    }

    public void TakeAntiAirHit(bool hitBalcony)
    {
        if (!isPlaced) return;

        float bulletDamage = hitBalcony ? 10f : 5f;
        float fireIntensityAdd = hitBalcony ? 0.50f : 0.1f;

        if (!isBurning)
        {
            Ignite();
            fireIntensity = Mathf.Clamp01(fireIntensity + fireIntensityAdd);
            UpdateFireVisuals();
        }
        else
        {
            fireIntensity = Mathf.Clamp01(fireIntensity + fireIntensityAdd);
            UpdateFireVisuals();
        }

        TakeDamage(bulletDamage);
    }

    public void Ignite()
    {
        if (!isPlaced || isBurning) return;

        RepairManager repairManager = Object.FindAnyObjectByType<RepairManager>();
        if (repairManager != null && repairManager.SelectedFloor == this)
        {
            repairManager.CloseRepairPanel();
        }

        isBurning = true;
        fireTimer = 0f;
        fireIntensity = 0.1f;
        burningFadeInProgress = 0f;

        ApplyShaderBlackout(0f);
        RecalculateIncomeAndVisual();
        UpdateThreatVisualAndRaycast();

        activeSources.Clear();
        inactiveSources.Clear();

        if (fireSourcesPool != null && fireSourcesPool.Length > 0)
        {
            foreach (var go in fireSourcesPool)
            {
                if (go != null) inactiveSources.Add(go);
            }

            if (inactiveSources.Count > 0)
            {
                int randomIndex = Random.Range(0, inactiveSources.Count);
                GameObject firstSource = inactiveSources[randomIndex];
                SetSourceParticlesState(firstSource, true);
                activeSources.Add(firstSource);
                inactiveSources.RemoveAt(randomIndex);
            }
        }

        UpdateFireVisuals();
    }
    private void CheckFireSpreadingStages()
    {
        if (fireSourcesPool == null || fireSourcesPool.Length <= 1 || inactiveSources.Count == 0) return;

        int totalSourcesCount = fireSourcesPool.Length;

        if (totalSourcesCount == 2 && fireIntensity >= 0.5f)
        {
            ActivateNextRandomSource();
        }
        else if (totalSourcesCount == 3)
        {
            if (activeSources.Count == 1 && fireIntensity >= 0.33f)
            {
                ActivateNextRandomSource();
            }
            else if (activeSources.Count == 2 && fireIntensity >= 0.66f)
            {
                ActivateNextRandomSource();
            }
        }
    }

    private void ActivateNextRandomSource()
    {
        if (inactiveSources.Count > 0)
        {
            int randomIndex = Random.Range(0, inactiveSources.Count);
            GameObject nextSource = inactiveSources[randomIndex];
            SetSourceParticlesState(nextSource, true);
            activeSources.Add(nextSource);
            inactiveSources.RemoveAt(randomIndex);
        }
    }

    public void OnFloorThreatClick()
    {
        if (isGasLeaking)
        {
            FixGasLeakStep(0.10f);
            return;
        }

        if (isBurning)
        {
            ExtinguishClick();
        }
    }

    public void ExtinguishClick(bool isManual = true)
    {
        if (!isBurning) return;

        if (SoundManager.Instance != null) SoundManager.Instance.PlayExtinguish(isManual, transform.position);

        fireIntensity -= 0.10f;
        CheckFireExtinguishStages();

        if (fireIntensity <= 0f)
        {
            ExtinguishFully();
            isBurning = false;

            ApplyShaderBlackout(1f);
            RecalculateIncomeAndVisual();
        }
        else
        {
            UpdateFireVisuals();
        }
    }

    private void CheckFireExtinguishStages()
    {
        if (fireSourcesPool == null || fireSourcesPool.Length <= 1 || activeSources.Count <= 1) return;

        int totalSourcesCount = fireSourcesPool.Length;

        if (totalSourcesCount == 2 && fireIntensity < 0.5f && activeSources.Count == 2)
            DeactivateLastSource();
        else if (totalSourcesCount == 3)
        {
            if (fireIntensity < 0.66f && activeSources.Count == 3) DeactivateLastSource();
            else if (fireIntensity < 0.33f && activeSources.Count == 2) DeactivateLastSource();
        }
    }

    private void DeactivateLastSource()
    {
        if (activeSources.Count > 1)
        {
            int lastIndex = activeSources.Count - 1;
            GameObject sourceToStop = activeSources[lastIndex];
            SetSourceParticlesState(sourceToStop, false);
            inactiveSources.Add(sourceToStop);
            activeSources.RemoveAt(lastIndex);
        }
    }

    private void ExtinguishFully()
    {
        if (isBurning && MetaProgressionManager.Instance != null) MetaProgressionManager.Instance.RegisterFireExtinguished();
        isBurning = false;
        fireIntensity = 0f;
        fireTimer = 0f;
        burningFadeInProgress = 0f;

        if (localBurningAudio != null && localBurningAudio.isPlaying)
        {
            localBurningAudio.Stop();
        }

        if (fireSourcesPool != null)
        {
            foreach (var go in fireSourcesPool)
            {
                if (go != null) SetSourceParticlesState(go, false);
            }
        }
        UpdateThreatVisualAndRaycast();
        activeSources.Clear();
        inactiveSources.Clear();
        SetServiceWorkVisual(ServiceWorkType.None);
    }

    private void UpdateFireVisuals()
    {
        if (fireIndicatorRect != null)
        {
            float dynamicScale = Mathf.Lerp(0.5f, 1.0f, fireIntensity);
            fireIndicatorRect.localScale = new Vector3(dynamicScale, dynamicScale, 1f);
        }

        float sizeLifetimeMultiplier = Mathf.Lerp(1.0f, 2.0f, fireIntensity);

        foreach (GameObject source in activeSources)
        {
            if (source == null) continue;

            ParticleSystem[] childParticles = source.GetComponentsInChildren<ParticleSystem>(true);
            if (childParticles.Length >= 2)
            {
                var mainModuleFire = childParticles[0].main;
                mainModuleFire.startSize = BASE_FIRE_SIZE * sizeLifetimeMultiplier;
                mainModuleFire.startLifetime = BASE_FIRE_LIFETIME * sizeLifetimeMultiplier;

                var mainModuleLight = childParticles[1].main;
                mainModuleLight.startSize = BASE_LIGHT_SIZE * sizeLifetimeMultiplier;
                mainModuleLight.startLifetime = BASE_LIGHT_LIFETIME * sizeLifetimeMultiplier;
            }
        }
    }

    private void SetSourceParticlesState(GameObject source, bool play)
    {
        if (source == null) return;

        source.SetActive(play);
        ParticleSystem[] childParticles = source.GetComponentsInChildren<ParticleSystem>(true);

        foreach (var ps in childParticles)
        {
            if (ps != null)
            {
                if (play) ps.Play();
                else ps.Stop();
            }
        }
    }

    public void TakeDamage(float amount)
    {
        if (!isPlaced) return;

        currentHealth -= amount;
        if (currentHealth <= 0)
        {
            currentHealth = 0;
            ExplodeAndDestroy();
            return;
        }
        RecalculateIncomeAndVisual();
    }

    public void RepairFloor(float amount, bool isManual = true)
    {
        if (!isPlaced) return;
        if (SoundManager.Instance != null) SoundManager.Instance.PlayRepairHit(isManual, transform.position);
        currentHealth += amount;
        if (currentHealth > maxHealth) currentHealth = maxHealth;
        RecalculateIncomeAndVisual();
    }

    private void RecalculateIncomeAndVisual()
    {
        if (GameManager.Instance == null) return;

        float healthPct = currentHealth / maxHealth;
        double newMultiplier = 1.0;

        if (healthPct >= 0.75f) newMultiplier = 1.0;
        else if (healthPct >= 0.50f) newMultiplier = 0.75;
        else if (healthPct >= 0.25f) newMultiplier = 0.50;
        else if (healthPct > 0f) newMultiplier = 0.25;

        bool hasBlackoutCondition = isBlackoutActive || isBurning || isCrimeActive;
        double targetGoldContribution = hasBlackoutCondition ? 0.0 : (baseGoldGeneration * newMultiplier);

        if (targetGoldContribution != currentGoldContribution)
        {
            double difference = targetGoldContribution - currentGoldContribution;
            GameManager.Instance.AddPassiveIncome(difference);
            currentGoldContribution = targetGoldContribution;
        }

        float y = Mathf.Exp(-(8 * healthPct) + 1);
        float currentDamageVisual = Mathf.Lerp(0.0f, 50.0f, y);

        float currentBlackout = hasBlackoutCondition ? 0f : 1f;
        UpdateShaderProperties(currentBlackout, currentDamageVisual);
    }

    private void ExplodeAndDestroy()
    {
        float destroyedY = transform.position.y;

        if (SoundManager.Instance != null) SoundManager.Instance.PlayFloorExplosion();

        if (TowerWeldManager.Instance != null && (currentWeldedGroup != null || weldedNeighbors.Count > 0))
        {
            TowerWeldManager.Instance.HandleFloorRemovedFromWeld(this);
        }

        if (isGasLeaking)
        {
            StopGasLeak();
        }
        if (isBurning)
        {
            SpreadFireToNeighbour();
        }
        ExtinguishFully();

        RepairManager repairManager = Object.FindAnyObjectByType<RepairManager>();
        if (repairManager != null && repairManager.SelectedFloor == this)
        {
            repairManager.CloseRepairPanel();
        }
        if (GameManager.Instance != null)
        {
            GameManager.Instance.ApplyPenalty(purchaseCost);
        }
        if (isCounted)
        {
            TowerBuilder builder = Object.FindAnyObjectByType<TowerBuilder>();
            if (builder != null && builder.ActiveFloorCount > 0) builder.ActiveFloorCount--;
        }
        if (explosionPrefab != null)
        {
            GameObject explosion = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            Destroy(explosion, 2.5f);
        }
        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.TriggerShake(0.4f, 0.3f);
            CameraFollow.Instance.GoToTop();
        }

        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        foreach (Floor f in allFloors)
        {
            if (f != null && f != this && f.IsPlaced && f.transform.position.y > destroyedY)
            {
                f.WakeUpPhysicsAfterCollapse();
            }
        }

        Destroy(gameObject);
    }
    public void WakeUpPhysicsAfterCollapse()
    {
        detachGravityGraceTimer = 0.3f;

        if (currentWeldedGroup != null && currentWeldedGroup.GroupRigidbody != null)
        {
            currentWeldedGroup.ResetGraceTimer();
            currentWeldedGroup.GroupRigidbody.constraints = RigidbodyConstraints2D.None;
            currentWeldedGroup.GroupRigidbody.linearVelocity = new Vector2(0f, -0.3f);
            currentWeldedGroup.GroupRigidbody.WakeUp();
        }
        else if (rb2d != null)
        {
            rb2d.constraints = RigidbodyConstraints2D.None;
            rb2d.linearVelocity = new Vector2(0f, -0.3f);
            rb2d.WakeUp();
        }
    }

    private void SpreadFireToNeighbour()
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        List<Floor> placedFloors = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced && f != this) placedFloors.Add(f);
        }
        if (placedFloors.Count == 0) return;
        placedFloors.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));

        List<Floor> fullList = new List<Floor>(Object.FindObjectsByType<Floor>(FindObjectsSortMode.None));
        fullList.RemoveAll(f => !f.IsPlaced);
        fullList.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        int myGlobalIndex = fullList.IndexOf(this);

        Floor neighbourToBurn = null;
        if (myGlobalIndex != -1)
        {
            if (myGlobalIndex + 1 < fullList.Count)
                neighbourToBurn = fullList[myGlobalIndex + 1];
            else if (myGlobalIndex - 1 >= 0)
                neighbourToBurn = fullList[myGlobalIndex - 1];
        }
        if (neighbourToBurn != null)
        {
            neighbourToBurn.Ignite();
        }
    }

    public int GetFloorNumber()
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        List<Floor> placedFloors = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced) placedFloors.Add(f);
        }
        placedFloors.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));
        int myIndex = placedFloors.IndexOf(this);
        return myIndex >= 0 ? (myIndex + 1) : 1;
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (!isPlaced)
        {
            isPlaced = true;
            if (SoundManager.Instance != null) SoundManager.Instance.PlayFloorDrop();

            currentGoldContribution = baseGoldGeneration;
            if (GameManager.Instance != null) GameManager.Instance.AddPassiveIncome(currentGoldContribution);

            TowerBuilder builder = Object.FindAnyObjectByType<TowerBuilder>();
            if (builder != null)
            {
                builder.ActiveFloorCount++;
                isCounted = true;
            }
            if (CameraFollow.Instance != null)
            {
                CameraFollow.Instance.GoToTop();
                CameraFollow.Instance.TriggerShake(0.12f, 0.08f);
            }
            if (dustPrefab != null)
            {
                float halfHeight = 0.75f;
                if (TryGetComponent<SpriteRenderer>(out var spriteRendererComponent))
                    halfHeight = spriteRendererComponent.bounds.size.y / 2f + 0.1f;
                else if (TryGetComponent<Collider2D>(out var col))
                    halfHeight = col.bounds.size.y / 2f;

                var spawnPos = new Vector3(transform.position.x, transform.position.y - halfHeight, 0f);
                var dust = Instantiate(dustPrefab, spawnPos, Quaternion.identity);
                Destroy(dust, 2.0f);
            }
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collision.gameObject.name == "DeathZone")
        {
            if (TowerWeldManager.Instance != null && (currentWeldedGroup != null || weldedNeighbors.Count > 0))
            {
                TowerWeldManager.Instance.HandleFloorRemovedFromWeld(this);
            }

            if (isGasLeaking) StopGasLeak();
            ExtinguishFully();

            TowerBuilder builder = Object.FindAnyObjectByType<TowerBuilder>();
            if (builder != null && builder.ActiveFloorCount > 0) builder.ActiveFloorCount--;
            if (GameManager.Instance != null && purchaseCost > 0) GameManager.Instance.ApplyPenalty(purchaseCost);
            if (CameraFollow.Instance != null) CameraFollow.Instance.GoToTop();
            Destroy(gameObject);
        }
    }

    public enum ServiceWorkType { None, Gas, Fire, Police, Repair }
    private ServiceWorkType currentServiceWork = ServiceWorkType.None;

    public void ResetServiceWorkPriority()
    {
        currentServiceWork = ServiceWorkType.None;
    }

    public void SetServiceWorkVisual(ServiceWorkType workType)
    {
        if (serviceIconImage == null) return;

        if (workType == ServiceWorkType.None)
        {
            currentServiceWork = ServiceWorkType.None;
            if (isServiceIconActive)
            {
                isServiceIconActive = false;
                serviceIconImage.gameObject.SetActive(false);
                UpdateLocalCanvasState();
            }
            return;
        }

        if (currentServiceWork != ServiceWorkType.None && workType > currentServiceWork)
        {
            return;
        }

        currentServiceWork = workType;

        switch (workType)
        {
            case ServiceWorkType.Gas: serviceIconImage.sprite = gasServiceSprite; break;
            case ServiceWorkType.Fire: serviceIconImage.sprite = fireServiceSprite; break;
            case ServiceWorkType.Police: serviceIconImage.sprite = policeServiceSprite; break;
            case ServiceWorkType.Repair: serviceIconImage.sprite = repairServiceSprite; break;
        }

        if (!isServiceIconActive)
        {
            isServiceIconActive = true;
            serviceIconImage.gameObject.SetActive(true);
            UpdateLocalCanvasState();
        }
    }

    private void OnDestroy()
    {
        if (!gameObject.scene.isLoaded) return;

        if (TowerWeldManager.Instance != null && (currentWeldedGroup != null || weldedNeighbors.Count > 0))
        {
            TowerWeldManager.Instance.HandleFloorRemovedFromWeld(this);
        }

        if (isPlaced && GameManager.Instance != null)
        {
            GameManager.Instance.AddPassiveIncome(-currentGoldContribution);
        }
    }
}