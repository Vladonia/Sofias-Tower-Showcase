using UnityEngine;
using UnityEngine.UI;

public class PrestigeBranchLine : MonoBehaviour
{
    [Header("Отрезки этой ломаной линии")]
    [SerializeField] private Image[] lineSegments;

    [Header("Цвета состояния")]
    [SerializeField] private Color lockedLightThemeColor = Color.black;
    [SerializeField] private Color lockedDarkThemeColor = new Color(0.25f, 0.25f, 0.25f, 1f);
    [SerializeField] private Color unlockedAccentColor = new Color(0.941f, 0.267f, 0.180f, 1f); // #F0442E

    private bool isUnlocked = false;
    private bool isDarkTheme = false;

    private void Awake()
    {
        // Если отрезки не закинуты вручную — подхватываем все дочерние Image автоматически
        if (lineSegments == null || lineSegments.Length == 0)
        {
            lineSegments = GetComponentsInChildren<Image>(true);
        }
        RefreshLineColor();
    }

    // Вызывается менеджером Престижа, когда предыдущий перк(и) куплен
    public void SetUnlocked(bool unlocked)
    {
        isUnlocked = unlocked;
        if (isUnlocked)
        {
            // Поднимаем активную линию в конец списка, чтобы #F0442E отрисовывался поверх закрытых чёрных линий
            transform.SetAsLastSibling();
        }
        RefreshLineColor();
    }

    // Вызывается при смене темы в настройках
    public void SetTheme(bool darkTheme)
    {
        isDarkTheme = darkTheme;
        RefreshLineColor();
    }

    private void RefreshLineColor()
    {
        if (lineSegments == null) return;

        Color targetColor = isUnlocked
            ? unlockedAccentColor
            : (isDarkTheme ? lockedDarkThemeColor : lockedLightThemeColor);

        foreach (Image seg in lineSegments)
        {
            if (seg != null)
            {
                seg.color = targetColor;
            }
        }
    }
}