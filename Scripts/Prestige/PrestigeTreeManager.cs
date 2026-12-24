using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;

public class PrestigeTreeManager : MonoBehaviour
{
    public static PrestigeTreeManager Instance { get; private set; }

    [Header("Тестовые ОП (начислятся, если запустить сцену Prestige напрямую без GameScene)")]
    [SerializeField] private double fallbackTestPoints = 100;
    [SerializeField] private TextMeshProUGUI prestigePointsText;

    [Header("Кнопка возврата в GameScene")]
    [SerializeField] private Button returnToGameButton;

    [Header("Нижняя выезжающая панель описания")]
    [SerializeField] private RectTransform infoPanelRect;
    [SerializeField] private float slideSpeed = 8f;

    [Header("Тексты и кнопка внутри нижней панели")]
    [SerializeField] private TextMeshProUGUI titleText;
    [SerializeField] private TextMeshProUGUI descriptionText;
    [SerializeField] private ScrollRect descriptionScrollRect;
    [SerializeField] private TextMeshProUGUI priceButtonText;
    [SerializeField] private Button researchButton;

    private PrestigeNode selectedNode;
    private PrestigeNode[] allNodes;
    private Coroutine panelSlideCoroutine;
    private bool isPanelOpen = false;
    private float panelHeight;
    private double localTestPoints;

    private double CurrentAvailablePoints => MetaProgressionManager.Instance != null
        ? MetaProgressionManager.Instance.PrestigePoints
        : localTestPoints;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        localTestPoints = fallbackTestPoints;
        allNodes = Object.FindObjectsByType<PrestigeNode>(FindObjectsSortMode.None);

        // Загружаем сохранённые уровни для каждой кнопки дерева
        if (MetaProgressionManager.Instance != null)
        {
            foreach (PrestigeNode node in allNodes)
            {
                if (node != null && !string.IsNullOrEmpty(node.upgradeId))
                {
                    int savedLvl = MetaProgressionManager.Instance.GetUpgradeLevel(node.upgradeId);
                    node.SetLevel(savedLvl);
                }
            }
        }

        RefreshAllNodes();
        UpdatePointsUI();

        if (infoPanelRect != null)
        {
            panelHeight = infoPanelRect.rect.height > 0 ? infoPanelRect.rect.height : 350f;
            infoPanelRect.anchoredPosition = new Vector2(infoPanelRect.anchoredPosition.x, -panelHeight);
            infoPanelRect.gameObject.SetActive(false);
        }

        if (researchButton != null)
        {
            researchButton.onClick.AddListener(OnResearchButtonClick);
        }

