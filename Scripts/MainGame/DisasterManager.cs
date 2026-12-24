using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.GraphicsBuffer;

public class DisasterManager : MonoBehaviour
{
    public static DisasterManager Instance { get; private set; }

    [Header("Настройки времени Катастроф (в секундах)")]
    [SerializeField] private float timeBetweenDisasters = 25f;
    private float disasterTimer;
    public static bool IsEarthquakeActive { get; private set; } = false;
    public bool IsDaytime => currentLerpTime >= 0.5f;

    public float SecondsUntilDayNightSwitch
    {
        get
        {
            if (dayNightCycleSpeed <= 0.0001f) return 999f;
            float phase = Mathf.Repeat(cycleTimer, Mathf.PI * 2f);
            float remainingRadians = (phase < Mathf.PI) ? (Mathf.PI - phase) : (Mathf.PI * 2f - phase);
            return remainingRadians / dayNightCycleSpeed;
        }
    }

    [Header("Управление Днем и Ночью (Global Light 2D)")]
    [SerializeField] private UnityEngine.Rendering.Universal.Light2D skyFlashLight;
    [SerializeField] private float dayNightCycleSpeed = 0.02f;
    [SerializeField] private float minNightIntensity = 0.01f;
    [SerializeField] private float maxDayIntensity = 1.0f;

    [Header("Управление Многослойным Фоном")]
    [SerializeField] private SpriteRenderer mountainsBackground;
    [SerializeField] private SpriteRenderer starsBackground;

    [Header("Настройки Вспышки Молнии")]
    [SerializeField] private Material lightningMaterial;
    [SerializeField] private float lightFadeSpeed = 8f;
    [SerializeField] private float peakLightIntensity = 4f;
    [Header("Настройки Катастрофы: БПЛА Грюндекс")]
    [SerializeField] private GryundexDrone gryundexDronePrefab;
    [Header("Параллельные Угрозы (Газ и Криминал)")]
    [SerializeField] private float specialDisasterInterval = 20f;
    [SerializeField] private float timeEveryDisasters = 20f;
    private float specialDisasterTimer;
    private float everydisasterTimer;
    private float cycleTimer = 0f;
    private float currentBaseIntensity = 1f;
    private bool isLightningFading = false;
    private float currentLerpTime = 1f;

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    private void Start()
    {
        everydisasterTimer = timeEveryDisasters;
        disasterTimer = timeBetweenDisasters;
        specialDisasterTimer = specialDisasterInterval;
    }

    private void Update()
    {
        if (!isLightningFading)
        {
            cycleTimer += dayNightCycleSpeed * Time.deltaTime;
            currentLerpTime = (Mathf.Sin(cycleTimer) + 1f) / 2f;
            currentBaseIntensity = Mathf.Lerp(minNightIntensity, maxDayIntensity, currentLerpTime);

            if (skyFlashLight != null)
            {
                skyFlashLight.intensity = currentBaseIntensity;
            }
            UpdateBackgroundLayers(currentLerpTime);
        }
        else
        {
            if (skyFlashLight != null)
            {
                skyFlashLight.intensity -= lightFadeSpeed * Time.deltaTime;
                float lightningWeight = Mathf.InverseLerp(currentBaseIntensity, peakLightIntensity, skyFlashLight.intensity);
                float dynamicLerpFactor = Mathf.Lerp(currentLerpTime, 1.0f, lightningWeight);
                UpdateBackgroundLayers(dynamicLerpFactor);

                if (skyFlashLight.intensity <= currentBaseIntensity)
                {
                    skyFlashLight.intensity = currentBaseIntensity;
                    isLightningFading = false;
                    Debug.Log("Грозовой фронт ушел. Суточный цикл дня и ночи возобновлен.");
                }
            }
        }
        if (HasPlacedFloors())
        {
            everydisasterTimer -= Time.deltaTime;
            if (everydisasterTimer <= 0)
            {
                TriggerEveryDisaster();
                everydisasterTimer = timeEveryDisasters + Random.Range(-10, 5);
            }
            disasterTimer -= Time.deltaTime;   
            if (disasterTimer <= 0)
            {
                TriggerRandomDisaster();
                disasterTimer = timeBetweenDisasters + Random.Range(-10, 10);
            }
            specialDisasterTimer -= Time.deltaTime;
            if (specialDisasterTimer <= 0f)
            {
                TriggerParallelIncidents();
                specialDisasterTimer = specialDisasterInterval;
            }
        }
    }
    private void UpdateBackgroundLayers(float lerpFactor)
    {
        if (mountainsBackground != null)
        {
            float dayColorVal = 207f / 255f;
            float nightColorVal = 90f / 255f;
            float dynamicGray = Mathf.Lerp(nightColorVal, dayColorVal, lerpFactor);
            mountainsBackground.color = new Color(dynamicGray, dynamicGray, dynamicGray, 1f);
        }
        if (starsBackground != null)
        {
            float dynamicAlpha = Mathf.Lerp(1f, 0f, lerpFactor);
            Color starsColor = starsBackground.color;
            starsColor.a = dynamicAlpha;
            starsBackground.color = starsColor;
        }
    }

