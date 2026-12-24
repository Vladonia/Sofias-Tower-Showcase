using UnityEngine;
using UnityEngine.UI;

public class PanelTogglePattern : MonoBehaviour
{
    [Header("Назначить панель в Инспекторе этого ОБЪЕКТА")]
    [SerializeField] private GameObject targetPanel;
    [SerializeField] private RectTransform IconShowHide;

    public void TogglePanel()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();

        if (targetPanel != null)
        {
            if (!targetPanel.activeSelf)
            {
                targetPanel.SetActive(true);
                if (IconShowHide != null) IconShowHide.Rotate(0, 0, 180);
            }
            else
            {
                targetPanel.SetActive(false);
                if (IconShowHide != null) IconShowHide.Rotate(0, 0, -180);
            }
        }
    }
}