        if (returnToGameButton != null)
        {
            returnToGameButton.onClick.AddListener(OnReturnToGameClicked);
        }
    }

    private void Update()
    {
        if (isPanelOpen && infoPanelRect != null)
        {
            HandleClickOutsidePanel();
        }
    }

    private void HandleClickOutsidePanel()
    {
        var pointer = UnityEngine.InputSystem.Pointer.current;
        if (pointer == null || !pointer.press.wasPressedThisFrame) return;

        Vector2 screenPos = pointer.position.ReadValue();

        if (RectTransformUtility.RectangleContainsScreenPoint(infoPanelRect, screenPos, null))
            return;

        if (EventSystem.current != null)
        {
            PointerEventData eventData = new PointerEventData(EventSystem.current) { position = screenPos };
            List<RaycastResult> results = new List<RaycastResult>();
            EventSystem.current.RaycastAll(eventData, results);

            foreach (var res in results)
            {
                if (res.gameObject.GetComponentInParent<PrestigeNode>() != null)
                    return;
            }
        }

        CloseInfoPanel();
    }

    public void SelectNode(PrestigeNode node)
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
        if (node == null) return;

        selectedNode = node;
        UpdateInfoPanelUI();

        if (descriptionScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            descriptionScrollRect.verticalNormalizedPosition = 1f;
        }

        if (!isPanelOpen && infoPanelRect != null)
        {
            if (panelSlideCoroutine != null) StopCoroutine(panelSlideCoroutine);
            panelSlideCoroutine = StartCoroutine(SlidePanelRoutine(true));
        }
    }

    public void CloseInfoPanel()
    {
        if (!isPanelOpen || infoPanelRect == null) return;

        selectedNode = null;
        if (panelSlideCoroutine != null) StopCoroutine(panelSlideCoroutine);
        panelSlideCoroutine = StartCoroutine(SlidePanelRoutine(false));
    }

    private void OnResearchButtonClick()
    {
        if (selectedNode == null) return;
        if (!selectedNode.IsUnlocked() || selectedNode.IsMaxed) return;

        double cost = selectedNode.CurrentCost;
        bool spent = false;

        if (MetaProgressionManager.Instance != null)
        {
            spent = MetaProgressionManager.Instance.TrySpendPrestigePoints(cost);
        }
        else if (localTestPoints >= cost)
        {
            localTestPoints -= cost;
            spent = true;
        }

        if (spent)
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayPurchase();
            selectedNode.IncrementLevel();

            if (MetaProgressionManager.Instance != null && !string.IsNullOrEmpty(selectedNode.upgradeId))
            {
                MetaProgressionManager.Instance.SetUpgradeLevel(selectedNode.upgradeId, selectedNode.CurrentLevel);
            }

            RefreshAllNodes();
            UpdatePointsUI();
            UpdateInfoPanelUI();
        }
    }

    private void OnReturnToGameClicked()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();

        if (MetaProgressionManager.Instance != null)
        {
            MetaProgressionManager.Instance.ReturnToGameScene();
        }
        else
        {
            UnityEngine.SceneManagement.SceneManager.LoadScene("GameScene");
        }
    }

    private void UpdateInfoPanelUI()
    {
        if (selectedNode == null) return;

        if (titleText != null)
            titleText.text = $"{selectedNode.upgradeName}\n[{selectedNode.GetStatusString()}]";

        if (descriptionText != null)
            descriptionText.text = selectedNode.description;

        bool unlocked = selectedNode.IsUnlocked();
        bool maxed = selectedNode.IsMaxed;
        double cost = selectedNode.CurrentCost;

        if (priceButtonText != null)
        {
            if (maxed) priceButtonText.text = "Исследовано";
            else if (!unlocked) priceButtonText.text = "Заблокировано";
            else priceButtonText.text = $"<color=#F0442E>Купить за</color> {UIManager.FormatNumber(cost, false)} <sprite name=\"VladoniaCoin Blueberry_0\">";
        }

        if (researchButton != null)
        {
            researchButton.interactable = unlocked && !maxed && (CurrentAvailablePoints >= cost);
        }
    }

    public void RefreshAllNodes()
    {
        if (allNodes == null) return;
        foreach (PrestigeNode node in allNodes)
        {
            if (node != null) node.RefreshNodeVisuals();
        }
    }

    private void UpdatePointsUI()
    {
        if (prestigePointsText != null)
        {
            prestigePointsText.text = $"{UIManager.FormatNumber(CurrentAvailablePoints, false)} <sprite name=\"VladoniaCoin Blueberry_0\">";
        }
    }

    private IEnumerator SlidePanelRoutine(bool open)
    {
        isPanelOpen = open;
        if (open) infoPanelRect.gameObject.SetActive(true);

        float startY = infoPanelRect.anchoredPosition.y;
        float targetY = open ? 0f : -panelHeight;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime * slideSpeed;
            float smoothT = Mathf.SmoothStep(0f, 1f, t);
            float newY = Mathf.Lerp(startY, targetY, smoothT);
            infoPanelRect.anchoredPosition = new Vector2(infoPanelRect.anchoredPosition.x, newY);
            yield return null;
        }

        infoPanelRect.anchoredPosition = new Vector2(infoPanelRect.anchoredPosition.x, targetY);
        if (!open) infoPanelRect.gameObject.SetActive(false);
    }
}