    private bool HasPlacedFloors()
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced) return true;
        }
        return false;
    }

    private void TriggerParallelIncidents()
    {
        int gasLvl = EmergencyServicesManager.Instance != null ? EmergencyServicesManager.Instance.GasDeptLevel : 0;
        int policeLvl = EmergencyServicesManager.Instance != null ? EmergencyServicesManager.Instance.PoliceDeptLevel : 0;
        float gasChance = Mathf.Max(1.0f, 5.0f - (gasLvl * 0.8f));
        if (Random.Range(0f, 100f) <= gasChance)
        {
            Floor gasTarget = GetRandomPlacedFloor();
            if (gasTarget != null) gasTarget.StartGasLeak();
        }
        float crimeChance = Mathf.Max(10.0f, 20.0f - (policeLvl * 2.0f));
        if (Random.Range(0f, 100f) <= crimeChance)
        {
            Floor crimeTarget = GetRandomPlacedFloor();
            if (crimeTarget != null) crimeTarget.StartCrime();
        }
    }
    private void TriggerEveryDisaster()
    {
        int firesupLvl = EmergencyServicesManager.Instance != null ? EmergencyServicesManager.Instance.FireDeptLevel : 0;
        float fireChance = Mathf.Max(5.0f, 20.0f - (firesupLvl * 4f));
        if (Random.Range(0f, 100f) <= 15) TriggerShortCircuit();
        if (Random.Range(0f, 100f) <= fireChance) TriggerFire();
    }

    private void TriggerRandomDisaster()
    {
        int randomRoll = Random.Range(0, 80);
        if (randomRoll <= 5) TriggerEarthquake();
        if (randomRoll > 5 && randomRoll <= 20) TriggerLightningStrike();
        if (randomRoll > 30 && randomRoll <= 60) TriggerDroneAttack();
    }

    private void TriggerShortCircuit()
    {
        Floor target = GetRandomPlacedFloor();
        if (target == null) return;

        float damage = 20f;
        target.TakeDamage(damage);
        Debug.LogWarning($"⚠️ [АВАРИЯ] В отсеке {target.FloorName} ({target.GetFloorNumber()} эт.) произошло Короткое Замыкание! Минус {damage} ХП.");
        target.TriggerShortCircuitBlackout();
        if (Random.Range(0f, 100f) <= 5f)
        {
            target.Ignite();
            Debug.LogError($"🔥 [КАТАСТРОФА] Искры от короткого замыкания вызвали ПОЖАР в отсеке {target.FloorName} ({target.GetFloorNumber()} эт.)!");
        }
    }

    private void TriggerLightningStrike()
    {
        Floor highestFloor = GetHighestPlacedFloor();
        if (highestFloor == null) return;

        if (SoundManager.Instance != null) SoundManager.Instance.PlayLightning();

        float damage = 40f;
        highestFloor.TakeDamage(damage);

        if (skyFlashLight != null)
        {
            isLightningFading = true;
            skyFlashLight.intensity = peakLightIntensity;
            UpdateBackgroundLayers(1.0f);
        }

        GenerateLightningVisual(highestFloor.transform.position);

        if (CameraFollow.Instance != null) CameraFollow.Instance.TriggerShake(0.25f, 0.2f);
        Debug.LogWarning($"⚡ [ГРОЗА] Молния ударила в крышу башни! Отсек {highestFloor.FloorName} получил {damage} урона.");

        if (Random.Range(0f, 100f) <= 15f)
        {
            highestFloor.Ignite();
            Debug.LogError($"🔥 [ПОДЖОГ] Молния подожгла крышу башни!");
        }

        if (Random.Range(0f, 100f) <= 33f)
        {
            Debug.LogError($"⚡⚡ [ЦЕПНАЯ ПЕРЕГРУЗКА] Энергия молнии прожгла проводку ниже!");
            Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
            foreach (Floor f in allFloors)
            {
                if (f.IsPlaced && f != highestFloor && f.transform.position.y < highestFloor.transform.position.y)
                {
                    f.TakeDamage(20f);
                    f.TriggerShortCircuitBlackout();

                    if (Random.Range(0f, 100f) <= 5f)
                    {
                        f.Ignite();
                    }
                }
            }
        }
    }

    private void TriggerFire()
    {
        Floor target = GetRandomPlacedFloor();
        if (target == null) return;
        target.Ignite();
    }

    private void TriggerMeteorStrike()
    {
        Floor target = GetRandomPlacedFloor();
        if (target == null) return;

        float damage = 65f;
        target.TakeDamage(damage);
        if (CameraFollow.Instance != null) CameraFollow.Instance.TriggerShake(0.5f, 0.25f);
        Debug.LogError($"☄️ [КАТАСТРОФА] Метеорит врезался в {target.FloorName}!");
    }
    private void TriggerDroneAttack()
    {
        if (gryundexDronePrefab == null) return;
        StartCoroutine(DroneWaveRoutine());
    }
    private System.Collections.IEnumerator DroneWaveRoutine()
    {
        int dronesCount = Random.Range(1, 4);

        for (int i = 0; i < dronesCount; i++)
        {
            SpawnSingleDrone();
            if (i < dronesCount - 1)
            {
                float delayBetweenDrones = Random.Range(5f, 10f);
                yield return new WaitForSeconds(delayBetweenDrones);
            }
        }
    }
    private void SpawnSingleDrone()
    {
        Floor target = GetRandomPlacedFloor();
        if (target == null || gryundexDronePrefab == null) return;

        GryundexDrone activeDrone = Instantiate(gryundexDronePrefab);

        int sideDirection = Random.Range(0, 2) == 0 ? 1 : -1;
        float spawnX = sideDirection == 1 ? -22f : 22f;
        float randomHeightOffset = (target.transform.position.y < -1) ? Random.Range(3f, 3.5f) : Random.Range(1f, 3.5f);
        float spawnY = target.transform.position.y + randomHeightOffset;

        Vector3 spawnPosition = new Vector3(spawnX, spawnY, 0f);
        activeDrone.Launch(target, spawnPosition, sideDirection);

        if (UIAlarmManager.Instance != null)
        {
            UIAlarmManager.Instance.ActivateAirAlarm();
        }

        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.StartDroneTracking(activeDrone.transform);
        }
    }

    private void TriggerEarthquake()
    {
        if (IsEarthquakeActive) return;
        if (SoundManager.Instance != null) SoundManager.Instance.PlayEarthquake(5.0f);
        StartCoroutine(EarthquakeRoutine());
    }

    private System.Collections.IEnumerator EarthquakeRoutine()
    {
        IsEarthquakeActive = true;

        int magnitude = Random.Range(1, 10);
        float totalDamage = 5f * magnitude;
        float damagePerSecondTick = totalDamage / 5f;
        float duration = 5.0f;

        TowerBuilder builder = Object.FindAnyObjectByType<TowerBuilder>();
        float swayMultiplier = builder != null ? builder.EarthquakeSwayMultiplier : 1.0f;

        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.TriggerShake(duration, 0.02f * magnitude);
        }

        float elapsed = 0f;
        float damageTickTimer = 0f;
        float swayPulseTimer = 0f;
        int swayDirection = 1;

        while (elapsed < duration)
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            damageTickTimer += dt;
            swayPulseTimer += dt;
            if (swayMultiplier > 0.001f && swayPulseTimer >= 0.25f)
            {
                swayPulseTimer = 0f;
                swayDirection *= -1;
                ApplyEarthquakeSwayImpulse(magnitude, swayDirection, swayMultiplier);
            }
            if (damageTickTimer >= 1.0f)
            {
                damageTickTimer -= 1.0f;
                ApplyEarthquakeDamageTick(damagePerSecondTick);
            }

            yield return null;
        }

        IsEarthquakeActive = false;
    }

    private void ApplyEarthquakeDamageTick(float damageAmount)
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        foreach (Floor f in allFloors)
        {
            if (f != null && f.IsPlaced)
            {
                f.TakeDamage(damageAmount);
            }
        }
    }

    private void ApplyEarthquakeSwayImpulse(int magnitude, int direction, float swayMultiplier)
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        HashSet<Rigidbody2D> affectedBodies = new HashSet<Rigidbody2D>();

        foreach (Floor f in allFloors)
        {
            if (f == null || !f.IsPlaced) continue;

            Rigidbody2D rb = f.CurrentWeldedGroup != null ? f.CurrentWeldedGroup.GroupRigidbody : f.GetComponent<Rigidbody2D>();
            if (rb != null && !rb.isKinematic && !affectedBodies.Contains(rb))
            {
                affectedBodies.Add(rb);
                rb.constraints = RigidbodyConstraints2D.None;
                rb.WakeUp();
                float heightFactor = Mathf.Clamp(1f + (f.transform.position.y + 4f) * 0.08f, 1f, 2.2f);
                float impulse = direction * (0.02f * magnitude) * 5.0f * rb.mass * heightFactor * swayMultiplier;
                rb.AddForce(new Vector2(impulse, 0f), ForceMode2D.Impulse);
            }
        }
    }

    private void TriggerTsunami()
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        float damage = 50f;
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced && f.GetFloorNumber() <= 3)
            {
                f.TakeDamage(damage);
            }
        }
        if (CameraFollow.Instance != null) CameraFollow.Instance.TriggerShake(0.6f, 0.15f);
    }

    private void GenerateLightningVisual(Vector3 targetPosition)
    {
        GameObject lineObj = new GameObject("LightningBolt");
        LineRenderer line = lineObj.AddComponent<LineRenderer>();

        line.material = lightningMaterial != null ? lightningMaterial : new Material(Shader.Find("Sprites/Default"));
        line.startColor = Color.white;
        line.endColor = new Color(0.6f, 0.8f, 1f, 1f);
        line.startWidth = 0.15f;
        line.endWidth = 0.05f;
        line.positionCount = 6;

        Vector3 startPos = new Vector3(targetPosition.x + Random.Range(-2f, 2f), targetPosition.y + 12f, 0f);
        line.SetPosition(0, startPos);
        for (int i = 1; i < 5; i++)
        {
            float t = i / 5f;
            Vector3 intermediatePos = Vector3.Lerp(startPos, targetPosition, t);
            intermediatePos.x += Random.Range(-0.6f, 0.6f);
            line.SetPosition(i, intermediatePos);
        }
        line.SetPosition(5, targetPosition);
        Destroy(lineObj, 0.15f);
    }
    private Floor GetRandomPlacedFloor()
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        List<Floor> placed = new List<Floor>();
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced) placed.Add(f);
        }
        if (placed.Count == 0) return null;
        return placed[Random.Range(0, placed.Count)];
    }

    private Floor GetHighestPlacedFloor()
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        Floor highest = null;
        float maxCostY = -100f;
        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced && f.transform.position.y > maxCostY)
            {
                maxCostY = f.transform.position.y;
                highest = f;
            }
        }
        return highest;
    }
}
