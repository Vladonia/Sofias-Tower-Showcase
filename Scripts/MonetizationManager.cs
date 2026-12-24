using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using YandexMobileAds;
using YandexMobileAds.Base;
using YandexMobileAds.Common;
#endif

public class MonetizationManager : MonoBehaviour
{
    public static MonetizationManager Instance { get; private set; }

    public enum RewardType
    {
        DoubleIncome2Min,
        InstantCoins60Sec,
        VipSeasonView
    }

    [Header("Настройки Режима Теста в Редакторе")]
    [SerializeField] private bool simulateInEditor = true;

    [Header("Yandex Mobile Ads (Android)")]
    [Tooltip("Блок 1: для бустов в Магазине (x2 доход и моментальные коины)")]
    [SerializeField] private string yandexRewardedAdUnitId = "R-M-20700379-1";
    [Tooltip("Блок 2: отдельный блок для шкалы VIP-сезона")]
    [SerializeField] private string yandexVipRewardedAdUnitId = "R-M-20700379-2";

#if UNITY_ANDROID && !UNITY_EDITOR
    private RewardedAdLoader shopAdLoader;
    private RewardedAd currentShopAd;

    private RewardedAdLoader vipAdLoader;
    private RewardedAd currentVipAd;
#endif

    // Старт 1-го 12-дневного сезона: 21 декабря 2026, 00:00 UTC
    private static readonly DateTime SeasonEpochUtc = new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc);
    private const double SEASON_DURATION_SECONDS = 12.0 * 24.0 * 3600.0;
    public const int MAX_SEASON_BAR_VIEWS = 200;
    public const int DAILY_BAR_VIEWS_CAP = 20;

    // 10 чекпоинтов стартового капитала (каждые 10% шкалы = 20 роликов)
    private static readonly double[] CheckpointCapitals =
    {
        0.0,      // 0%
        2000.0,   // 10% (20 роликов) -> 2K
        5000.0,   // 20% (40 роликов) -> 5K
        10000.0,  // 30% (60 роликов) -> 10K
        15000.0,  // 40% (80 роликов) -> 15K
        35000.0,  // 50% (100 роликов) -> 35K
        40000.0,  // 60% (120 роликов) -> 40K
        47000.0,  // 70% (140 роликов) -> 47K
        55000.0,  // 80% (160 роликов) -> 55K
        65000.0,  // 90% (180 роликов) -> 65K
        100000.0  // 100% (200 роликов) -> 100K
    };

    private const string SEASON_INDEX_KEY = "VipSeason_Index";
    private const string SEASON_BAR_VIEWS_KEY = "VipSeason_BarViews";
    private const string SEASON_INCOME_BONUS_KEY = "VipSeason_IncomeBonus";
    private const string PERMANENT_INCOME_BONUS_KEY = "VipPermanent_IncomeBonus";
    private const string DAILY_DAY_KEY = "VipSeason_DayNumber";
    private const string DAILY_VIEWS_COUNT_KEY = "VipSeason_DailyViews";
    private const string MAX_SEEN_TICKS_KEY = "VipSeason_MaxSeenUtcTicks";

    public int CurrentSeasonIndex { get; private set; } = 0;
    public int SeasonBarViews { get; private set; } = 0;
    public double SeasonIncomeBonus { get; private set; } = 0.0;
    public double PermanentIncomeBonus { get; private set; } = 0.0;
    public int TodayBarViewsUsed { get; private set; } = 0;

    public double CurrentVipIncomeMultiplier => 1.0 + SeasonIncomeBonus + PermanentIncomeBonus;

    public double CurrentVipStartCapital
    {
        get
        {
            int idx = Mathf.Clamp(SeasonBarViews / 20, 0, 10);
            return CheckpointCapitals[idx];
        }
    }

    public float SeasonProgressNormalized => Mathf.Clamp01((float)SeasonBarViews / MAX_SEASON_BAR_VIEWS);
    public int SeasonProgressPercent => Mathf.Clamp(SeasonBarViews / 2, 0, 100);
    public bool IsDailyBarCapReached => TodayBarViewsUsed >= DAILY_BAR_VIEWS_CAP;
    public bool IsSeasonBarCompleted => SeasonBarViews >= MAX_SEASON_BAR_VIEWS;

    public bool IsRewardedAdReady
    {
        get
        {
#if UNITY_EDITOR
            return simulateInEditor;
#elif UNITY_ANDROID
            return currentVipAd != null;
#else
            return false;
#endif
        }
    }

    public float DoubleIncomeRemainingSeconds { get; private set; } = 0f;
    public bool IsDoubleIncomeActive => DoubleIncomeRemainingSeconds > 0f;

    public event Action OnMonetizationStateChanged;

    private RewardType pendingReward;
    private float seasonCheckTimer = 0f;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            LoadVipSeasonState();
            CheckSeasonAndDailyReset();
