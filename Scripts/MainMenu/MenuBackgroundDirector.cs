using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

public class MenuDecorativeBlock : MonoBehaviour
{
    [HideInInspector] public GameObject dustPrefab;
    [HideInInspector] public GameObject explosionPrefab;
    [HideInInspector] public float destroyBelowY = -10.5f;

    private bool hasSpawnedDust = false;
    private bool isDestroyed = false;

    private void Update()
    {
        if (!isDestroyed && transform.position.y <= destroyBelowY)
        {
            ExplodeAndRemove();
        }
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        if (isDestroyed) return;

        if (collision.gameObject.name == "DeathZone")
        {
            ExplodeAndRemove();
            return;
        }

        if (hasSpawnedDust) return;
        hasSpawnedDust = true;

        if (dustPrefab != null)
        {
            float bottomY = transform.position.y - 0.5f;
            Collider2D col = GetComponent(typeof(Collider2D)) as Collider2D;
            if (col != null)
            {
                bottomY = col.bounds.min.y;
            }

            Vector3 dustPos = new Vector3(transform.position.x, bottomY, 0f);
            GameObject dust = Instantiate(dustPrefab, dustPos, Quaternion.identity);
            Destroy(dust, 1.8f);
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!isDestroyed && collision.gameObject.name == "DeathZone")
        {
            ExplodeAndRemove();
        }
    }

    private void ExplodeAndRemove()
    {
        isDestroyed = true;
        if (explosionPrefab != null)
        {
            GameObject boom = Instantiate(explosionPrefab, transform.position, Quaternion.identity);
            Destroy(boom, 2.0f);
        }
        Destroy(gameObject);
    }
}

public class MenuBackgroundDirector : MonoBehaviour
{
    [Header("Освещение и Фон как в DisasterManager (День / Ночь)")]
    [SerializeField] private Light2D skyFlashLight;
    [SerializeField] private float minNightIntensity = 0.01f;
    [SerializeField] private float maxDayIntensity = 1.0f;
    [SerializeField] private SpriteRenderer mountainsBackground;
    [SerializeField] private SpriteRenderer starsBackground;
    [SerializeField] private float themeTransitionSpeed = 2.5f;

    [Header("Префабы для живой стройки на фоне")]
    [SerializeField] private GameObject[] decorativeFloorPrefabs;
    [SerializeField] private Sprite[] floorSpritesPool;
    [SerializeField] private GameObject dustPrefab;
    [SerializeField] private GameObject explosionPrefab;
    [SerializeField] private GameObject droneVisualPrefab;

    [Header("Координаты стройки (под камеру Size = 10)")]
    [SerializeField] private float groundSurfaceY = -8.5f;
    [SerializeField] private float floorHeight = 1.15f;
    [SerializeField] private float towerCenterX = 0f;

    private List<GameObject> spawnedBlocks = new List<GameObject>();
    private GameObject activeDroneObj;

    private float currentLerpFactor = 1f;
    private float targetLerpFactor = 1f;

    private void Start()
    {
        bool isDark = PlayerPrefs.GetInt("Game_IsDarkTheme", 0) == 1;
        targetLerpFactor = isDark ? 0f : 1f;
        currentLerpFactor = targetLerpFactor;
        ApplyDayNightVisuals(currentLerpFactor);

        StartCoroutine(InfiniteShowcaseLoop());
    }

    private void Update()
    {
        if (!Mathf.Approximately(currentLerpFactor, targetLerpFactor))
        {
            currentLerpFactor = Mathf.MoveTowards(currentLerpFactor, targetLerpFactor, themeTransitionSpeed * Time.deltaTime);
            ApplyDayNightVisuals(currentLerpFactor);
        }
    }

    public void ApplyMenuBackgroundTheme(bool isDarkTheme)
    {
        targetLerpFactor = isDarkTheme ? 0f : 1f;
    }

