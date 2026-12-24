using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class UIManager : MonoBehaviour
{
    [Header("Главный экран UI")]
    [SerializeField] private TextMeshProUGUI goldText;
    [SerializeField] private TextMeshProUGUI passiveIncomeText;
    [SerializeField] private GameObject returnToTopButton;

    [Header("Панель Статистики UI")]
    [SerializeField] private TextMeshProUGUI currentFloorsText;
    [SerializeField] private TextMeshProUGUI currentHeightText;
    [SerializeField] private TextMeshProUGUI maxFloorsRecordText;
    [SerializeField] private TextMeshProUGUI maxHeightRecordText;

    [Header("Магазин UI")]
    [SerializeField] private TextMeshProUGUI cardPriceButtonText;
    [SerializeField] private TextMeshProUGUI alignTowerPriceText;
    [SerializeField] private TextMeshProUGUI seismicFoundationLevelText;
    [SerializeField] private TextMeshProUGUI seismicFoundationPriceText;
    [Header("Объекты карточек Магазина (скрываются до открытия в Престиже)")]
    [SerializeField] private GameObject accountantCardObject;
    [SerializeField] private GameObject seismicFoundationCardObject;
    [SerializeField] private GameObject emergencyTabOrSectionObject; // Вся вкладка/кнопка раздела Экстренных служб
    [SerializeField] private GameObject stationCardObject;
    [SerializeField] private GameObject fireServiceCardObject;
    [SerializeField] private GameObject repairServiceCardObject;
    [SerializeField] private GameObject gasServiceCardObject;
    [SerializeField] private GameObject policeServiceCardObject;
    [Header("Карточки Экстренных Служб UI")]
    [SerializeField] private TextMeshProUGUI stationPriceText;      // Цена самого здания (50к)
    [SerializeField] private TextMeshProUGUI fireUpgradePriceText;  // Цена апгрейда Пожарных (МЧС)
    [SerializeField] private TextMeshProUGUI repairUpgradePriceText;// Цена апгрейда Ремонтников (ЖКХ)
    [SerializeField] private TextMeshProUGUI gasUpgradePriceText;
    [SerializeField] private TextMeshProUGUI policeUpgradePriceText;
    [Header("Тексты Уровней Экстренных Служб")]
    [SerializeField] private TextMeshProUGUI fireLevelText;    // Текст уровня Пожарных (МЧС)
    [SerializeField] private TextMeshProUGUI repairLevelText;  // Текст уровня Ремонтников (ЖКХ)
    [SerializeField] private TextMeshProUGUI gasLevelText;
    [SerializeField] private TextMeshProUGUI policeLevelText;

    [Header("Ссылки на Менеджеры")]
    [SerializeField] private TowerBuilder towerBuilder;

    [Header("Разметка левых вкладок")]
    [SerializeField] private RectTransform shopPanelRect;
    [SerializeField] private RectTransform statsPanelRect;
    [SerializeField] private RectTransform prestigePanelRect;
    [SerializeField] private RectTransform vipPanelRect;
    [SerializeField] private float slideSpeed = 5f;

    [Header("Панель Настроек")]
    [SerializeField] private RectTransform settingsPanelRect;
    [SerializeField] private Toggle darkThemeToggle;
    [SerializeField] private Toggle airThreatToggle;
    [SerializeField] private List<ThemeUIElement> themeElementsPool;
    [SerializeField] private Slider musicVolumeSlider;
    [SerializeField] private Slider uiVolumeSlider;
    [SerializeField] private Slider worldVolumeSlider;
    [Header("Настройки перекраски текста")]
    [SerializeField] private List<ThemeTextElement> themeTextPool;
    [Header("Кнопка Престижа (4 состояния: Светлая/Тёмная x Обычная/Акцентная)")]
    [SerializeField] private Image prestigeButtonImage;
    [SerializeField] private Sprite prestigeLightNormalSprite;
    [SerializeField] private Sprite prestigeLightAccentSprite;
    [SerializeField] private Sprite prestigeDarkNormalSprite;
    [SerializeField] private Sprite prestigeDarkAccentSprite;

    private bool hasUnseenQuestCompletion = false;
    [System.Serializable]
    public struct ThemeUIElement
    {
        public Image uiImage;        // Ссылка на Image кнопки/плашки
        public Sprite lightSprite;   // Текстура светлой темы (Выход 1)
        public Sprite darkSprite;    // Текстура тёмной темы (Выход 2)
    }
    [System.Serializable]
    public struct ThemeTextElement
    {
        public TextMeshProUGUI textMeshComponent; // Ссылка на сам компонент текста
        public Color lightColor;                 // Цвет текста для светлой темы
        public Color darkColor;                  // Цвет текста для тёмной темы
    }

    // Кэш для отслеживания запущенных корутин, чтобы панели не конфликтовали
    private Coroutine shopCoroutine;
    private Coroutine statsCoroutine;
    private Coroutine prestigeCoroutine;
    private Coroutine vipCoroutine;

    // Стейты панелей для контроля взаимоисключения
    private bool isShopOpen = false;
    private bool isStatsOpen = false;
    private bool isPrestigeOpen = false;
    private bool isVipOpen = false;
    private Coroutine settingsCoroutine;
    private bool isSettingsOpen = false;
    public static UIManager Instance { get; private set; }
    private bool isTopFireActive = false;
    public bool IsDarkTheme { get; private set; } = false;
    private const string THEME_PREF_KEY = "Game_IsDarkTheme";
    private const string DRONE_TRACK_PREF_KEY = "Game_DroneTracking";

    private void Awake()
    {
        if (Instance == null) Instance = this;
        IsDarkTheme = PlayerPrefs.GetInt(THEME_PREF_KEY, 0) == 1;
    }

    private float baseFloorY = -4f;

    // УНИВЕРСАЛЬНЫЙ МЕТОД СОКРАЩЕНИЯ ЧИСЕЛ (K, M, B) ПО ТЗ
    public static string FormatNumber(double number, bool isWallet, double currentIncome = 0)
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;

        // Железное правило ТЗ №1: все числа до 1000 — всегда отображать как целые!
        if (number < 1000.0)
        {
            return System.Math.Floor(number).ToString("F0", culture);
        }

        // Если это НЕ кошелек (доход или ценники) — жестко держим 2 знака для компактности на кнопках
        if (!isWallet)
        {
            if (number >= 1000000000000000.0) return (number / 1000000000000000.0).ToString("F2", culture) + "Q";
            if (number >= 1000000000000.0) return (number / 1000000000000.0).ToString("F2", culture) + "T";
            if (number >= 1000000000.0) return (number / 1000000000.0).ToString("F2", culture) + "B";
            if (number >= 1000000.0) return (number / 1000000.0).ToString("F2", culture) + "M";
            return (number / 1000.0).ToString("F2", culture) + "K";
        }

        // --- ДИНАМИЧЕСКИЙ РАСЧЕТ ТОЧНОСТИ ДЛЯ КОШЕЛЬКА (isWallet == true) ---

        // 1. Квадриллионы / Триллиарды (Q = 10^15)
        if (number >= 1000000000000000.0)
        {
            int digits = 3;
            if (currentIncome >= 1000000000000000.0) digits = 0;
            else if (currentIncome >= 100000000000000.0) digits = 1;
            else if (currentIncome >= 10000000000000.0) digits = 2;
            return (number / 1000000000000000.0).ToString("F" + digits, culture) + "Q";
        }

        // 2. Триллионы (T = 10^12)
        if (number >= 1000000000000.0)
        {
            int digits = 3;
            if (currentIncome >= 1000000000000.0) digits = 0;
            else if (currentIncome >= 100000000000.0) digits = 1;
            else if (currentIncome >= 10000000000.0) digits = 2;
            // ФИКС БАГА: Теперь делим на ЧЕСТНЫЙ триллион (10^12), а не на миллиард!
            return (number / 1000000000000.0).ToString("F" + digits, culture) + "T";
        }

        // 3. Миллиарды (B = 10^9)
        if (number >= 1000000000.0)
        {
            int digits = 3;
            if (currentIncome >= 1000000000.0) digits = 0;
            else if (currentIncome >= 100000000.0) digits = 1;
            else if (currentIncome >= 10000000.0) digits = 2;
            return (number / 1000000000.0).ToString("F" + digits, culture) + "B";
        }

        // 4. Миллионы (M = 10^6)
        if (number >= 1000000.0)
        {
            int digits = 3;
            if (currentIncome >= 1000000.0) digits = 0;
            else if (currentIncome >= 100000.0) digits = 1;
            else if (currentIncome >= 10000.0) digits = 2;
            return (number / 1000000.0).ToString("F" + digits, culture) + "M";
        }

        // 5. Тысячи (K = 10^3)
        if (number >= 1000.0)
        {
            // НАШ НОВЫЙ ШАГ: Динамическая точность для тысяч на основе дохода сессии!
            int digits = 3;
            if (currentIncome >= 1000.0) digits = 0;        // >= 1K дохода/сек -> целое число
            else if (currentIncome >= 100.0) digits = 1;    // >= 100 дохода/сек -> 1 знак
            else if (currentIncome >= 10.0) digits = 2;     // >= 10 дохода/сек -> 2 знака
            return (number / 1000.0).ToString("F" + digits, culture) + "K";
        }

        return number.ToString("F0", culture);
    }

    private void Start()
    {
        UpdateShopUI();
        InitializePanelToClosedState(shopPanelRect, true);
        InitializePanelToClosedState(statsPanelRect, true);
        InitializePanelToClosedState(prestigePanelRect, true);
        InitializePanelToClosedState(vipPanelRect, true);
        InitializePanelToClosedState(settingsPanelRect, false);

        bool savedDarkTheme = PlayerPrefs.GetInt(THEME_PREF_KEY, 0) == 1;
        bool savedDroneTracking = PlayerPrefs.GetInt(DRONE_TRACK_PREF_KEY, 1) == 1;

        // Выставляем визуальные галочки у чекбоксов без повторного дёрганья событий
        if (darkThemeToggle != null) darkThemeToggle.SetIsOnWithoutNotify(savedDarkTheme);
        if (airThreatToggle != null) airThreatToggle.SetIsOnWithoutNotify(savedDroneTracking);
        float savedMusicStep = Mathf.Clamp(PlayerPrefs.GetFloat("Audio_MusicStep", 5f), 0f, 10f);
        float savedUIStep = Mathf.Clamp(PlayerPrefs.GetFloat("Audio_UIStep", 5f), 0f, 10f);
        float savedWorldStep = Mathf.Clamp(PlayerPrefs.GetFloat("Audio_WorldStep", 5f), 0f, 10f);

        if (musicVolumeSlider != null)
        {
            musicVolumeSlider.minValue = 0f;
            musicVolumeSlider.maxValue = 10f;
            musicVolumeSlider.wholeNumbers = true;
            musicVolumeSlider.SetValueWithoutNotify(savedMusicStep);
            musicVolumeSlider.onValueChanged.AddListener(OnMusicSliderChanged);
        }
        if (uiVolumeSlider != null)
        {
            uiVolumeSlider.minValue = 0f;
            uiVolumeSlider.maxValue = 10f;
            uiVolumeSlider.wholeNumbers = true;
            uiVolumeSlider.SetValueWithoutNotify(savedUIStep);
            uiVolumeSlider.onValueChanged.AddListener(OnUISliderChanged);
        }
        if (worldVolumeSlider != null)
        {
            worldVolumeSlider.minValue = 0f;
            worldVolumeSlider.maxValue = 10f;
            worldVolumeSlider.wholeNumbers = true;
            worldVolumeSlider.SetValueWithoutNotify(savedWorldStep);
            worldVolumeSlider.onValueChanged.AddListener(OnWorldSliderChanged);
        }
        // Применяем обе сохранённые настройки ко всей текущей сцене
        OnThemeCheckboxChanged(savedDarkTheme);
        OnAirThreatCheckboxChanged(savedDroneTracking);
        UpdatePrestigeButtonSprite();
    }

    private void Update()
    {
        double income = GameManager.Instance != null ? GameManager.Instance.EffectiveGoldPerSecond : 0;

        // 1. Монеты VladoniaCoin с адаптивной точностью (подстраиваются под живой доход!)
        if (GameManager.Instance != null && goldText != null)
        {
            string formattedCoins = FormatNumber(GameManager.Instance.Gold, true, income);
            goldText.text = $"{formattedCoins} <sprite=0>";
        }

        // 2. Пассивный доход башни (всегда компактный 2 знака)
        if (goldText != null && passiveIncomeText != null)
        {
            string formattedIncome = FormatNumber(income, false);
            passiveIncomeText.text = $"+{formattedIncome}/сек";
        }

        UpdateReturnToTopButton();
        UpdateStatsPanel();
    }
    // Вызывается из MetaProgressionManager при выполнении любого задания
    public void NotifyQuestCompleted()
    {
        if (!isPrestigeOpen)
        {
            hasUnseenQuestCompletion = true;
            UpdatePrestigeButtonSprite();
        }
    }

    public void UpdatePrestigeButtonSprite()
    {
        if (prestigeButtonImage == null) return;

        bool allRunQuestsDone = MetaProgressionManager.Instance != null && MetaProgressionManager.Instance.AreAllAvailableQuestsCompleted();
        bool shouldUseAccent = hasUnseenQuestCompletion || allRunQuestsDone;

        Sprite targetSprite;
        if (IsDarkTheme)
        {
            targetSprite = shouldUseAccent ? prestigeDarkAccentSprite : prestigeDarkNormalSprite;
        }
        else
        {
            targetSprite = shouldUseAccent ? prestigeLightAccentSprite : prestigeLightNormalSprite;
        }

        if (targetSprite != null)
        {
            prestigeButtonImage.sprite = targetSprite;
        }
    }
    // Вызывается из UIFireRadar, когда появляется или пропадает верхний маячок пожара
    public void SetTopFireState(bool hasTopFire)
    {
        isTopFireActive = hasTopFire;
        UpdateReturnToTopButton();
    }

    // Единое правило видимости кнопки "ВВЕРХ" для всей игры
    public void UpdateReturnToTopButton()
    {
        if (returnToTopButton == null) return;

        bool isWelding = TowerWeldManager.Instance != null && TowerWeldManager.Instance.IsWeldingModeActive;
        bool isHighEnough = CameraFollow.Instance != null && CameraFollow.Instance.IsTargetUpperThanView;

        bool shouldShow = !isTopFireActive && !isWelding && isHighEnough;

        if (returnToTopButton.activeSelf != shouldShow)
        {
            returnToTopButton.SetActive(shouldShow);
        }
    }

    // --- ПУБЛИЧНЫЕ МЕТОДЫ ДЛЯ КНОПОК UI ---

    public void ToggleShopPanel()
    {
        // Передаем: панель, флаг левой панели (true), флаг состояния, корутину
        if (isShopOpen) ClosePanel(shopPanelRect, true, ref isShopOpen, ref shopCoroutine);
        else OpenPanel(shopPanelRect, true, ref isShopOpen, ref shopCoroutine);
    }

    public void ToggleStatsPanel()
    {
        if (isStatsOpen) ClosePanel(statsPanelRect, true, ref isStatsOpen, ref statsCoroutine);
        else OpenPanel(statsPanelRect, true, ref isStatsOpen, ref statsCoroutine);
    }

    public void TogglePrestigePanel()
    {
        if (isPrestigeOpen)
        {
            ClosePanel(prestigePanelRect, true, ref isPrestigeOpen, ref prestigeCoroutine);
        }
        else
        {
            // Сбрасываем временное уведомление о новом задании;
            // но если выполнены ВСЕ задания забега — кнопка всё равно останется акцентной!
            hasUnseenQuestCompletion = false;
            UpdatePrestigeButtonSprite();

            OpenPanel(prestigePanelRect, true, ref isPrestigeOpen, ref prestigeCoroutine);
        }
    }
    public void ToggleVipPanel()
    {
        if (isVipOpen)
        {
            ClosePanel(vipPanelRect, true, ref isVipOpen, ref vipCoroutine);
        }
        else
        {
            OpenPanel(vipPanelRect, true, ref isVipOpen, ref vipCoroutine);
        }
    }
    public void ReturnToMainMenu()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();

        if (MetaProgressionManager.Instance != null)
        {
            MetaProgressionManager.Instance.SaveProgress();
        }

        // Если выходим из незаконченной стройки — обнуляем временный кошелёк текущей башни
        if (GameManager.Instance != null)
        {
            if (RunSaveManager.Instance != null) RunSaveManager.Instance.SaveActiveRun();
            GameManager.Instance.ResetSessionEconomy();
        }

        if (SceneTransitionManager.Instance != null)
            SceneTransitionManager.Instance.LoadSceneWithTransition("MainMenu", SceneTransitionManager.TransitionStyle.MainMenuReturn);
        else
            SceneManager.LoadScene("MainMenu");
    }
    public void ToggleSettingsPanel()
    {
        if (isSettingsOpen) ClosePanel(settingsPanelRect, false, ref isSettingsOpen, ref settingsCoroutine);
        else OpenPanel(settingsPanelRect, false, ref isSettingsOpen, ref settingsCoroutine);
    }
    public void OnMusicSliderChanged(float val)
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.SetMusicVolume(val);
            SoundManager.Instance.PlayUIClick();
        }
    }

    public void OnUISliderChanged(float val)
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.SetUIVolume(val);
            SoundManager.Instance.PlayUIClick();
        }
    }

    public void OnWorldSliderChanged(float val)
    {
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.SetWorldVolume(val);
            SoundManager.Instance.PlayUIClick();
        }
    }
    public void OnThemeCheckboxChanged(bool isDarkTheme)
    {
        if (Time.timeSinceLevelLoad > 0.1f && SoundManager.Instance != null)
            SoundManager.Instance.PlayUIClick();

        IsDarkTheme = isDarkTheme;
        PlayerPrefs.SetInt(THEME_PREF_KEY, isDarkTheme ? 1 : 0);
        PlayerPrefs.Save();

        foreach (var element in themeElementsPool)
        {
            if (element.uiImage == null) continue;
            Sprite targetSprite = isDarkTheme ? element.darkSprite : element.lightSprite;
            if (targetSprite != null) element.uiImage.sprite = targetSprite;
        }

        foreach (var textElement in themeTextPool)
        {
            if (textElement.textMeshComponent == null) continue;
            Color targetColor = isDarkTheme ? textElement.darkColor : textElement.lightColor;
            textElement.textMeshComponent.color = targetColor;
        }

        QuestPanelController questController = Object.FindFirstObjectByType<QuestPanelController>(FindObjectsInactive.Include);
        if (questController != null)
        {
            questController.ApplyThemeToAllCards(isDarkTheme);
        }

        UILineConnector[] connectors = Object.FindObjectsByType<UILineConnector>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var line in connectors)
        {
            if (line != null) line.SetTheme(isDarkTheme);
        }
        UpdatePrestigeButtonSprite();
        MenuBackgroundDirector bgDir = Object.FindAnyObjectByType<MenuBackgroundDirector>();
        if (bgDir != null) bgDir.ApplyMenuBackgroundTheme(isDarkTheme);
    }

    public void OnAirThreatCheckboxChanged(bool isEnabled)
    {
        if (Time.timeSinceLevelLoad > 0.1f && SoundManager.Instance != null)
            SoundManager.Instance.PlayUIClick();

        PlayerPrefs.SetInt(DRONE_TRACK_PREF_KEY, isEnabled ? 1 : 0);
        PlayerPrefs.Save();

        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.isDroneTrackingEnabled = isEnabled;
        }
    }
    // --- ЛОГИКА ДИНАМИЧЕСКОГО СДВИГА И ВЗАИМОИСКЛЮЧЕНИЯ ---

    private void OpenPanel(RectTransform targetPanel, bool isLeftPanel, ref bool stateFlag, ref Coroutine targetCoroutine)
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
        if (targetPanel == null) return;

        if (TowerWeldManager.Instance != null && TowerWeldManager.Instance.IsWeldingModeActive)
        {
            TowerWeldManager.Instance.CancelWeldingMode();
        }

        RepairManager repairMgr = Object.FindAnyObjectByType<RepairManager>();
        if (repairMgr != null)
        {
            repairMgr.CloseRepairPanel();
        }

        CloseAllOtherPanels(targetPanel);

        if (targetCoroutine != null) StopCoroutine(targetCoroutine);

        targetCoroutine = StartCoroutine(OpenPanelRoutine(targetPanel, isLeftPanel));
        stateFlag = true;
    }

    private void ClosePanel(RectTransform targetPanel, bool isLeftPanel, ref bool stateFlag, ref Coroutine targetCoroutine)
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
        if (targetPanel == null || !targetPanel.gameObject.activeSelf) return;

        if (targetCoroutine != null) StopCoroutine(targetCoroutine);

        targetCoroutine = StartCoroutine(ClosePanelRoutine(targetPanel, isLeftPanel));
        stateFlag = false;
    }

    private void CloseAllOtherPanels(RectTransform keepingPanel)
    {
        if (keepingPanel != shopPanelRect) ClosePanel(shopPanelRect, true, ref isShopOpen, ref shopCoroutine);
        if (keepingPanel != statsPanelRect) ClosePanel(statsPanelRect, true, ref isStatsOpen, ref statsCoroutine);
        if (keepingPanel != prestigePanelRect) ClosePanel(prestigePanelRect, true, ref isPrestigeOpen, ref prestigeCoroutine);
        if (keepingPanel != vipPanelRect) ClosePanel(vipPanelRect, true, ref isVipOpen, ref vipCoroutine);
        if (keepingPanel != settingsPanelRect) ClosePanel(settingsPanelRect, false, ref isSettingsOpen, ref settingsCoroutine);
    }

    // --- КОРУТИНЫ ПЛАВНОГО СВЕДЕНИЯ ОТСТУПОВ К НУЛЮ ---

    private void InitializePanelToClosedState(RectTransform panel, bool isLeftPanel)
    {
        if (panel == null) return;
        panel.anchorMin = new Vector2(0f, 0f);
        panel.anchorMax = new Vector2(1f, 1f);

        float width = panel.rect.width;
        float startX = isLeftPanel ? -width : width; // Левая уходит в минус, правая в плюс

        panel.offsetMin = new Vector2(startX, 300f);
        panel.offsetMax = new Vector2(startX, -215f); // Твой кастомный отступ по Y
        panel.gameObject.SetActive(false);
    }

    private IEnumerator OpenPanelRoutine(RectTransform panel, bool isLeftPanel)
    {
        panel.gameObject.SetActive(true);

        float width = panel.rect.width;
        float currentYMin = panel.offsetMin.y;
        float currentYMax = panel.offsetMax.y;
        float startX = isLeftPanel ? -width : width;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime * slideSpeed;
            float newX = Mathf.Lerp(startX, 0f, t);

            panel.offsetMin = new Vector2(newX, currentYMin);
            panel.offsetMax = new Vector2(newX, currentYMax);
            yield return null;
        }

        panel.offsetMin = new Vector2(0f, currentYMin);
        panel.offsetMax = new Vector2(0f, currentYMax);

        if (panel == shopPanelRect) UpdateShopUI();
        if (panel == vipPanelRect)
        {
            VipAndAdsUIController vipCtrl = Object.FindAnyObjectByType<VipAndAdsUIController>();
            if (vipCtrl != null) vipCtrl.RefreshAllMonetizationUI();
        }
    }

    private IEnumerator ClosePanelRoutine(RectTransform panel, bool isLeftPanel)
    {
        float width = panel.rect.width;
        float currentYMin = panel.offsetMin.y;
        float currentYMax = panel.offsetMax.y;
        float endX = isLeftPanel ? -width : width;

        float t = 0f;
        while (t <= 1.25f)
        {
            t += Time.deltaTime * slideSpeed;
            float newX = Mathf.Lerp(0f, endX, t);

            panel.offsetMin = new Vector2(newX, currentYMin);
            panel.offsetMax = new Vector2(newX, currentYMax);
            yield return null;
        }

        panel.offsetMin = new Vector2(endX, currentYMin);
        panel.offsetMax = new Vector2(endX, currentYMax);
        panel.gameObject.SetActive(false);
    }

    // --- ОСТАЛЬНАЯ ТВОЯ СТАНДАРТНАЯ ЛОГИКА UI БЕЗ ИЗМЕНЕНИЙ ---

    public float GetCurrentTowerHeightMeters()
    {
        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        List<Floor> placed = new List<Floor>();

        foreach (Floor f in allFloors)
        {
            if (f != null && f.IsPlaced) placed.Add(f);
        }

        if (placed.Count == 0) return 0f;

        // Сортируем живые этажи снизу вверх
        placed.Sort((a, b) => a.transform.position.y.CompareTo(b.transform.position.y));

        // Группируем по горизонтальным ярусам (чтобы несколько колонн в одном ряду считались за один ярус 5м)
        List<float> tierYPositions = new List<float>();
        List<float> tierHeightsMeters = new List<float>();

        foreach (Floor f in placed)
        {
            bool foundTier = false;
            for (int i = 0; i < tierYPositions.Count; i++)
            {
                if (Mathf.Abs(tierYPositions[i] - f.transform.position.y) < 0.5f)
                {
                    if (f.HeightInMeters > tierHeightsMeters[i])
                    {
                        tierHeightsMeters[i] = f.HeightInMeters;
                    }
                    foundTier = true;
                    break;
                }
            }

            if (!foundTier)
            {
                tierYPositions.Add(f.transform.position.y);
                tierHeightsMeters.Add(f.HeightInMeters);
            }
        }

        float totalMeters = 0f;
        for (int i = 0; i < tierHeightsMeters.Count; i++)
        {
            totalMeters += tierHeightsMeters[i];
        }

        return totalMeters;
    }

    private void UpdateStatsPanel()
    {
        if (GameManager.Instance == null || towerBuilder == null) return;

        float currentHeight = GetCurrentTowerHeightMeters();
        GameManager.Instance.UpdateRecords(currentHeight, towerBuilder.ActiveFloorCount);

        if (currentFloorsText != null)
            currentFloorsText.text = $"Текущие этажи: {towerBuilder.ActiveFloorCount}";

        if (currentHeightText != null)
            currentHeightText.text = $"Текущая высота: {System.Math.Round(currentHeight, 1)}м";

        if (maxFloorsRecordText != null)
            maxFloorsRecordText.text = $"Макс. этажей: {GameManager.Instance.MaxFloorCount}";

        if (maxHeightRecordText != null)
            maxHeightRecordText.text = $"Макс. высота: {System.Math.Round(GameManager.Instance.MaxTowerHeight, 1)}м";
    }

    public void UpdateShopUI()
    {
        if (accountantCardObject != null && UpgradeManager.Instance != null)
        {
            accountantCardObject.SetActive(UpgradeManager.Instance.prestigeAccountantUnlocked);
        }

        if (seismicFoundationCardObject != null && towerBuilder != null)
        {
            seismicFoundationCardObject.SetActive(towerBuilder.prestigeSeismicFoundationUnlocked);
        }

        if (EmergencyServicesManager.Instance != null)
        {
            var ems = EmergencyServicesManager.Instance;
            if (emergencyTabOrSectionObject != null) emergencyTabOrSectionObject.SetActive(ems.prestigeDepotUnlocked);
            if (stationCardObject != null) stationCardObject.SetActive(ems.prestigeDepotUnlocked);
            if (fireServiceCardObject != null) fireServiceCardObject.SetActive(ems.prestigeFireServiceUnlocked);
            if (repairServiceCardObject != null) repairServiceCardObject.SetActive(ems.prestigeRepairServiceUnlocked);
            if (gasServiceCardObject != null) gasServiceCardObject.SetActive(ems.prestigeGasServiceUnlocked);
            if (policeServiceCardObject != null) policeServiceCardObject.SetActive(ems.prestigePoliceServiceUnlocked);
        }
        // 1. Стандартная стоимость нового этажа башни
        if (towerBuilder != null && cardPriceButtonText != null)
        {
            string formattedFloorCost = FormatNumber(towerBuilder.CurrentFloorCost, false);
            cardPriceButtonText.text = $"{formattedFloorCost} <sprite=1>";
        }
        // 1. Стоимость выравнивания башни
        if (towerBuilder != null && alignTowerPriceText != null)
        {
            if (towerBuilder.ActiveFloorCount <= 0)
            {
                alignTowerPriceText.text = "Нет этажей";
            }
            else
            {
                string formattedAlignCost = FormatNumber(towerBuilder.CurrentAlignCost, false);
                alignTowerPriceText.text = $"{formattedAlignCost} <sprite=1>";
            }
        }
        if (towerBuilder != null)
        {
            int fdLvl = towerBuilder.SeismicFoundationLevel;
            int maxFdLvl = TowerBuilder.MAX_SEISMIC_FOUNDATION_LEVEL;

            if (seismicFoundationLevelText != null)
            {
                if (!towerBuilder.prestigeSeismicFoundationUnlocked)
                    seismicFoundationLevelText.text = "Заблокировано";
                else if (fdLvl == 0)
                    seismicFoundationLevelText.text = "Не установлен";
                else if (fdLvl >= maxFdLvl)
                    seismicFoundationLevelText.text = "МАКС (5 ур.)";
                else
                    seismicFoundationLevelText.text = $"{fdLvl} ур. (-{fdLvl * 19}%)";
            }

            if (seismicFoundationPriceText != null)
            {
                if (!towerBuilder.prestigeSeismicFoundationUnlocked)
                    seismicFoundationPriceText.text = "Требуется Престиж";
                else if (fdLvl >= maxFdLvl)
                    seismicFoundationPriceText.text = "МАКС";
                else
                    seismicFoundationPriceText.text = $"{FormatNumber(towerBuilder.CurrentSeismicFoundationCost, false)} <sprite=1>";
            }
        }

        // 2. Динамическое обновление ценников и УРОВНЕЙ Служб Спасения
        if (EmergencyServicesManager.Instance != null)
        {
            bool isStation = EmergencyServicesManager.Instance.IsStationPurchased;
            int maxLvl = EmergencyServicesManager.MAX_SPECIAL_SERVICE_LEVEL;
            // Карточка самого Здания Депо
            if (stationPriceText != null)
            {
                if (EmergencyServicesManager.Instance.IsStationPurchased)
                    stationPriceText.text = "Возведено";
                else
                    stationPriceText.text = $"{FormatNumber(50000, false)} <sprite=1>";
            }

            // --- КАРТОЧКА ПОЖАРНЫХ (МЧС) ---
            int fireLvl = EmergencyServicesManager.Instance.FireDeptLevel;
            if (fireLevelText != null)
            {
                fireLevelText.text = fireLvl == 0 ? "Не наняты" : $"{fireLvl} ур.";
            }

            if (fireUpgradePriceText != null)
            {
                if (!isStation)
                    fireUpgradePriceText.text = "Требуется Депо";
                else
                    fireUpgradePriceText.text = $"{FormatNumber(EmergencyServicesManager.Instance.CurrentFireUpgradeCost, false)} <sprite=1>";
            }

            // --- КАРТОЧКА РЕМОНТНИКОВ (ЖКХ) ---
            int repairLvl = EmergencyServicesManager.Instance.RepairDeptLevel;
            if (repairLevelText != null)
            {
                repairLevelText.text = repairLvl == 0 ? "Не наняты" : $"{repairLvl} ур.";
            }

            if (repairUpgradePriceText != null)
            {
                if (!isStation)
                    repairUpgradePriceText.text = "Требуется Депо";
                else
                    repairUpgradePriceText.text = $"{FormatNumber(EmergencyServicesManager.Instance.CurrentRepairUpgradeCost, false)} <sprite=1>";
            }
            // --- ГАЗОВАЯ СЛУЖБА ---
            int gasLvl = EmergencyServicesManager.Instance.GasDeptLevel;
            if (gasLevelText != null)
                gasLevelText.text = gasLvl == 0 ? "Не нанята" : (gasLvl >= maxLvl ? "МАКС (5 ур.)" : $"{gasLvl} ур.");

            if (gasUpgradePriceText != null)
            {
                if (!isStation) gasUpgradePriceText.text = "Требуется Депо";
                else if (gasLvl >= maxLvl) gasUpgradePriceText.text = "МАКС";
                else gasUpgradePriceText.text = $"{FormatNumber(EmergencyServicesManager.Instance.CurrentGasUpgradeCost, false)} <sprite=1>";
            }

            // --- ПОЛИЦИЯ ---
            int policeLvl = EmergencyServicesManager.Instance.PoliceDeptLevel;
            if (policeLevelText != null)
                policeLevelText.text = policeLvl == 0 ? "Не нанята" : (policeLvl >= maxLvl ? "МАКС (5 ур.)" : $"{policeLvl} ур.");

            if (policeUpgradePriceText != null)
            {
                if (!isStation) policeUpgradePriceText.text = "Требуется Депо";
                else if (policeLvl >= maxLvl) policeUpgradePriceText.text = "МАКС";
                else policeUpgradePriceText.text = $"{FormatNumber(EmergencyServicesManager.Instance.CurrentPoliceUpgradeCost, false)} <sprite=1>";
            }
        }
    }
}
