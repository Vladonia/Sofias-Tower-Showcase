using UnityEngine;
using UnityEngine.SceneManagement;

public class MainMenuController : MonoBehaviour
{
    [Header("Опциональное уведомление для кнопки Выход в браузере (WebGL)")]
    [SerializeField] private GameObject webglQuitNoticePanel;

    private void Start()
    {
        if (webglQuitNoticePanel != null) webglQuitNoticePanel.SetActive(false);
    }

    // 1. Кнопка "ИГРАТЬ"
    public void OnPlayButtonClicked()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
        if (SceneTransitionManager.Instance != null)
            SceneTransitionManager.Instance.LoadSceneWithTransition("GameScene", SceneTransitionManager.TransitionStyle.ConstructionBlocks);
        else
            SceneManager.LoadScene("GameScene");
    }

    // 2. Кнопка "НАСТРОЙКИ"
    public void OnSettingsButtonClicked()
    {
        if (UIManager.Instance != null)
        {
            UIManager.Instance.ToggleSettingsPanel();
        }
    }

    // 3. Кнопка "ВЫХОД"
    public void OnQuitButtonClicked()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();

#if UNITY_WEBGL && !UNITY_EDITOR
        if (webglQuitNoticePanel != null) webglQuitNoticePanel.SetActive(true);
#else
        Application.Quit();
#endif
    }
}