    private void ApplyDayNightVisuals(float lerpFactor)
    {
        if (skyFlashLight != null)
        {
            skyFlashLight.intensity = Mathf.Lerp(minNightIntensity, maxDayIntensity, lerpFactor);
        }

        if (mountainsBackground != null)
        {
            float dayGray = 207f / 255f;
            float nightGray = 90f / 255f;
            float gray = Mathf.Lerp(nightGray, dayGray, lerpFactor);
            mountainsBackground.color = new Color(gray, gray, gray, 1f);
        }

        if (starsBackground != null)
        {
            Color c = starsBackground.color;
            c.a = Mathf.Lerp(1f, 0f, lerpFactor);
            starsBackground.color = c;
        }
    }

    private IEnumerator InfiniteShowcaseLoop()
    {
        while (true)
        {
            // Цикл 1: Рискованная случайная стройка (каждый этаж выбирает случайный сдвиг от предыдущего)
            yield return StartCoroutine(BuildRandomPhysicsTower(Random.Range(7, 10), maxStepOffset: 0.58f));
            yield return new WaitForSeconds(8.0f);
            yield return StartCoroutine(ExplodeAllRemainingBlocksRoutine());
            yield return new WaitForSeconds(0.8f);

            // Цикл 2: Более устойчивая случайная стройка -> налёт дрона Грюндекса -> взрыв остатков
            yield return StartCoroutine(BuildRandomPhysicsTower(Random.Range(6, 10), maxStepOffset: 0.25f));
            yield return StartCoroutine(DroneStrikeSequence());
            yield return new WaitForSeconds(8.0f);
            yield return StartCoroutine(ExplodeAllRemainingBlocksRoutine());
            yield return new WaitForSeconds(0.8f);
        }
    }
    private IEnumerator BuildRandomPhysicsTower(int floorsCount, float maxStepOffset)
    {
        float previousBlockX = towerCenterX;

        for (int i = 0; i != floorsCount; i++)
        {
            float targetY = groundSurfaceY + (floorHeight * 0.5f) + (i * floorHeight);

            // Каждый этаж выбирает случайное смещение относительно предыдущего блока (с мягким удержанием в пределах экрана)
            float randomStep = (i == 0) ? Random.Range(-0.4f, 0.4f) : Random.Range(-maxStepOffset, maxStepOffset);
            float currentX = Mathf.Clamp(previousBlockX + randomStep, towerCenterX - 3.5f, towerCenterX + 3.5f);
            previousBlockX = currentX;

            Vector3 spawnPos = new Vector3(currentX, targetY + 3.8f, 0f);
            GameObject block = CreatePhysicalDecorativeFloor(spawnPos);
            if (block == null) yield break;

            Rigidbody2D rb = block.GetComponent(typeof(Rigidbody2D)) as Rigidbody2D;
            if (rb != null)
            {
                rb.isKinematic = false;
                rb.constraints = RigidbodyConstraints2D.None;
                rb.gravityScale = 1.0f;
            }

            // Ждём между подачей этажей; пыль заспавнится сама строго в момент касания коллайдера!
            yield return new WaitForSeconds(1.15f);
        }
    }

