using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class VipAndAdsUIController : MonoBehaviour
{
    [Header("1. Кнопка x2 буста (в Магазине, время стакается!)")]
    [SerializeField] private Button doubleIncomeAdButton;
    [SerializeField] private TextMeshProUGUI doubleIncomeButtonText;

    [Header("2. Карточка Моментальных коинов (в Магазине)")]
    [SerializeField] private Button instantCoinsAdButton;
    [SerializeField] private TextMeshProUGUI instantCoinsRewardText;

    [Header("3. Единая панель VIP-сезона (Шкала 200 роликов / 12 дней)")]
    [SerializeField] private Slider seasonProgressSlider;
    [SerializeField] private TextMeshProUGUI seasonProgressText;
    [SerializeField] private TextMeshProUGUI seasonTimerText;
    [SerializeField] private TextMeshProUGUI dailyCapText;
    [SerializeField] private TextMeshProUGUI currentBonusesText;
    [SerializeField] private TextMeshProUGUI nextCheckpointText;
    [SerializeField] private Button watchVipAdButton;
    [SerializeField] private TextMeshProUGUI watchVipAdButtonText;

    private void Start()
    {
        if (doubleIncomeAdButton != null)
            doubleIncomeAdButton.onClick.AddListener(OnWatchDoubleIncomeClicked);

        if (instantCoinsAdButton != null)
            instantCoinsAdButton.onClick.AddListener(OnWatchInstantCoinsClicked);

        if (watchVipAdButton != null)
            watchVipAdButton.onClick.AddListener(OnWatchVipSeasonClicked);

        if (MonetizationManager.Instance != null)
        {
            MonetizationManager.Instance.OnMonetizationStateChanged += RefreshAllMonetizationUI;
        }

        RefreshAllMonetizationUI();
    }

    private void OnDestroy()
    {
        if (MonetizationManager.Instance != null)
        {
            MonetizationManager.Instance.OnMonetizationStateChanged -= RefreshAllMonetizationUI;
        }
    }

    private void Update()
    {
        UpdateDoubleIncomeButtonTimer();
        UpdateInstantCoinsCard();
        UpdateSeasonTimerAndButtonState();
    }

    private void OnWatchDoubleIncomeClicked()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
        if (MonetizationManager.Instance != null)
        {
            MonetizationManager.Instance.RequestRewardedAd(MonetizationManager.RewardType.DoubleIncome2Min);
        }
    }

    private void OnWatchInstantCoinsClicked()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
        if (MonetizationManager.Instance != null)
        {
            MonetizationManager.Instance.RequestRewardedAd(MonetizationManager.RewardType.InstantCoins60Sec);
        }
    }

    private void OnWatchVipSeasonClicked()
    {
        if (SoundManager.Instance != null) SoundManager.Instance.PlayUIClick();
        if (MonetizationManager.Instance != null)
        {
            MonetizationManager.Instance.RequestVipSeasonAd();
        }
    }
    private void UpdateDoubleIncomeButtonTimer()
    {
        if (MonetizationManager.Instance == null || doubleIncomeButtonText == null) return;

        if (MonetizationManager.Instance.IsDoubleIncomeActive)
        {
            float sec = MonetizationManager.Instance.DoubleIncomeRemainingSeconds;
            int mins = Mathf.FloorToInt(sec / 60f);
            int secs = Mathf.FloorToInt(sec % 60f);
            doubleIncomeButtonText.text = $"x2 АКТИВЕН ({mins:00}:{secs:00})\n+2 мин. за рекламу";
        }
        else
        {
            doubleIncomeButtonText.text = "x2 ДОХОД 2 мин.\nза рекламу";
        }
    }

    private void UpdateInstantCoinsCard()
    {
        if (MonetizationManager.Instance == null || instantCoinsRewardText == null) return;

        double reward = MonetizationManager.Instance.CalculateInstantCoinsReward();
        instantCoinsRewardText.text = $"+{UIManager.FormatNumber(reward, false)} <sprite=1>\nза рекламу";
    }

    private void UpdateSeasonTimerAndButtonState()
    {
        var mm = MonetizationManager.Instance;
        if (mm == null) return;

        if (seasonTimerText != null)
        {
            TimeSpan left = mm.GetTimeUntilSeasonEnd();
            seasonTimerText.text = $"VIP-PASS\n<color=#F0442E><size=95%>До конца сезона:</size>\n{left.Days}д {left.Hours:00}ч {left.Minutes:00}м</color>";
        }

        if (watchVipAdButtonText != null)
        {
            if (!mm.IsRewardedAdReady)
            {
                watchVipAdButtonText.text = "Загрузка ролика...";
            }
            else if (mm.IsSeasonBarCompleted)
            {
                watchVipAdButtonText.text = "Шкала 100%!\nСмотреть за +0.75% к доходу";
            }
            else if (mm.IsDailyBarCapReached)
            {
                watchVipAdButtonText.text = "Лимит исчерпан\nСмотреть за +0.75% к доходу";
            }
            else
            {
                watchVipAdButtonText.text = "Смотреть рекламу\n+1% к доходу и шаг в шкалу";
            }
        }
    }

    public void RefreshAllMonetizationUI()
    {
        var mm = MonetizationManager.Instance;
        if (mm == null) return;

        if (seasonProgressSlider != null)
        {
            seasonProgressSlider.minValue = 0f;
            seasonProgressSlider.maxValue = MonetizationManager.MAX_SEASON_BAR_VIEWS;
            seasonProgressSlider.SetValueWithoutNotify(mm.SeasonBarViews);
        }

        if (seasonProgressText != null)
        {
            seasonProgressText.text = $"{mm.SeasonBarViews}/{MonetizationManager.MAX_SEASON_BAR_VIEWS} ({mm.SeasonProgressPercent}%)";
        }

        if (dailyCapText != null)
        {
            dailyCapText.text = $"<color=#23E9E6>Лимит дня:</color> {mm.TodayBarViewsUsed}/{MonetizationManager.DAILY_BAR_VIEWS_CAP}";
        }

        if (currentBonusesText != null)
        {
            double seasonPct = Math.Round(mm.SeasonIncomeBonus * 100.0, 2);
            double permPct = Math.Round(mm.PermanentIncomeBonus * 100.0, 2);
            string capStr = UIManager.FormatNumber(mm.CurrentVipStartCapital, false);

            currentBonusesText.text =
                $"<color=#23E9E6>Бонус сезона:</color> +{seasonPct}%\n" +
                $"<color=#23E9E6>Вечный VIP:</color> +{permPct}%\n" +
                $"<color=#23E9E6>Стартовый капитал:</color> {capStr} <sprite=1>";
        }

        if (nextCheckpointText != null)
        {
            if (mm.IsSeasonBarCompleted)
            {
                nextCheckpointText.text = "Максимальный капитал 100K открыт!";
            }
            else
            {
                int leftViews = mm.GetViewsUntilNextCheckpoint();
                string nextCapStr = UIManager.FormatNumber(mm.GetNextCheckpointCapital(), false);
                nextCheckpointText.text = $"<color=#23E9E6>Следующий чекпоинт:</color> {nextCapStr} <sprite=1> (через {leftViews} рекл.)";
            }
        }

        UpdateSeasonTimerAndButtonState();
    }
}