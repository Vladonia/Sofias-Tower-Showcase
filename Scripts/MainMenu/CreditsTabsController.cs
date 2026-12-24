using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class CreditsTabsController : MonoBehaviour
{
    [Header("Контейнеры вкладок")]
    [SerializeField] private GameObject authorsPageObject;   // Вкладка 1: "Авторы"
    [SerializeField] private GameObject sofiaMemoryPageObject; // Вкладка 2: "Памяти Софии"
    [Header("Скроллы вкладок (для автосброса наверх при переключении)")]
    [SerializeField] private ScrollRect authorsScrollRect;
    [SerializeField] private ScrollRect sofiaScrollRect;

    [Header("Кнопки переключения вкладок")]
    [SerializeField] private Button authorsTabButton;
    [SerializeField] private Button sofiaTabButton;
    [SerializeField] private Image authorsTabButtonImage;
    [SerializeField] private Image sofiaTabButtonImage;
    [SerializeField] private TextMeshProUGUI authorsTabButtonText;
    [SerializeField] private TextMeshProUGUI sofiaTabButtonText;

    [Header("Цвета темы для вкладок")]
    [SerializeField] private Color accentOrangeColor = new Color(0.941f, 0.267f, 0.180f, 1f); // #F0442E
    [SerializeField] private Color lightBgColor = new Color(0.961f, 0.941f, 0.863f, 1f);      // #F5F0DC
    [SerializeField] private Color darkBgColor = new Color(0.090f, 0.090f, 0.090f, 1f);       // #171717

    private bool isSofiaTabActive = false;

    private void Start()
    {
        if (authorsTabButton != null)
            authorsTabButton.onClick.AddListener(ShowAuthorsTab);

        if (sofiaTabButton != null)
            sofiaTabButton.onClick.AddListener(ShowSofiaTab);

        ShowAuthorsTab();
    }

    private void OnEnable()
    {
        // При каждом открытии панели титров начинаем со вкладки "Авторы"
        isSofiaTabActive = false;
        RefreshTabsVisual();
    }

    private void Update()
    {
        // Если игрок сменил тему при открытых титрах — актуализируем цвета кнопок
        RefreshTabsVisual();
    }

    public void ShowAuthorsTab()
    {
        if (authorsScrollRect != null) authorsScrollRect.verticalNormalizedPosition = 1f;
        if (Time.timeSinceLevelLoad > 0.1f && SoundManager.Instance != null)
            SoundManager.Instance.PlayUIClick();

        isSofiaTabActive = false;
        RefreshTabsVisual();
    }

    public void ShowSofiaTab()
    {
        if (sofiaScrollRect != null) sofiaScrollRect.verticalNormalizedPosition = 1f;
        if (Time.timeSinceLevelLoad > 0.1f && SoundManager.Instance != null)
            SoundManager.Instance.PlayUIClick();

        isSofiaTabActive = true;
        RefreshTabsVisual();
    }

    private void RefreshTabsVisual()
    {
        if (authorsPageObject != null && authorsPageObject.activeSelf == isSofiaTabActive)
            authorsPageObject.SetActive(!isSofiaTabActive);

        if (sofiaMemoryPageObject != null && sofiaMemoryPageObject.activeSelf != isSofiaTabActive)
            sofiaMemoryPageObject.SetActive(isSofiaTabActive);

        bool isDark = UIManager.Instance != null ? UIManager.Instance.IsDarkTheme : (PlayerPrefs.GetInt("Game_IsDarkTheme", 0) == 1);
        Color inactiveBg = isDark ? darkBgColor : lightBgColor;

        // Активная вкладка выделяется оранжевой заливкой #F0442E с контрастным текстом, неактивная — цветом фона темы с оранжевым текстом
        if (authorsTabButtonImage != null)
            authorsTabButtonImage.color = !isSofiaTabActive ? accentOrangeColor : inactiveBg;
        if (authorsTabButtonText != null)
            authorsTabButtonText.color = !isSofiaTabActive ? inactiveBg : accentOrangeColor;

        if (sofiaTabButtonImage != null)
            sofiaTabButtonImage.color = isSofiaTabActive ? accentOrangeColor : inactiveBg;
        if (sofiaTabButtonText != null)
            sofiaTabButtonText.color = isSofiaTabActive ? inactiveBg : accentOrangeColor;
    }
}