#if UNITY_ANDROID && !UNITY_EDITOR
            SetupYandexRewardedLoader();
#endif
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Update()
    {
        if (DoubleIncomeRemainingSeconds > 0f)
        {
            DoubleIncomeRemainingSeconds -= Time.unscaledDeltaTime;
            if (DoubleIncomeRemainingSeconds <= 0f)
            {
                DoubleIncomeRemainingSeconds = 0f;
                OnMonetizationStateChanged?.Invoke();
            }
        }

        seasonCheckTimer += Time.unscaledDeltaTime;
        if (seasonCheckTimer >= 5f)
        {
            seasonCheckTimer = 0f;
            CheckSeasonAndDailyReset();
        }
    }
    public DateTime GetSafeCurrentUtc()
    {
        long nowTicks = DateTime.UtcNow.Ticks;
        long savedMaxTicks = 0;

        string savedStr = PlayerPrefs.GetString(MAX_SEEN_TICKS_KEY, "0");
        long.TryParse(savedStr, out savedMaxTicks);

        if (nowTicks > savedMaxTicks)
        {
            PlayerPrefs.SetString(MAX_SEEN_TICKS_KEY, nowTicks.ToString());
            return new DateTime(nowTicks, DateTimeKind.Utc);
        }
        return new DateTime(savedMaxTicks, DateTimeKind.Utc);
    }

    public TimeSpan GetTimeUntilSeasonEnd()
    {
        DateTime now = GetSafeCurrentUtc();
        if (DateTime.Compare(now, SeasonEpochUtc) < 0)
        {
            return SeasonEpochUtc - now;
        }

        double elapsedSec = (now - SeasonEpochUtc).TotalSeconds;
        int seasonIdx = Mathf.FloorToInt((float)(elapsedSec / SEASON_DURATION_SECONDS));
        DateTime nextSeasonStart = SeasonEpochUtc.AddSeconds((seasonIdx + 1) * SEASON_DURATION_SECONDS);
        TimeSpan left = nextSeasonStart - now;
        return left.TotalSeconds > 0 ? left : TimeSpan.Zero;
    }

    private void LoadVipSeasonState()
    {
        CurrentSeasonIndex = PlayerPrefs.GetInt(SEASON_INDEX_KEY, 0);
        SeasonBarViews = Mathf.Clamp(PlayerPrefs.GetInt(SEASON_BAR_VIEWS_KEY, 0), 0, MAX_SEASON_BAR_VIEWS);
        SeasonIncomeBonus = Math.Max(0.0, (double)PlayerPrefs.GetFloat(SEASON_INCOME_BONUS_KEY, 0f));
        PermanentIncomeBonus = Math.Max(0.0, (double)PlayerPrefs.GetFloat(PERMANENT_INCOME_BONUS_KEY, 0f));
        TodayBarViewsUsed = Mathf.Max(0, PlayerPrefs.GetInt(DAILY_VIEWS_COUNT_KEY, 0));
    }

    private void SaveVipSeasonState()
    {
        PlayerPrefs.SetInt(SEASON_INDEX_KEY, CurrentSeasonIndex);
        PlayerPrefs.SetInt(SEASON_BAR_VIEWS_KEY, SeasonBarViews);
        PlayerPrefs.SetFloat(SEASON_INCOME_BONUS_KEY, (float)SeasonIncomeBonus);
        PlayerPrefs.SetFloat(PERMANENT_INCOME_BONUS_KEY, (float)PermanentIncomeBonus);
        PlayerPrefs.SetInt(DAILY_VIEWS_COUNT_KEY, TodayBarViewsUsed);
        PlayerPrefs.Save();
    }

    public void CheckSeasonAndDailyReset()
    {
        DateTime now = GetSafeCurrentUtc();
        double elapsedSec = Math.Max(0.0, (now - SeasonEpochUtc).TotalSeconds);

        int actualSeasonIndex = Mathf.FloorToInt((float)(elapsedSec / SEASON_DURATION_SECONDS));
        int actualDayNumber = Mathf.FloorToInt((float)(elapsedSec / 86400.0));

        bool changed = false;

        if (actualSeasonIndex > CurrentSeasonIndex)
        {
            if (SeasonIncomeBonus > 0.0)
            {
                PermanentIncomeBonus += SeasonIncomeBonus * 0.10;
            }

            CurrentSeasonIndex = actualSeasonIndex;
            SeasonBarViews = 0;
            SeasonIncomeBonus = 0.0;
            TodayBarViewsUsed = 0;
            changed = true;
        }

        int savedDay = PlayerPrefs.GetInt(DAILY_DAY_KEY, actualDayNumber);
        if (actualDayNumber > savedDay)
        {
            PlayerPrefs.SetInt(DAILY_DAY_KEY, actualDayNumber);
            TodayBarViewsUsed = 0;
            changed = true;
        }
        else if (!PlayerPrefs.HasKey(DAILY_DAY_KEY))
        {
            PlayerPrefs.SetInt(DAILY_DAY_KEY, actualDayNumber);
        }

        if (changed)
        {
            SaveVipSeasonState();
            OnMonetizationStateChanged?.Invoke();
        }
    }

    public double GetNextCheckpointCapital()
    {
        int nextIdx = Mathf.Clamp((SeasonBarViews / 20) + 1, 1, 10);
        return CheckpointCapitals[nextIdx];
    }

    public int GetViewsUntilNextCheckpoint()
    {
        if (IsSeasonBarCompleted) return 0;
        int nextMilestone = ((SeasonBarViews / 20) + 1) * 20;
        return Mathf.Max(0, nextMilestone - SeasonBarViews);
    }

    public void RequestVipSeasonAd()
    {
        CheckSeasonAndDailyReset();
        RequestRewardedAd(RewardType.VipSeasonView);
    }

    private void ProcessVipSeasonAdReward()
    {
        CheckSeasonAndDailyReset();

        double oldStartCapital = CurrentVipStartCapital;

        if (!IsSeasonBarCompleted && !IsDailyBarCapReached)
        {
            SeasonBarViews++;
            TodayBarViewsUsed++;
            SeasonIncomeBonus += 0.01;
        }
        else
        {
            SeasonIncomeBonus += 0.0075;
        }

        double newStartCapital = CurrentVipStartCapital;
        if (newStartCapital > oldStartCapital && GameManager.Instance != null)
        {
            GameManager.Instance.AddGold(newStartCapital - oldStartCapital);
            if (SoundManager.Instance != null) SoundManager.Instance.PlayQuestComplete();
        }
        else
        {
            if (SoundManager.Instance != null) SoundManager.Instance.PlayCoin();
        }

        SaveVipSeasonState();
        OnMonetizationStateChanged?.Invoke();
    }
    public double CalculateInstantCoinsReward()
    {
        double baseIncome = GameManager.Instance != null ? GameManager.Instance.EffectiveGoldPerSecond : 0;
        double reward = baseIncome * 60.0;
        return System.Math.Max(100.0, System.Math.Floor(reward));
    }

    public void RequestRewardedAd(RewardType type)
    {
        pendingReward = type;

#if UNITY_EDITOR
        if (simulateInEditor)
        {
            OnRewardedAdCompleted();
            return;
        }
#elif UNITY_ANDROID
        ShowYandexRewardedAd();
        return;
#endif
        Debug.Log($"[ADS] Запуск Rewarded Video для: {type}");
    }

    public void OnRewardedAdCompleted()
    {
        AudioListener.pause = false;
        Time.timeScale = 1f;

        if (pendingReward == RewardType.DoubleIncome2Min)
        {
            DoubleIncomeRemainingSeconds += 120f;
            OnMonetizationStateChanged?.Invoke();
        }
        else if (pendingReward == RewardType.InstantCoins60Sec)
        {
            double amount = CalculateInstantCoinsReward();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.AddGold(amount);
            }
            if (SoundManager.Instance != null) SoundManager.Instance.PlayCoin();
            OnMonetizationStateChanged?.Invoke();
        }
        else if (pendingReward == RewardType.VipSeasonView)
        {
            ProcessVipSeasonAdReward();
        }
    }

    public void OnRewardedAdClosedWithoutReward()
    {
        AudioListener.pause = false;
        Time.timeScale = 1f;
    }

    [ContextMenu("Сбросить весь VIP-сезон (для теста)")]
    public void ResetVipForTesting()
    {
        CurrentSeasonIndex = 0;
        SeasonBarViews = 0;
        SeasonIncomeBonus = 0.0;
        PermanentIncomeBonus = 0.0;
        TodayBarViewsUsed = 0;
        DoubleIncomeRemainingSeconds = 0f;

        PlayerPrefs.DeleteKey(SEASON_INDEX_KEY);
        PlayerPrefs.DeleteKey(SEASON_BAR_VIEWS_KEY);
        PlayerPrefs.DeleteKey(SEASON_INCOME_BONUS_KEY);
        PlayerPrefs.DeleteKey(PERMANENT_INCOME_BONUS_KEY);
        PlayerPrefs.DeleteKey(DAILY_VIEWS_COUNT_KEY);
        PlayerPrefs.DeleteKey(DAILY_DAY_KEY);
        PlayerPrefs.DeleteKey(MAX_SEEN_TICKS_KEY);
        PlayerPrefs.Save();

        OnMonetizationStateChanged?.Invoke();
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private void SetupYandexRewardedLoader()
    {
        shopAdLoader = new RewardedAdLoader();
        vipAdLoader = new RewardedAdLoader();

        LoadShopAd();
        LoadVipAd();
    }

    private void LoadShopAd()
    {
        if (shopAdLoader == null || string.IsNullOrEmpty(yandexRewardedAdUnitId)) return;
        if (currentShopAd != null)
        {
            currentShopAd.Destroy();
            currentShopAd = null;
        }

        AdRequest request = new AdRequest(yandexRewardedAdUnitId);
        shopAdLoader.LoadAd(
            request,
            onLoaded: (loadedAd) =>
            {
                currentShopAd = loadedAd;
                currentShopAd.OnAdFailedToShow += (s, a) =>
                {
                    OnRewardedAdClosedWithoutReward();
                    LoadShopAd();
                };
                currentShopAd.OnAdDismissed += (s, a) =>
                {
                    OnRewardedAdClosedWithoutReward();
                    LoadShopAd();
                };
                currentShopAd.OnRewarded += (s, reward) =>
                {
                    OnRewardedAdCompleted();
                };
            },
            onFailed: (args) =>
            {
                Invoke(nameof(LoadShopAd), 10f);
            }
        );
    }

    private void LoadVipAd()
    {
        if (vipAdLoader == null || string.IsNullOrEmpty(yandexVipRewardedAdUnitId)) return;
        if (currentVipAd != null)
        {
            currentVipAd.Destroy();
            currentVipAd = null;
        }

        AdRequest request = new AdRequest(yandexVipRewardedAdUnitId);
        vipAdLoader.LoadAd(
            request,
            onLoaded: (loadedAd) =>
            {
                currentVipAd = loadedAd;
                currentVipAd.OnAdFailedToShow += (s, a) =>
                {
                    OnRewardedAdClosedWithoutReward();
                    LoadVipAd();
                };
                currentVipAd.OnAdDismissed += (s, a) =>
                {
                    OnRewardedAdClosedWithoutReward();
                    LoadVipAd();
                };
                currentVipAd.OnRewarded += (s, reward) =>
                {
                    OnRewardedAdCompleted();
                };
            },
            onFailed: (args) =>
            {
                Invoke(nameof(LoadVipAd), 10f);
            }
        );
    }

    private void ShowYandexRewardedAd()
    {
        bool isVip = (pendingReward == RewardType.VipSeasonView);
        RewardedAd targetAd = isVip ? currentVipAd : currentShopAd;

        if (targetAd != null)
        {
            AudioListener.pause = true;
            Time.timeScale = 0f;
            targetAd.Show();
        }
        else
        {
            if (isVip) LoadVipAd();
            else LoadShopAd();
        }
    }
#endif
}