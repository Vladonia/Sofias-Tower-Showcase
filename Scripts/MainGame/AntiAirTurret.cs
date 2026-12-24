using UnityEngine;

public class AntiAirTurret : MonoBehaviour
{
    public enum TurretSide { Left, Right }

    [Header("Настройка стороны и деталей турели")]
    [SerializeField] private TurretSide side = TurretSide.Left;
    [SerializeField] private Transform gunBarrelPivot; // Вращающийся ствол
    [SerializeField] private Transform muzzlePoint;    // Точка на кончике дула (откуда летит луч)
    [SerializeField] private LineRenderer tracerLine;  // Компонент LineRenderer для вспышки выстрела

    [Header("Параметры огня и УВН (ЗУ-23-2)")]
    [SerializeField] private float maxRange = 10f;            // Дальность стрельбы
    [SerializeField] private float maxElevationAngle = 90f;   // Максимальный УВН вверх (+90°)
    [SerializeField] private float minDepressionAngle = -10f; // Максимальный УВН вниз (-10°)
    [SerializeField] private float fireRate = 9f;             // Выстрелов в секунду
    [SerializeField] private float spreadAngle = 5f;          // Разброс пуль в градусах
    [Range(0f, 1f)]
    [SerializeField] private float depthMissChance = 0.20f;   // 20% (каждый 5-й выстрел) пролетает мимо по глубине сквозь дрон
    [SerializeField] private LayerMask hitLayerMask;          // Слои: Дрон + Этажи + Балконы ПВО

    private float fireCooldown = 0f;
    private float tracerHideTimer = 0f;
    private GryundexDrone cachedTargetDrone;
    private Floor ownerFloor;

    private float postKillBurstTimer = 0f;
    private Vector2 lastAimDirection;

    private AudioSource localTurretAudio;
    private float lastLocalShotTime = -1f;

    private void Awake()
    {
        ownerFloor = GetComponentInParent<Floor>();

        if (tracerLine != null)
        {
            tracerLine.positionCount = 2;
            tracerLine.enabled = false;
        }

        localTurretAudio = gameObject.AddComponent<AudioSource>();
        localTurretAudio.playOnAwake = false;
        localTurretAudio.loop = false;
    }

    private void Update()
    {
        if (tracerHideTimer > 0f)
        {
            tracerHideTimer -= Time.deltaTime;
            if (tracerHideTimer <= 0f && tracerLine != null)
            {
                tracerLine.enabled = false;
            }
        }

        if (fireCooldown > 0f)
        {
            fireCooldown -= Time.deltaTime;
        }

        Vector2 origin = muzzlePoint != null ? (Vector2)muzzlePoint.position : (Vector2)transform.position;

        // 1. Если цель только что взорвалась — достреливаем 0.5 секунды по инерции в последнюю точку
        if (postKillBurstTimer > 0f)
        {
            postKillBurstTimer -= Time.deltaTime;
            if (fireCooldown <= 0f)
            {
                FireBurstShot(origin, lastAimDirection);
                fireCooldown = 1f / fireRate;
            }
            return;
        }

        // 2. Если цель в кэше только что погибла — запускаем таймер инерции 0.5 сек. перед сбросом
        if (cachedTargetDrone != null && cachedTargetDrone.IsDestroyed)
        {
            cachedTargetDrone = null;
            postKillBurstTimer = 0.5f;
            return;
        }

        // 3. Проверяем актуальность живой цели в секторе или ищем новую
        if (!IsValidTargetInSector(cachedTargetDrone, origin))
        {
            cachedTargetDrone = FindBestAliveDroneInSector(origin);
            if (cachedTargetDrone == null) return;
        }

        Vector2 toDrone = (Vector2)cachedTargetDrone.transform.position - origin;
        lastAimDirection = toDrone.normalized;
        float elevationDeg = Mathf.Atan2(toDrone.y, Mathf.Abs(toDrone.x)) * Mathf.Rad2Deg;

        if (gunBarrelPivot != null)
        {
            float finalAngle = (gunBarrelPivot.lossyScale.x < 0f) ? -elevationDeg : elevationDeg;
            if (side == TurretSide.Left && gunBarrelPivot.lossyScale.x > 0f)
            {
                finalAngle = -elevationDeg;
            }

            gunBarrelPivot.localRotation = Quaternion.Euler(0f, 0f, finalAngle);
        }

        if (fireCooldown <= 0f)
        {
            FireBurstShot(origin, lastAimDirection);
            fireCooldown = 1f / fireRate;
        }
    }

