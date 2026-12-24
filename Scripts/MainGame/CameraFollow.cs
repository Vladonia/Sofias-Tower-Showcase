using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public static CameraFollow Instance { get; private set; }

    // Перечисление для режимов работы автоматики
    // Расширяем режимы работы камеры
    private enum CameraMode { FollowCrane, FollowFloor, FollowDrone }
    private CameraMode currentMode = CameraMode.FollowCrane;

    [Header("Настройки слежения")]
    [SerializeField] private float baseSmoothSpeed = 3f;
    [SerializeField] private float maxSmoothSpeed = 10f;
    [SerializeField] private float minHeight = -2.5f;
    [SerializeField] private float craneYOffset = 2.0f;
    [Header("Настройки ручного скролла")]
    [SerializeField] private float scrollSpeed = 0.01f;
    [Header("Настройки FOV и Тревоги")]
    [SerializeField] private float defaultAuthSize = 5.0f; // Твой базовый FOV
    [SerializeField] private float droneFocusAuthSize = 3.0f; // FOV при слежении
    [SerializeField] private float fovChangeSpeed = 2.0f; // Скорость изменения размера экрана

    public bool isDroneTrackingEnabled = true;

    private Transform targetDroneTransform; // Ссылка на летящий дрон Грюндекс
    private float savedCameraYBeforeAlarm;   // Сюда сохраняем позицию возврата
    private Camera camComponent;

    private float shakeDuration = 0f;
    private float shakeMagnitude = 0.1f;
    private float dampingSpeed = 1.0f;

    private float targetY;
    private bool isManualControlling = false;
    private bool isProgramMoving = false;

    private Vector2 lastPointerPosition;
    private Transform spawnPointTransform;

    // Публичное свойство для корутины в TowerBuilder
    public bool IsProgramMoving => isProgramMoving;

    // Проверяем долет до цели на основе ЖИВОЙ координаты крана
    public bool IsAtTarget => spawnPointTransform != null && Mathf.Abs(transform.position.y - GetCraneTargetY()) < 0.1f;

    // Кнопка активна, если кран скрылся вверху экрана
    public bool IsTargetUpperThanView => spawnPointTransform != null && (spawnPointTransform.position.y - craneYOffset) - transform.position.y > 3.0f;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        camComponent = GetComponent<Camera>(); // Кэшируем саму камеру для изменения Size
    }

    private void Start()
    {
        isDroneTrackingEnabled = PlayerPrefs.GetInt("Game_DroneTracking", 1) == 1;
        // Ищем объект SpawnPoint на сцене
        GameObject spawnPointObj = GameObject.Find("SpawnPoint");
        if (spawnPointObj != null)
        {
            spawnPointTransform = spawnPointObj.transform;
            Debug.Log("Камера успешно подключилась к SpawnPoint по имени!");
        }
        else
        {
            Debug.LogError("КРИТИЧЕСКАЯ ОШИБКА: Объект с именем 'SpawnPoint' не найден на сцене! Проверь имя в Hierarchy.");
        }

        // ЖЕСТКИЙ ФИКС СТАРТА: Проверяем, есть ли уже размещенные этажи
        Floor[] allFloors = Object.FindFirstObjectByType<Floor>() != null
            ? Object.FindObjectsByType<Floor>(FindObjectsSortMode.None)
            : System.Array.Empty<Floor>();

        bool hasPlacedFloors = false;
        foreach (Floor floor in allFloors)
        {
            if (floor.IsPlaced)
            {
                hasPlacedFloors = true;
                break;
            }
        }

        // Если игра только началась и этажей нет — жестко ставим -2.5f. Иначе — берем позицию крана.
        targetY = hasPlacedFloors ? GetCraneTargetY() : minHeight;

        // Мгновенно телепортируем камеру в правильную стартовую точку
        transform.position = new Vector3(0f, targetY, transform.position.z);
    }

    private void Update()
    {
        HandleManualScrollNewInput();
    }

    private void HandleManualScrollNewInput()
    {
        // ЖЕСТКАЯ БЛОКИРОВКА: Если камера следит за дроном — ручной скролл полностью парализован!
        if (currentMode == CameraMode.FollowDrone)
        {
            isManualControlling = false;
            return;
        }

        var pointer = UnityEngine.InputSystem.Pointer.current;
        if (pointer == null) return;

        if (pointer.press.wasPressedThisFrame)
        {
            if (UnityEngine.EventSystems.EventSystem.current != null)
            {
                bool hitUI = UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject() ||
                             UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(0);

                if (hitUI)
                {
                    isManualControlling = false;
                    return;
                }
            }

            Vector2 mouseWorldPos = Camera.main.ScreenToWorldPoint(pointer.position.ReadValue());
            RaycastHit2D hit = Physics2D.Raycast(mouseWorldPos, Vector2.zero);

            if (hit.collider != null)
            {
                Floor floorScript = hit.collider.GetComponent<Floor>();
                if (floorScript != null && floorScript.IsPlaced)
                {
                    isManualControlling = false;
                    return;
                }
            }

            isManualControlling = true;
            isProgramMoving = false;
            targetY = transform.position.y;
            lastPointerPosition = pointer.position.ReadValue();
        }

        if (pointer.press.isPressed && isManualControlling)
        {
            Vector2 currentPointerPos = pointer.position.ReadValue();
            float deltaY = currentPointerPos.y - lastPointerPosition.y;

            targetY -= deltaY * scrollSpeed;
            lastPointerPosition = currentPointerPos;
        }
        else if (pointer.press.wasReleasedThisFrame)
        {
            isManualControlling = false;
        }
    }

    private void LateUpdate()
    {
        if (camComponent == null) return;

        float craneTargetY = GetCraneTargetY();
        float maxScrollHeight = craneTargetY + 3f;

        // --- УПРАВЛЕНИЕ FOV (SIZE) КАМЕРЫ ПО ТЗ ---
        float targetSize = (currentMode == CameraMode.FollowDrone) ? droneFocusAuthSize : defaultAuthSize;
        camComponent.orthographicSize = Mathf.MoveTowards(camComponent.orthographicSize, targetSize, fovChangeSpeed * Time.deltaTime);

        if (isManualControlling)
        {
            targetY = Mathf.Clamp(targetY, minHeight, maxScrollHeight);
            ApplyPositionWithShake(0f, targetY); // В ручном режиме X всегда центрирован в 0
            return;
        }

        // АВТОМАТИКА КАМЕРЫ
        if (isProgramMoving)
        {
            float targetX = 0f; // Базово камера центрирована по оси башни

            if (currentMode == CameraMode.FollowCrane)
            {
                targetY = craneTargetY;
            }
            else if (currentMode == CameraMode.FollowDrone)
            {
                // КИНЕМАТОГРАФИЧНЫЙ ФОКУС ПО X И Y С ЖЕСТКИМ МАТЕМАТИЧЕСКИМ ФИКСОМ ОБГОНА
                if (targetDroneTransform != null)
                {
                    // ИСПРАВЛЕНИЕ БАГА №2: Запрашиваем у дрона направление полета
                    int droneDir = 1;
                    GryundexDrone droneScript = targetDroneTransform.GetComponent<GryundexDrone>();
                    if (droneScript != null)
                    {
                        droneDir = droneScript.FlightDirection;
                    }

                    // Если летит слева (droneDir = 1), камера бежала впереди, компенсируем сдвигом влево (-2.742f)
                    // Если летит справа (droneDir = -1), компенсируем сдвигом вправо (+2.742f)
                    float xOffsetFix = 2.178f * droneDir;

                    targetX = targetDroneTransform.position.x + xOffsetFix;
                    targetY = targetDroneTransform.position.y;
                }
                else
                {
                    StopDroneTracking();
                    return;
                }
            }

            // Ограничиваем Y для всех режимов, кроме дрона (дрону можно улетать выше/ниже границ башни)
            float clampedTargetY = (currentMode == CameraMode.FollowDrone) ? targetY : Mathf.Clamp(targetY, minHeight, maxScrollHeight);
            
            float distance = Vector2.Distance(new Vector2(transform.position.x, transform.position.y), new Vector2(targetX, clampedTargetY));
            float currentSmoothSpeed = Mathf.Lerp(baseSmoothSpeed, maxSmoothSpeed, distance / 10f);

            // Плавный интерполяционный долет по обеим осям на лету
            float smoothedX = Mathf.Lerp(transform.position.x, targetX, currentSmoothSpeed * Time.deltaTime);
            float smoothedY = Mathf.Lerp(transform.position.y, clampedTargetY, currentSmoothSpeed * Time.deltaTime);

            // Микроснап на месте
            if (distance < 0.02f)
            {
                smoothedX = targetX;
                smoothedY = clampedTargetY;
                if (currentMode != CameraMode.FollowDrone) isProgramMoving = false; // Дрон трекается непрерывно
            }

            ApplyPositionWithShake(smoothedX, smoothedY);
        }
        else
        {
            // Возвращаем X в ноль, если автоматика отключилась
            float smoothedX = Mathf.Lerp(transform.position.x, 0f, baseSmoothSpeed * Time.deltaTime);
            ApplyPositionWithShake(smoothedX, transform.position.y);
        }
    }

    // Рассчитывает чистый Y камеры строго на основе живой позиции крана
    public float GetCraneTargetY()
    {
        if (spawnPointTransform != null)
        {
            return spawnPointTransform.position.y - craneYOffset;
        }
        return 0f;
    }

    // Включает слежение за краном (при покупке, клике кнопки "Вверх" или падении блоков)
    public void GoToTop()
    {
        currentMode = CameraMode.FollowCrane;
        isProgramMoving = true;
    }

    // --- НОВЫЙ МЕТОД: ПЛАВНОЕ ЦЕНТРИРОВАНИЕ НА ВЫБРАННОМ ЭТАЖЕ ---
    public void FocusOnFloor(float floorWorldY)
    {
        currentMode = CameraMode.FollowFloor;
        targetY = floorWorldY; // Выставляем целевую координату центра этажа
        isProgramMoving = true;
    }

    private void ApplyPositionWithShake(float xPos, float yPos)
    {
        if (shakeDuration > 0)
        {
            float randomYOffset = Random.Range(-shakeMagnitude, shakeMagnitude);
            transform.position = new Vector3(xPos, yPos + randomYOffset, transform.position.z);
            shakeDuration -= Time.deltaTime * dampingSpeed;
        }
        else
        {
            transform.position = new Vector3(xPos, yPos, transform.position.z);
        }
    }

    public void TriggerShake(float duration, float magnitude)
    {
        shakeDuration = duration;
        shakeMagnitude = magnitude;
    }
    // ПУБЛИЧНЫЙ МЕТОД: Включает кинематографичный фокус на БПЛА
    public void StartDroneTracking(Transform droneTransform)
    {
        if (!isDroneTrackingEnabled) return; // Если режим выключен чекбоксом — игнорируем фокус

        // Запоминаем, где была камера игрока до сирены тревоги
        savedCameraYBeforeAlarm = transform.position.y;

        targetDroneTransform = droneTransform;
        currentMode = CameraMode.FollowDrone;
        isProgramMoving = true;
    }

    // ПУБЛИЧНЫЙ МЕТОД: Возвращает камеру обратно на законное место башни
    public void StopDroneTracking()
    {
        if (currentMode != CameraMode.FollowDrone) return;

        targetDroneTransform = null;
        currentMode = CameraMode.FollowFloor; // Переводим в стейт возврата по Y
        targetY = savedCameraYBeforeAlarm;     // Целимся в сохраненную точку
        isProgramMoving = true;
    }
}
