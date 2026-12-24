using UnityEngine;

public class CameraFollow : MonoBehaviour
{
    public static CameraFollow Instance { get; private set; }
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
    [SerializeField] private float defaultAuthSize = 5.0f;
    [SerializeField] private float droneFocusAuthSize = 3.0f;
    [SerializeField] private float fovChangeSpeed = 2.0f;

    public bool isDroneTrackingEnabled = true;

    private Transform targetDroneTransform;
    private float savedCameraYBeforeAlarm;
    private Camera camComponent;

    private float shakeDuration = 0f;
    private float shakeMagnitude = 0.1f;
    private float dampingSpeed = 1.0f;

    private float targetY;
    private bool isManualControlling = false;
    private bool isProgramMoving = false;

    private Vector2 lastPointerPosition;
    private Transform spawnPointTransform;
    public bool IsProgramMoving => isProgramMoving;
    public bool IsAtTarget => spawnPointTransform != null && Mathf.Abs(transform.position.y - GetCraneTargetY()) < 0.1f;
    public bool IsTargetUpperThanView => spawnPointTransform != null && (spawnPointTransform.position.y - craneYOffset) - transform.position.y > 3.0f;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        camComponent = GetComponent<Camera>();
    }

    private void Start()
    {
        isDroneTrackingEnabled = PlayerPrefs.GetInt("Game_DroneTracking", 1) == 1;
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
        targetY = hasPlacedFloors ? GetCraneTargetY() : minHeight;
        transform.position = new Vector3(0f, targetY, transform.position.z);
    }

    private void Update()
    {
        HandleManualScrollNewInput();
    }

    private void HandleManualScrollNewInput()
    {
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
        float targetSize = (currentMode == CameraMode.FollowDrone) ? droneFocusAuthSize : defaultAuthSize;
        camComponent.orthographicSize = Mathf.MoveTowards(camComponent.orthographicSize, targetSize, fovChangeSpeed * Time.deltaTime);

        if (isManualControlling)
        {
            targetY = Mathf.Clamp(targetY, minHeight, maxScrollHeight);
            ApplyPositionWithShake(0f, targetY);
            return;
        }
        if (isProgramMoving)
        {
            float targetX = 0f;

            if (currentMode == CameraMode.FollowCrane)
            {
                targetY = craneTargetY;
            }
            else if (currentMode == CameraMode.FollowDrone)
            {
                if (targetDroneTransform != null)
                {
                    int droneDir = 1;
                    GryundexDrone droneScript = targetDroneTransform.GetComponent<GryundexDrone>();
                    if (droneScript != null)
                    {
                        droneDir = droneScript.FlightDirection;
                    }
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
            float clampedTargetY = (currentMode == CameraMode.FollowDrone) ? targetY : Mathf.Clamp(targetY, minHeight, maxScrollHeight);
            
            float distance = Vector2.Distance(new Vector2(transform.position.x, transform.position.y), new Vector2(targetX, clampedTargetY));
            float currentSmoothSpeed = Mathf.Lerp(baseSmoothSpeed, maxSmoothSpeed, distance / 10f);
            float smoothedX = Mathf.Lerp(transform.position.x, targetX, currentSmoothSpeed * Time.deltaTime);
            float smoothedY = Mathf.Lerp(transform.position.y, clampedTargetY, currentSmoothSpeed * Time.deltaTime);
            if (distance < 0.02f)
            {
                smoothedX = targetX;
                smoothedY = clampedTargetY;
                if (currentMode != CameraMode.FollowDrone) isProgramMoving = false;
            }

            ApplyPositionWithShake(smoothedX, smoothedY);
        }
        else
        {
            float smoothedX = Mathf.Lerp(transform.position.x, 0f, baseSmoothSpeed * Time.deltaTime);
            ApplyPositionWithShake(smoothedX, transform.position.y);
        }
    }
    public float GetCraneTargetY()
    {
        if (spawnPointTransform != null)
        {
            return spawnPointTransform.position.y - craneYOffset;
        }
        return 0f;
    }
    public void GoToTop()
    {
        currentMode = CameraMode.FollowCrane;
        isProgramMoving = true;
    }
    public void FocusOnFloor(float floorWorldY)
    {
        currentMode = CameraMode.FollowFloor;
        targetY = floorWorldY;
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
    public void StartDroneTracking(Transform droneTransform)
    {
        if (!isDroneTrackingEnabled) return;
        savedCameraYBeforeAlarm = transform.position.y;

        targetDroneTransform = droneTransform;
        currentMode = CameraMode.FollowDrone;
        isProgramMoving = true;
    }
    public void StopDroneTracking()
    {
        if (currentMode != CameraMode.FollowDrone) return;

        targetDroneTransform = null;
        currentMode = CameraMode.FollowFloor;
        targetY = savedCameraYBeforeAlarm;
        isProgramMoving = true;
    }
}