    private IEnumerator DroneStrikeSequence()
    {
        spawnedBlocks.RemoveAll(item => item == null);
        if (spawnedBlocks.Count == 0) yield break;

        int targetIdx = Random.Range(1, Mathf.Max(2, spawnedBlocks.Count - 1));
        targetIdx = Mathf.Clamp(targetIdx, 0, spawnedBlocks.Count - 1);

        GameObject targetBlock = spawnedBlocks[targetIdx];
        if (targetBlock == null) yield break;

        Vector3 impactPos = targetBlock.transform.position;

        int dir = Random.Range(0, 2) == 0 ? 1 : -1;
        Vector3 startPos = new Vector3(towerCenterX - (18f * dir), impactPos.y + 2.2f, 0f);

        if (droneVisualPrefab != null)
        {
            activeDroneObj = Instantiate(droneVisualPrefab, startPos, Quaternion.identity);
            GryundexDrone droneLogic = activeDroneObj.GetComponent(typeof(GryundexDrone)) as GryundexDrone;
            if (droneLogic != null) Destroy(droneLogic);

            Vector3 moveDir = (impactPos - startPos).normalized;
            float angle = Mathf.Atan2(moveDir.y, moveDir.x) * Mathf.Rad2Deg;
            activeDroneObj.transform.rotation = Quaternion.Euler(0f, 0f, angle);
            activeDroneObj.transform.localScale = new Vector3(0.25f, 0.25f * dir, 0.25f);
        }

        float flightDuration = 1.4f;
        float progress = 0f;

        while (progress != 1f)
        {
            progress = Mathf.MoveTowards(progress, 1f, Time.deltaTime / flightDuration);
            if (activeDroneObj != null)
            {
                activeDroneObj.transform.position = Vector3.Lerp(startPos, impactPos, progress);
            }
            yield return null;
        }

        if (activeDroneObj != null) Destroy(activeDroneObj);

        if (explosionPrefab != null)
        {
            GameObject boom = Instantiate(explosionPrefab, impactPos, Quaternion.identity);
            Destroy(boom, 2.5f);
        }

        spawnedBlocks.RemoveAt(targetIdx);
        if (targetBlock != null) Destroy(targetBlock);

        for (int i = 0; i != spawnedBlocks.Count; i++)
        {
            GameObject b = spawnedBlocks[i];
            if (b == null) continue;
            Rigidbody2D rb = b.GetComponent(typeof(Rigidbody2D)) as Rigidbody2D;
            if (rb != null)
            {
                rb.WakeUp();
                rb.AddForce(new Vector2(dir * Random.Range(1.5f, 4.0f), Random.Range(0.5f, 2.0f)), ForceMode2D.Impulse);
            }
        }
    }

    private IEnumerator ExplodeAllRemainingBlocksRoutine()
    {
        spawnedBlocks.RemoveAll(item => item == null);

        for (int i = spawnedBlocks.Count - 1; i >= 0; i--)
        {
            GameObject b = spawnedBlocks[i];
            if (b != null)
            {
                if (explosionPrefab != null)
                {
                    GameObject boom = Instantiate(explosionPrefab, b.transform.position, Quaternion.identity);
                    Destroy(boom, 2.0f);
                }
                Destroy(b);
                yield return new WaitForSeconds(0.06f);
            }
        }

        spawnedBlocks.Clear();
        if (activeDroneObj != null) Destroy(activeDroneObj);
    }

    private GameObject CreatePhysicalDecorativeFloor(Vector3 pos)
    {
        if (decorativeFloorPrefabs == null || decorativeFloorPrefabs.Length == 0) return null;

        GameObject prefab = decorativeFloorPrefabs[Random.Range(0, decorativeFloorPrefabs.Length)];
        GameObject obj = Instantiate(prefab, pos, Quaternion.identity);

        Floor floorComp = obj.GetComponent(typeof(Floor)) as Floor;
        if (floorComp != null) Destroy(floorComp);

        FloorClickDetector clickDet = obj.GetComponent(typeof(FloorClickDetector)) as FloorClickDetector;
        if (clickDet != null) Destroy(clickDet);

        SpriteRenderer sr = obj.GetComponent(typeof(SpriteRenderer)) as SpriteRenderer;
        if (floorSpritesPool != null && floorSpritesPool.Length > 0 && sr != null)
        {
            sr.sprite = floorSpritesPool[Random.Range(0, floorSpritesPool.Length)];
        }

        MenuDecorativeBlock decoBlock = obj.AddComponent(typeof(MenuDecorativeBlock)) as MenuDecorativeBlock;
        if (decoBlock != null)
        {
            decoBlock.dustPrefab = dustPrefab;
            decoBlock.explosionPrefab = explosionPrefab;
            decoBlock.destroyBelowY = groundSurfaceY - 1.5f;
        }

        spawnedBlocks.Add(obj);
        return obj;
    }
}