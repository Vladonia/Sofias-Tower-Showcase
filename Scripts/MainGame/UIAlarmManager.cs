using UnityEngine;
using UnityEngine.UI;

public class UIAlarmManager : MonoBehaviour
{
    public static UIAlarmManager Instance { get; private set; }

    [Header("Единый Баннер Тревоги (Смена спрайта)")]
    [SerializeField] private GameObject alarmBannerPanel;       // Общий объект плашки тревоги
    [SerializeField] private Image alarmBannerImage;            // Компонент Image на этой плашке
    [SerializeField] private Sprite airAlarmSprite;             // Спрайт "Внимание! Налет БПЛА!"
    [SerializeField] private Sprite gasAlarmSprite;             // Спрайт "Внимание! Утечка газа!"
    [SerializeField] private GameObject exitTrackingButton;     // Кнопка "Выйти из режима наблюдения"

    [Header("Новая Система Слоев (Оптимизация WebGL)")]
    [Tooltip("Повесь компонент Canvas Group на родительский объект всего игрового UI и перетащи сюда")]
    [SerializeField] private CanvasGroup mainGameplayCanvasGroup;

    private bool isAirAlarmActive = false;
    private bool isGasAlarmActive = false;

    private float droneCheckTimer = 0f;
    private const float DRONE_CHECK_INTERVAL = 0.25f;

    private void Awake()
    {
        if (Instance == null) Instance = this;
    }

    private void Start()
    {
        if (alarmBannerImage == null && alarmBannerPanel != null)
        {
            alarmBannerImage = alarmBannerPanel.GetComponent<Image>();
        }

        if (alarmBannerPanel != null) alarmBannerPanel.SetActive(false);
        if (exitTrackingButton != null) exitTrackingButton.SetActive(false);
    }

    private void Update()
    {
        // Страховка от зависания плашки БПЛА при волнах дронов и прыжках камеры на газ/башню
        if (isAirAlarmActive)
        {
            droneCheckTimer += Time.deltaTime;
            if (droneCheckTimer >= DRONE_CHECK_INTERVAL)
            {
                droneCheckTimer = 0f;
                VerifyActiveAirThreats();
            }
        }
    }

    // Проверяет, остался ли в небе хотя бы один активный дрон, представляющий угрозу башне
    public void VerifyActiveAirThreats()
    {
        GryundexDrone[] drones = Object.FindObjectsByType<GryundexDrone>(FindObjectsSortMode.None);
        bool anyThreatAlive = false;

        foreach (GryundexDrone d in drones)
        {
            if (d != null && d.gameObject.activeInHierarchy && d.IsThreatActive)
            {
                anyThreatAlive = true;
                break;
            }
        }

        if (!anyThreatAlive && isAirAlarmActive)
        {
            DeactivateAirAlarm();
        }
    }

    private void UpdateAlarmBannerVisual()
    {
        if (alarmBannerPanel == null) return;

        bool hasAnyAlarm = isAirAlarmActive || isGasAlarmActive;
        alarmBannerPanel.SetActive(hasAnyAlarm);

        if (hasAnyAlarm && alarmBannerImage != null)
        {
            // Приоритет на газ (так как на него всего 6 секунд), если газа нет — ставим БПЛА
            if (isGasAlarmActive && gasAlarmSprite != null)
            {
                alarmBannerImage.sprite = gasAlarmSprite;
            }
            else if (isAirAlarmActive && airAlarmSprite != null)
            {
                alarmBannerImage.sprite = airAlarmSprite;
            }
        }

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.SetAirAlarmAudioState(isAirAlarmActive);
            SoundManager.Instance.SetGasAlarmLoop(isGasAlarmActive);
        }
    }

    public void ActivateAirAlarm()
    {
        isAirAlarmActive = true;
        droneCheckTimer = 0f;
        UpdateAlarmBannerVisual();

        if (CameraFollow.Instance != null && CameraFollow.Instance.isDroneTrackingEnabled)
        {
            if (exitTrackingButton != null) exitTrackingButton.SetActive(true);
            SetGameplayUIState(false);
        }
        else
        {
            if (exitTrackingButton != null) exitTrackingButton.SetActive(false);
            SetGameplayUIState(true);
        }
    }

    // Полная зачистка и безопасный возврат к нормальной жизни
    public void DeactivateAirAlarm()
    {
        isAirAlarmActive = false;
        UpdateAlarmBannerVisual();

        if (exitTrackingButton != null) exitTrackingButton.SetActive(false);
        SetGameplayUIState(true);
    }

    public void ActivateGasAlarm()
    {
        isGasAlarmActive = true;
        UpdateAlarmBannerVisual();
    }

    public void DeactivateGasAlarm()
    {
        isGasAlarmActive = false;
        UpdateAlarmBannerVisual();
    }

    // КНОПКА UI: Ручной выход из режима слежения по нажатию игрока
    public void OnManualExitButtonClick()
    {
        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.StopDroneTracking();
        }

        if (exitTrackingButton != null) exitTrackingButton.SetActive(false);
        SetGameplayUIState(true);
    }

    private void SetGameplayUIState(bool isVisible)
    {
        if (mainGameplayCanvasGroup == null) return;

        mainGameplayCanvasGroup.alpha = isVisible ? 1f : 0f;
        mainGameplayCanvasGroup.blocksRaycasts = isVisible;
        mainGameplayCanvasGroup.interactable = isVisible;
    }
}