    private void FireBurstShot(Vector2 origin, Vector2 idealDir)
    {
        float randomError = Random.Range(-spreadAngle, spreadAngle);
        Vector2 shootDir = Quaternion.Euler(0f, 0f, randomError) * idealDir;

        bool missedDroneIn3D = Random.value < depthMissChance;

        RaycastHit2D[] hits = Physics2D.RaycastAll(origin, shootDir, maxRange, hitLayerMask);
        Vector2 endPoint = origin + shootDir * maxRange;

        foreach (RaycastHit2D hit in hits)
        {
            if (hit.collider == null) continue;

            Floor hitFloor = hit.collider.GetComponentInParent<Floor>();
            if (hitFloor != null && hitFloor == ownerFloor) continue;

            GryundexDrone hitDrone = hit.collider.GetComponentInParent<GryundexDrone>();
            if (hitDrone != null)
            {
                if (hitDrone.IsDestroyed || missedDroneIn3D) continue;

                endPoint = hit.point;
                hitDrone.TakeBulletHit();
                break;
            }

            endPoint = hit.point;

            AntiAirTurret hitTurret = hit.collider.GetComponentInParent<AntiAirTurret>();
            if (hitTurret != null && hitFloor != null && hitFloor.IsPlaced)
            {
                hitFloor.TakeAntiAirHit(true);
                break;
            }

            if (hitFloor != null && hitFloor.IsPlaced)
            {
                hitFloor.TakeAntiAirHit(false);
                break;
            }
        }

        if (tracerLine != null)
        {
            tracerLine.SetPosition(0, origin);
            tracerLine.SetPosition(1, endPoint);
            tracerLine.enabled = true;
            tracerHideTimer = 0.035f;
        }

        PlayLocalTurretShot();
    }

    private void PlayLocalTurretShot()
    {
        if (localTurretAudio == null || SoundManager.Instance == null || SoundManager.Instance.antiAirShot == null) return;
        AudioClip clip = SoundManager.Instance.antiAirShot.clip;
        if (clip == null || SoundManager.Instance.WorldVolume <= 0.001f) return;

        // Запускаем новую параллельную дорожку выстрела каждые 0.18 сек — хвосты эха красиво накладываются друг на друга
        if (Time.unscaledTime - lastLocalShotTime < 0.18f) return;
        lastLocalShotTime = Time.unscaledTime;

        float proximity = SoundManager.Instance.Calculate2DProximity(transform.position, 5f, 24f);
        float vol = SoundManager.Instance.WorldVolume * SoundManager.Instance.antiAirShot.volumeScale * proximity;

        localTurretAudio.panStereo = (side == TurretSide.Left) ? -0.35f : 0.35f;
        localTurretAudio.pitch = Random.Range(0.94f, 1.06f);
        localTurretAudio.PlayOneShot(clip, vol);
    }

    private bool IsValidTargetInSector(GryundexDrone drone, Vector2 origin)
    {
        if (drone == null || !drone.gameObject.activeInHierarchy || drone.IsDestroyed) return false;

        Vector2 toDrone = (Vector2)drone.transform.position - origin;
        if (toDrone.magnitude > maxRange) return false;

        if (side == TurretSide.Left && toDrone.x > 0f) return false;
        if (side == TurretSide.Right && toDrone.x < 0f) return false;

        float elevationDeg = Mathf.Atan2(toDrone.y, Mathf.Abs(toDrone.x)) * Mathf.Rad2Deg;
        return elevationDeg >= minDepressionAngle && elevationDeg <= maxElevationAngle;
    }

    private GryundexDrone FindBestAliveDroneInSector(Vector2 origin)
    {
        GryundexDrone[] allDrones = Object.FindObjectsByType<GryundexDrone>(FindObjectsSortMode.None);
        GryundexDrone closest = null;
        float minDistance = float.MaxValue;

        foreach (GryundexDrone d in allDrones)
        {
            if (!IsValidTargetInSector(d, origin)) continue;

            float dist = Vector2.Distance(origin, d.transform.position);
            if (dist < minDistance)
            {
                minDistance = dist;
                closest = d;
            }
        }
        return closest;
    }
}
