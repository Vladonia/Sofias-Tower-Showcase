using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class QuestCardUI : MonoBehaviour
{
    [Header("Элементы карточки задания")]
    [SerializeField] private TextMeshProUGUI titleText;           // Условие ("Достичь высоты 100м")
    [SerializeField] private GameObject progressBarRoot;          // Корневой объект прогресс-бара (выключается при выполнении)
    [SerializeField] private Slider progressSlider;               // Сама шкала прогресса
    [SerializeField] private TextMeshProUGUI progressValueText;   // Текст внутри шкалы ("45 / 100")
    [SerializeField] private TextMeshProUGUI completedStatusText; // Текст при выполнении ("ВЫПОЛНЕНО!")

    [Header("Настройка Светлой и Тёмной темы карточки")]
    [SerializeField] private List<UIManager.ThemeUIElement> cardThemeImages;
    [SerializeField] private List<UIManager.ThemeTextElement> cardThemeTexts;

    private void Awake()
    {
        bool currentDarkTheme = UIManager.Instance != null
            ? UIManager.Instance.IsDarkTheme
            : (PlayerPrefs.GetInt("Game_IsDarkTheme", 0) == 1);
        ApplyTheme(currentDarkTheme);
    }

    public void ApplyTheme(bool isDarkTheme)
    {
        if (cardThemeImages != null)
        {
            foreach (var element in cardThemeImages)
            {
                if (element.uiImage == null) continue;
                Sprite targetSprite = isDarkTheme ? element.darkSprite : element.lightSprite;
                if (targetSprite != null) element.uiImage.sprite = targetSprite;
            }
        }

        if (cardThemeTexts != null)
        {
            foreach (var textElement in cardThemeTexts)
            {
                if (textElement.textMeshComponent == null) continue;
                Color targetColor = isDarkTheme ? textElement.darkColor : textElement.lightColor;
                textElement.textMeshComponent.color = targetColor;
            }
        }
    }

    public void UpdateCardVisual(QuestStageData stage, bool isCompleted, double currentValue)
    {
        if (stage == null) return;

        if (titleText != null)
        {
            titleText.text = stage.titleAndCondition;
        }

        if (isCompleted)
        {
            if (progressBarRoot != null && progressBarRoot.activeSelf)
                progressBarRoot.SetActive(false);

            if (completedStatusText != null)
            {
                if (!completedStatusText.gameObject.activeSelf)
                    completedStatusText.gameObject.SetActive(true);

                completedStatusText.text = "ВЫПОЛНЕНО!";
            }
        }
        else
        {
            if (completedStatusText != null && completedStatusText.gameObject.activeSelf)
                completedStatusText.gameObject.SetActive(false);

            if (progressBarRoot != null && !progressBarRoot.activeSelf)
                progressBarRoot.SetActive(true);

            double clampedCurrent = System.Math.Min(currentValue, stage.targetValue);

            if (progressSlider != null)
            {
                progressSlider.maxValue = (float)stage.targetValue;
                progressSlider.value = (float)clampedCurrent;
            }

            if (progressValueText != null)
            {
                string curStr = UIManager.FormatNumber(clampedCurrent, false);
                string targetStr = UIManager.FormatNumber(stage.targetValue, false);
                progressValueText.text = $"{curStr} / {targetStr}";
            }
        }
    }
}
