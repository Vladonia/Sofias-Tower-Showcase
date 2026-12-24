using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class RepairManager : MonoBehaviour
{
    [Header("UI Элементы Панели")]
    [SerializeField] private GameObject repairPanel;
    [SerializeField] private RectTransform repairPanelRect; 
    [SerializeField] private TextMeshProUGUI floorNameText;
    [SerializeField] private Slider hpSlider;
    [SerializeField] private TextMeshProUGUI sliderText;
    [SerializeField] private TextMeshProUGUI repairButtonText;
    [SerializeField] private GameObject antiAirButtonObject;
    [SerializeField] private GameObject weldButtonObject;

    [Header("Настройки экономики ремонта")]
    [SerializeField] private float goldPerSingleHit = 1f;
    [SerializeField] private float healthPerClick = 1f;
    [Header("Настройки Апгрейда Этажа")]
    [SerializeField] private TextMeshProUGUI upgradeButtonText;
    [Tooltip("Базово 5, в престиже можно поднять до 6, 7... максимум 10")]
    [Header("Настройки Балконов ПВО (Престиж)")]
    [SerializeField] private TextMeshProUGUI antiAirButtonText;
    [SerializeField] private double baseAntiAirCostPerFloor = 5000000; // 5 млн * номер этажа
    public bool prestigeAntiAirUnlocked = false;
    [Header("Настройки Скрепления Этажей (Престиж)")]
    [SerializeField] private TextMeshProUGUI weldButtonText;
    private bool isConfirmingAntiAirDismantle = false;
    public int prestigeMaxFloorLevelCap = 5;

    private Floor selectedFloor;
    private string selectedFloorBaseName = "Отсек башни";

    // ПУБЛИЧНОЕ СВОЙСТВО: Позволяет этажам проверять, открыты ли они сейчас в меню
    public Floor SelectedFloor => selectedFloor;

    private void Update()
    {
        HandleManualRaycastClick();

        if (repairPanel != null && repairPanel.activeSelf && selectedFloor != null)
        {
            UpdateHPVisuals();
            HandleClickOutsideFix();
        }
    }

    private void HandleManualRaycastClick()
    {
        TowerBuilder builder = Object.FindAnyObjectByType<TowerBuilder>();
        if (builder != null && builder.HasFloorInCrane) return;

        if (TowerWeldManager.Instance != null && TowerWeldManager.Instance.IsWeldingModeActive) return;

        var pointer = UnityEngine.InputSystem.Pointer.current;
        if (pointer == null) return;

        if (pointer.press.wasPressedThisFrame)
        {
            if (UnityEngine.EventSystems.EventSystem.current != null &&
                UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
                return;

            Vector2 mouseWorldPos = Camera.main.ScreenToWorldPoint(pointer.position.ReadValue());
            RaycastHit2D hit = Physics2D.Raycast(mouseWorldPos, Vector2.zero);

            if (hit.collider != null)
            {
                Floor floorScript = hit.collider.GetComponent<Floor>();
                if (floorScript != null && floorScript.IsPlaced)
                {
                    SelectFloorToRepair(floorScript);
                }
            }
        }
    }

    public void SelectFloorToRepair(Floor floor)
    {
        selectedFloor = floor;
        isConfirmingAntiAirDismantle = false;

        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.FocusOnFloor(selectedFloor.transform.position.y);
        }

        if (repairPanel != null)
        {
            repairPanel.SetActive(true);

            // Фикс бага: берем честное динамическое имя этажа вместо хардкода
            string dynamicFloorName = selectedFloor.FloorName;
            int floorNumber = selectedFloor.GetFloorNumber();
            floorNameText.text = $"{dynamicFloorName}\n({floorNumber} эт.)";

            if (hpSlider != null)
            {
                hpSlider.maxValue = selectedFloor.MaxHealth;
            }
            UpdateHPVisuals();
        }
    }

    private void UpdateHPVisuals()
    {
        if (antiAirButtonObject != null)
        {
            antiAirButtonObject.SetActive(prestigeAntiAirUnlocked);
        }

        if (weldButtonObject != null)
        {
            bool weldUnlocked = TowerWeldManager.Instance != null && TowerWeldManager.Instance.prestigeWeldingUnlocked;
            weldButtonObject.SetActive(weldUnlocked);
        }
        if (selectedFloor == null) return;

        if (hpSlider != null)
        {
            hpSlider.maxValue = selectedFloor.MaxHealth;
            hpSlider.value = selectedFloor.CurrentHealth;
        }
        if (sliderText != null)
        {
            sliderText.text = $"{Mathf.CeilToInt(selectedFloor.CurrentHealth)} / {selectedFloor.MaxHealth}";
        }

        if (repairButtonText != null)
        {
            float missingHealth = selectedFloor.MaxHealth - selectedFloor.CurrentHealth;
            if (missingHealth <= 0f)
            {
                repairButtonText.text = "Полностью цел";
            }
            else
            {
                float actualHeal = Mathf.Min(healthPerClick, missingHealth);
                double actualCost = actualHeal * goldPerSingleHit;
                repairButtonText.text = $"Ремонт (+{Mathf.CeilToInt(actualHeal)} ХП) {UIManager.FormatNumber(actualCost, false)} <sprite=1>";
            }
        }

        if (upgradeButtonText != null)
        {
            int curLvl = selectedFloor.FloorLevel;
            int maxCap = Mathf.Min(prestigeMaxFloorLevelCap, 10);

            if (curLvl >= maxCap)
            {
                upgradeButtonText.text = maxCap >= 10 ? $"МАКС ({curLvl} ур.)" : $"Лимит ({curLvl} ур.)";
            }
            else if (selectedFloor.IsBurning || selectedFloor.IsGasLeaking)
            {
                upgradeButtonText.text = "Устраните угрозу!";
            }
            else
            {
                string formattedCost = UIManager.FormatNumber(selectedFloor.CurrentUpgradeCost, false);
                upgradeButtonText.text = $"Ур. {curLvl} <sprite name=\"ArrowRight_0\" tint=1> {curLvl + 1}\n{formattedCost} <sprite=1>";
            }
        }

        // Обновление кнопки установки / демонтажа балконов ПВО с учётом яруса колонн
        if (antiAirButtonText != null)
        {
            if (!prestigeAntiAirUnlocked)
            {
                antiAirButtonText.text = "Требуется Престиж";
            }
            else if (selectedFloor.IsTierAntiAirInstalled())
            {
                if (isConfirmingAntiAirDismantle)
                {
                    double refundAmount = selectedFloor.GetTierPaidAntiAirCost() * 0.75;
                    antiAirButtonText.text = $"ПОДТВЕРДИТЬ ДЕМОНТАЖ?\n(+{UIManager.FormatNumber(refundAmount, false)} <sprite=1>)";
                }
                else
                {
                    antiAirButtonText.text = "ПВО УСТАНОВЛЕНО. ДЕМОНТИРОВАТЬ?";
                }
            }
            else if (!selectedFloor.CanInstallAntiAir())
            {
                antiAirButtonText.text = "Рядом уже есть ПВО";
            }
            else
            {
                double currentAntiAirCost = baseAntiAirCostPerFloor * selectedFloor.GetTierNumber();
                string formattedCost = UIManager.FormatNumber(currentAntiAirCost, false);
                antiAirButtonText.text = $"Балконы ПВО\n{formattedCost} <sprite=1>";
            }
        }
        if (weldButtonText != null)
        {
            bool unlocked = TowerWeldManager.Instance != null && TowerWeldManager.Instance.prestigeWeldingUnlocked;
            if (!unlocked)
            {
                weldButtonText.text = "Требуется Престиж";
            }
            else if (selectedFloor.IsBurning || selectedFloor.IsGasLeaking)
            {
                weldButtonText.text = "Устраните угрозу!";
            }
            else
            {
                weldButtonText.text = "Скрепить этажи";
            }
        }
    }
    public void ExecuteAntiAirPurchase()
    {
        if (selectedFloor == null || GameManager.Instance == null) return;

        // Если ПВО уже стоит на этом ярусе — работаем по сценарию демонтажа с подтверждением
        if (selectedFloor.IsTierAntiAirInstalled())
        {
            if (!isConfirmingAntiAirDismantle)
            {
                if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
                isConfirmingAntiAirDismantle = true;
                UpdateHPVisuals();
                return;
            }

            if (SoundManager.Instance != null) SoundManager.Instance.PlayCoin();
            double refundAmount = selectedFloor.GetTierPaidAntiAirCost() * 0.75;
            selectedFloor.RemoveAntiAirBalconies();
            GameManager.Instance.AddGold(refundAmount);
            isConfirmingAntiAirDismantle = false;
            UpdateHPVisuals();
            return;
        }

        // Обычная покупка ПВО на ярус (звук покупки сыграет внутри TrySpendGold)
        if (!prestigeAntiAirUnlocked || !selectedFloor.CanInstallAntiAir()) return;

        double currentAntiAirCost = baseAntiAirCostPerFloor * selectedFloor.GetTierNumber();
        if (GameManager.Instance.TrySpendGold(currentAntiAirCost))
        {
            selectedFloor.InstallAntiAirBalconies(currentAntiAirCost);
            isConfirmingAntiAirDismantle = false;
            UpdateHPVisuals();
        }
    }

    public void ExecuteFloorUpgrade()
    {
        if (selectedFloor == null || GameManager.Instance == null) return;

        int maxCap = Mathf.Min(prestigeMaxFloorLevelCap, 10);
        if (!selectedFloor.CanUpgrade(maxCap)) return;

        double cost = selectedFloor.CurrentUpgradeCost;
        if (GameManager.Instance.TrySpendGold(cost))
        {
            selectedFloor.UpgradeFloorLevel();
            UpdateHPVisuals();
        }
    }

    private void HandleClickOutsideFix()
    {
        var pointer = UnityEngine.InputSystem.Pointer.current;
        if (pointer == null || repairPanelRect == null) return;

        if (pointer.press.wasPressedThisFrame)
        {
            Vector2 screenPos = pointer.position.ReadValue();

            // 1. Если кликнули внутри самой менюшки этажа — оставляем её открытой
            if (RectTransformUtility.RectangleContainsScreenPoint(repairPanelRect, screenPos, null))
            {
                return;
            }

            // 2. Если кликнули по любой другой кнопке или панели UI (Магазин, Фарм, Настройки и т.д.) — сразу закрываем меню этажа!
            if (UnityEngine.EventSystems.EventSystem.current != null &&
                (UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject() ||
                 UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject(0)))
            {
                CloseRepairPanel();
                return;
            }

            // 3. Если клик пришёлся в мир — проверяем, не нажал ли игрок на другой установленный этаж
            Vector2 mouseWorldPos = Camera.main.ScreenToWorldPoint(screenPos);
            RaycastHit2D hit = Physics2D.Raycast(mouseWorldPos, Vector2.zero);

            if (hit.collider != null)
            {
                Floor floorScript = hit.collider.GetComponentInParent<Floor>();
                if (floorScript != null && floorScript.IsPlaced)
                {
                    return; // SelectFloorToRepair сам переключит панель на новый этаж
                }
            }

            // 4. Кликнули в пустое небо — закрываем меню
            CloseRepairPanel();
        }
    }

    public void ExecuteSingleRepairTick()
    {
        if (selectedFloor == null || GameManager.Instance == null) return;

        float missingHealth = selectedFloor.MaxHealth - selectedFloor.CurrentHealth;
        if (missingHealth <= 0f) return;

        float actualHeal = Mathf.Min(healthPerClick, missingHealth);
        double actualCost = actualHeal * goldPerSingleHit;

        if (GameManager.Instance.TrySpendGold(actualCost, false))
        {
            selectedFloor.RepairFloor(actualHeal, true);
            UpdateHPVisuals();
        }
    }

    public void SetHealthPerClick(float newHealAmount)
    {
        healthPerClick = newHealAmount;
        if (repairPanel != null && repairPanel.activeSelf && selectedFloor != null)
        {
            UpdateHPVisuals();
        }
    }
    public void ExecuteStartFloorWelding()
    {
        if (selectedFloor == null || TowerWeldManager.Instance == null) return;
        if (!TowerWeldManager.Instance.prestigeWeldingUnlocked) return;

        Floor floorToWeld = selectedFloor;
        CloseRepairPanel();
        TowerWeldManager.Instance.StartWeldingFromFloor(floorToWeld);
    }

    public void CloseRepairPanel()
    {
        isConfirmingAntiAirDismantle = false;
        if (repairPanel != null)
        {
            repairPanel.SetActive(false);
        }
        selectedFloor = null;
    }
}
