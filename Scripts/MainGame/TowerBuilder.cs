using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class TowerBuilder : MonoBehaviour
{
    [Header("Ссылки")]
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private TextMeshProUGUI mainButtonText;

    [Header("Настройки Лутбокса (Типы этажей)")]
    [SerializeField] private FloorType[] availableFloorTypes;
    public FloorType[] AvailableFloorTypes => availableFloorTypes;

    [Header("Настройки движения крана")]
    [SerializeField] private float moveSpeed = 2.5f;
    [SerializeField] private float moveRange = 2.5f;

    [Header("Экономика")]
    [SerializeField] private double baseFloorCost = 10;
    public int ActiveFloorCount { get; set; } = 0;

    [Header("Сейсмоустойчивый фундамент (Престиж, до 5 ур.)")]
    [SerializeField] private double baseSeismicFoundationCost = 62500;
    public const int MAX_SEISMIC_FOUNDATION_LEVEL = 5;
    public bool prestigeSeismicFoundationUnlocked = false;

    public int SeismicFoundationLevel { get; private set; } = 0;

    // Стартовая цена 62 500, каждый следующий уровень в 2 раза дороже
    public double CurrentSeismicFoundationCost => baseSeismicFoundationCost * Mathf.Pow(2f, SeismicFoundationLevel);

    // Множитель раскачки от землетрясения: каждый уровень режет на 19% (на 5 ур. остаётся 5%)
    public float EarthquakeSwayMultiplier => Mathf.Clamp01(1.0f - (SeismicFoundationLevel * 0.19f));

    public void BuySeismicFoundationUpgrade()
    {
        if (!prestigeSeismicFoundationUnlocked || SeismicFoundationLevel >= MAX_SEISMIC_FOUNDATION_LEVEL) return;

        double cost = CurrentSeismicFoundationCost;
        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
        {
            SeismicFoundationLevel++;

            UIManager ui = Object.FindAnyObjectByType<UIManager>();
            if (ui != null) ui.UpdateShopUI();
        }
    }
    public void SetSeismicFoundationLevelFromSave(int lvl)
    {
        SeismicFoundationLevel = Mathf.Clamp(lvl, 0, MAX_SEISMIC_FOUNDATION_LEVEL);
    }

    private bool hasFloorInCrane = false;
    private GameObject previewFloor;
    private FloorType currentSelectedType;
    private bool isAligningTower = false;
    public double GetFloorCostAtCount(int count)
    {
        if (count <= 8)
        {
            // От 10 до 2560 (множитель x2)
            return baseFloorCost * System.Math.Pow(2.0, count);
        }
        else if (count <= 11)
        {
            // От 2560 до 8640 (множитель x1.5)
            return 2560.0 * System.Math.Pow(1.5, count - 8);
        }
        else
        {
            // От 8640 и выше (множитель x1.25)
            return 8640.0 * System.Math.Pow(1.25, count - 11);
        }
    }

    public double CurrentFloorCost => GetFloorCostAtCount(ActiveFloorCount);

    public double CurrentAlignCost
    {
        get
        {
            if (ActiveFloorCount <= 0) return 0;
            double totalTowerValue = 0;
            for (int i = 0; i < ActiveFloorCount; i++)
            {
                totalTowerValue += GetFloorCostAtCount(i);
            }
            return totalTowerValue * 0.25;
        }
    }
    public bool HasFloorInCrane => hasFloorInCrane;

    private void Start()
    {
        UpdateMainButtonText();
    }

    private void Update()
    {
        Floor[] allFloors = Object.FindFirstObjectByType<Floor>() != null
            ? Object.FindObjectsByType<Floor>(FindObjectsSortMode.None)
            : System.Array.Empty<Floor>();

        float highestY = -4f;

        foreach (Floor floor in allFloors)
        {
            if (floor.IsPlaced && floor.transform.position.y > highestY)
            {
                highestY = floor.transform.position.y;
            }
        }

        float craneWorldY = highestY + 3.5f;

        if (hasFloorInCrane)
        {
            float newX = Mathf.PingPong(Time.time * moveSpeed, moveRange * 2) - moveRange;
            spawnPoint.position = new Vector3(newX, craneWorldY, 0f);
        }
        else
        {
            spawnPoint.position = new Vector3(0f, craneWorldY, 0f);
        }
    }

    public void BuyFloorFromShop()
    {
        if (hasFloorInCrane) return;

        double currentCost = CurrentFloorCost;

        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(currentCost))
        {
            StartCoroutine(LiftCameraAndThenSpawnRoutine(currentCost));
        }
    }

    private System.Collections.IEnumerator LiftCameraAndThenSpawnRoutine(double currentCost)
    {
        hasFloorInCrane = true;

        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.GoToTop();
        }
        else
        {
            yield break;
        }

        while (CameraFollow.Instance != null && CameraFollow.Instance.IsProgramMoving)
        {
            yield return null;
        }

        currentSelectedType = GetRandomFloorType();
        previewFloor = Instantiate(currentSelectedType.floorPrefab, spawnPoint.position, Quaternion.identity);
        previewFloor.transform.SetParent(spawnPoint);
        previewFloor.transform.localPosition = Vector3.zero;

        // --- УМНЫЙ НАКАТ СЛУЧАЙНОГО СПРАЙТА ИЗ ПУЛА ВАРИАНТА ---
        int randomTextureIndex = 0;
        if (previewFloor.TryGetComponent<SpriteRenderer>(out var spriteRendererComponent))
        {
            // Проверяем, что пул текстур вообще заполнен в инспекторе
            if (currentSelectedType.floorSpritesPool != null && currentSelectedType.floorSpritesPool.Length > 0)
            {
                // Если картинка одна — берем её, если несколько — выбираем случайный индекс
                if (currentSelectedType.floorSpritesPool.Length == 1)
                {
                    spriteRendererComponent.sprite = currentSelectedType.floorSpritesPool[0];
                }
                else
                {
                    randomTextureIndex = Random.Range(0, currentSelectedType.floorSpritesPool.Length);
                    spriteRendererComponent.sprite = currentSelectedType.floorSpritesPool[randomTextureIndex];
                    Debug.Log($"🎲 Для отсека {currentSelectedType.name} выбрана случайная текстура №{randomTextureIndex + 1}");
                }
            }

            // Сохраняем применение цвета редкости (альфа/тон), если необходимо
            spriteRendererComponent.color = currentSelectedType.color;
        }

        if (previewFloor.TryGetComponent<Floor>(out var floorScript))
        {
            floorScript.InitFloor(currentSelectedType, currentCost);
            floorScript.savedFloorTypeIndex = System.Array.IndexOf(availableFloorTypes, currentSelectedType);
            floorScript.savedSpriteIndex = randomTextureIndex;
        }

        if (previewFloor.TryGetComponent<Rigidbody2D>(out var rb))
        {
            rb.isKinematic = true;
        }

        // ИСПРАВЛЕНИЕ БАГА: Полностью вырезан старый поиск PanelTogglePattern.
        // Находим наш центральный UIManager и даем команду плавно свернуть шторку магазина!
        UIManager ui = Object.FindAnyObjectByType<UIManager>();
        if (ui != null)
        {
            // Так как при покупке магазин гарантированно открыт, 
            // этот вызов бесшовно запустит корутину ClosePanelRoutine
            ui.ToggleShopPanel();
        }

        UpdateMainButtonText();
    }

    private FloorType GetRandomFloorType()
    {
        if (availableFloorTypes == null || availableFloorTypes.Length == 0)
        {
            return new FloorType { name = "Дефолт", color = Color.white, goldGeneration = 1, dropChance = 100 };
        }

        float totalWeight = 0;
        foreach (var type in availableFloorTypes) totalWeight += type.dropChance;

        float randomValue = Random.Range(0, totalWeight);
        float processedWeight = 0;

        foreach (var type in availableFloorTypes)
        {
            processedWeight += type.dropChance;
            if (randomValue <= processedWeight)
            {
                return type;
            }
        }

        return availableFloorTypes[0];
    }

    public void AlignTowerFromShop()
    {
        if (isAligningTower || ActiveFloorCount <= 0) return;

        double cost = CurrentAlignCost;
        if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayAlignTower();
            StartCoroutine(AlignTowerRoutine());

            UIManager ui = Object.FindAnyObjectByType<UIManager>();
            if (ui != null)
            {
                ui.ToggleShopPanel();
            }
        }
    }
    private System.Collections.IEnumerator AlignTowerRoutine()
    {
        isAligningTower = true;

        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        List<Floor> placedFloors = new List<Floor>();

        foreach (Floor f in allFloors)
        {
            if (f.IsPlaced) placedFloors.Add(f);
        }

        if (placedFloors.Count == 0)
        {
            isAligningTower = false;
            yield break;
        }

        // 1. Временно отключаем физику у всех установленных блоков и скреплённых групп
        List<Rigidbody2D> rigidbodies = new List<Rigidbody2D>();
        foreach (Floor f in placedFloors)
        {
            Rigidbody2D targetRb = f.CurrentWeldedGroup != null ? f.CurrentWeldedGroup.GroupRigidbody : f.GetComponent<Rigidbody2D>();
            if (targetRb != null && !rigidbodies.Contains(targetRb))
            {
                targetRb.linearVelocity = Vector2.zero;
                targetRb.angularVelocity = 0f;
                targetRb.isKinematic = true;
                rigidbodies.Add(targetRb);
            }
        }

        // 2. Сортируем блоки снизу вверх по Y и разбиваем на горизонтальные ярусы (для колонн в ряд)
        placedFloors.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));

        List<List<Floor>> tiers = new List<List<Floor>>();
        foreach (Floor f in placedFloors)
        {
            bool addedToExistingTier = false;
            foreach (var tier in tiers)
            {
                // Если разница по высоте Y меньше 0.5м — это один и тот же ярус (например, соседние колонны)
                if (Mathf.Abs(tier[0].transform.position.y - f.transform.position.y) < 0.5f)
                {
                    tier.Add(f);
                    addedToExistingTier = true;
                    break;
                }
            }

            if (!addedToExistingTier)
            {
                tiers.Add(new List<Floor> { f });
            }
        }

        // 3. Рассчитываем идеальные X-координаты для каждого яруса с учетом реальной ширины блоков
        Dictionary<Floor, Vector3> startPositions = new Dictionary<Floor, Vector3>();
        Dictionary<Floor, Quaternion> startRotations = new Dictionary<Floor, Quaternion>();
        Dictionary<Floor, float> targetXPositions = new Dictionary<Floor, float>();

        foreach (var tier in tiers)
        {
            // Сортируем блоки внутри яруса слева направо, чтобы колонны не менялись местами
            tier.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

            float totalTierWidth = 0f;
            List<float> blockWidths = new List<float>();

            foreach (Floor f in tier)
            {
                float width = 1f;
                if (f.TryGetComponent<Collider2D>(out var col)) width = col.bounds.size.x;
                else if (f.TryGetComponent<SpriteRenderer>(out var sr)) width = sr.bounds.size.x;

                blockWidths.Add(width);
                totalTierWidth += width;
            }

            // Начинаем расстановку от левого края симметрично относительно центра 0f
            float currentLeftEdge = -totalTierWidth / 2f;

            for (int i = 0; i < tier.Count; i++)
            {
                Floor f = tier[i];
                float blockCenterX = currentLeftEdge + (blockWidths[i] / 2f);

                startPositions[f] = f.transform.position;
                startRotations[f] = f.transform.rotation;
                targetXPositions[f] = blockCenterX;

                currentLeftEdge += blockWidths[i];
            }
        }

        // 4. Плавно сдвигаем все этажи и выпрямляем их наклон в 0° за 0.35 секунды
        float duration = 0.35f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / duration);

            foreach (Floor f in placedFloors)
            {
                if (f == null) continue;
                Vector3 sPos = startPositions[f];
                float newX = Mathf.Lerp(sPos.x, targetXPositions[f], t);
                f.transform.position = new Vector3(newX, f.transform.position.y, sPos.z);
                f.transform.rotation = Quaternion.Lerp(startRotations[f], Quaternion.identity, t);
            }
            yield return null;
        }

        // Финальная точная фиксация и возврат физики
        foreach (Floor f in placedFloors)
        {
            if (f == null) continue;
            f.transform.position = new Vector3(targetXPositions[f], f.transform.position.y, startPositions[f].z);
            f.transform.rotation = Quaternion.identity;
        }

        foreach (var rb in rigidbodies)
        {
            if (rb != null) rb.isKinematic = false;
        }

        isAligningTower = false;
    }

    public void MainButtonClick()
    {
        if (hasFloorInCrane)
        {
            hasFloorInCrane = false;

            if (previewFloor != null)
            {
                previewFloor.transform.SetParent(null);
                if (previewFloor.TryGetComponent<Rigidbody2D>(out var rb))
                {
                    rb.isKinematic = false;
                }
                previewFloor = null;
            }

            UpdateMainButtonText();
        }
        else
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayFarmClick();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.ClickBuild();
            }
        }
    }

    public void UpdateMainButtonText()
    {
        if (mainButtonText != null)
        {
            mainButtonText.text = hasFloorInCrane ? "РАЗМЕСТИТЬ" : "ФАРМИТЬ!";
        }
    }
}