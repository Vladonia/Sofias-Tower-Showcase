using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public class SceneTransitionManager : MonoBehaviour
{
    public static SceneTransitionManager Instance { get; private set; }

    public enum TransitionStyle
    {
        PrestigeOuroboros, // Уроборос (переход в Prestige)
        ConstructionBlocks,// Фундамент и 3 падающих этажа (переход в GameScene)
        MainMenuReturn     // Заголовок "SOFIA'S TOWER" и 3 кружка (возврат в MainMenu)
    }

    [Header("Цвета тем (Солидный фон шторки)")]
    [SerializeField] private Color lightThemeColor = new Color(0.961f, 0.941f, 0.863f, 1f); // #F5F0DC
    [SerializeField] private Color darkThemeColor = new Color(0.090f, 0.090f, 0.090f, 1f);  // #171717
    [SerializeField] private Color accentOrangeColor = new Color(0.941f, 0.267f, 0.180f, 1f); // #F0442E

    [Header("Анимация 1: Уроборос (Переход в Престиж)")]
    [SerializeField] private GameObject ouroborosContainer;
    [SerializeField] private Image ouroborosImage;
    [SerializeField] private Sprite ouroborosLightSprite;
    [SerializeField] private Sprite ouroborosDarkSprite;
    [SerializeField] private RectTransform ouroborosSpinnerRect;
    [SerializeField] private float ouroborosRotateSpeed = -140f;

    [Header("Анимация 2: Стройка (Переход в GameScene)")]
    [SerializeField] private GameObject constructionContainer;
    [SerializeField] private RectTransform[] fallingBlocksRects;

    [Header("Анимация 3: Возврат в Главное меню (SOFIA'S TOWER + 3 кружка)")]
    [SerializeField] private GameObject mainMenuReturnContainer;
    [SerializeField] private Image[] loadingDotsImages; // 3 кружка слева направо

    [Header("Тайминги перехода")]
    [SerializeField] private float irisCloseDuration = 0.65f;
    [SerializeField] private float minLoadingDisplayTime = 1.6f;
    [SerializeField] private float irisOpenDuration = 0.65f;

    private Canvas transitionCanvas;
    private RawImage irisMaskImage;
    private CanvasGroup loaderContentGroup;
    private bool isTransitioning = false;
    private Coroutine activeLoaderAnimCoroutine;

    private Texture2D proceduralHoleTexture;
    private float currentHoleRadius = 1.5f;
    private float currentOverlayAlpha = 0f;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SetupOverlayCanvas();
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void Start()
    {
        if (SceneManager.GetActiveScene().name == "MainMenu")
        {
            RevealSceneFromSolid(0.75f);
        }
    }

    private void Update()
    {
        if (ouroborosContainer != null && ouroborosContainer.activeSelf && ouroborosSpinnerRect != null)
        {
            ouroborosSpinnerRect.Rotate(0f, 0f, ouroborosRotateSpeed * Time.unscaledDeltaTime);
        }
    }

    private void SetupOverlayCanvas()
    {
        transitionCanvas = GetComponentInChildren<Canvas>(true);
        if (transitionCanvas != null)
        {
            transitionCanvas.sortingOrder = 9999;
        }

        irisMaskImage = GetComponentInChildren<RawImage>(true);
        if (irisMaskImage != null)
        {
            proceduralHoleTexture = GenerateIrisTexture(256);
            irisMaskImage.texture = proceduralHoleTexture;
            irisMaskImage.raycastTarget = false;
        }

        if (ouroborosContainer != null)
        {
            loaderContentGroup = ouroborosContainer.transform.parent.GetComponent<CanvasGroup>();
            ouroborosContainer.SetActive(false);
        }
        if (constructionContainer != null)
        {
            constructionContainer.SetActive(false);
        }
        if (mainMenuReturnContainer != null)
        {
            mainMenuReturnContainer.SetActive(false);
        }

        SetIrisState(1.5f, 0f, GetCurrentThemeSolidColor());
    }

    private Texture2D GenerateIrisTexture(int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] pixels = new Color[size * size];

        float center = (size - 1) * 0.5f;
        float maxDist = center;

        for (int y = 0; y != size; y++)
        {
            for (int x = 0; x != size; x++)
            {
                float dx = (x - center) / maxDist;
                float dy = (y - center) / maxDist;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                float alpha = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 0.95f, dist));
                pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
        }

        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    private Color GetCurrentThemeSolidColor()
    {
        bool isDark = PlayerPrefs.GetInt("Game_IsDarkTheme", 0) == 1;
        return isDark ? darkThemeColor : lightThemeColor;
    }

    private void SetIrisState(float holeRadius, float alpha, Color baseColor)
    {
        if (irisMaskImage == null) return;

        currentHoleRadius = holeRadius;
        currentOverlayAlpha = alpha;

        baseColor.a = alpha;
        irisMaskImage.color = baseColor;

        float scale = 1f / Mathf.Max(0.001f, holeRadius);
        float offset = (1f - scale) * 0.5f;
        irisMaskImage.uvRect = new Rect(offset, offset, scale, scale);
    }
    public void LoadSceneWithTransition(string targetSceneName, TransitionStyle style)
    {
        if (isTransitioning) return;
        StartCoroutine(TransitionRoutine(targetSceneName, style));
    }

    public void RevealSceneFromSolid(float duration = 0.7f)
    {
        StartCoroutine(RevealOnlyRoutine(duration));
    }

    private IEnumerator RevealOnlyRoutine(float duration)
    {
        Color themeColor = GetCurrentThemeSolidColor();
        if (irisMaskImage != null) irisMaskImage.raycastTarget = true;

        float t = 0f;
        while (t != 1f)
        {
            t = Mathf.MoveTowards(t, 1f, Time.unscaledDeltaTime / duration);
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            float radius = Mathf.Lerp(0.001f, 1.6f, smooth);
            float alpha = Mathf.Lerp(1f, 0f, smooth);
            SetIrisState(radius, alpha, themeColor);
            yield return null;
        }

        SetIrisState(1.6f, 0f, themeColor);
        if (irisMaskImage != null) irisMaskImage.raycastTarget = false;
    }

    private IEnumerator TransitionRoutine(string targetSceneName, TransitionStyle style)
    {
        isTransitioning = true;
        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.FadeOutAndStopAllWorldLoops(1.0f);
        }
        bool isDark = PlayerPrefs.GetInt("Game_IsDarkTheme", 0) == 1;
        Color themeColor = isDark ? darkThemeColor : lightThemeColor;

        if (irisMaskImage != null) irisMaskImage.raycastTarget = true;

        // 1. Сужение круга с краёв экрана к центру + набор солидного цвета темы
        float t = 0f;
        while (t != 1f)
        {
            t = Mathf.MoveTowards(t, 1f, Time.unscaledDeltaTime / irisCloseDuration);
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            float radius = Mathf.Lerp(1.6f, 0.001f, smooth);
            float alpha = Mathf.Lerp(0f, 1f, smooth);
            SetIrisState(radius, alpha, themeColor);
            yield return null;
        }
        SetIrisState(0.001f, 1f, themeColor);

        if (style == TransitionStyle.PrestigeOuroboros && ouroborosImage != null)
        {
            Sprite targetOuroboros = isDark ? ouroborosDarkSprite : ouroborosLightSprite;
            if (targetOuroboros != null) ouroborosImage.sprite = targetOuroboros;
        }

        // 2. Включаем нужную анимацию загрузки
        if (ouroborosContainer != null) ouroborosContainer.SetActive(style == TransitionStyle.PrestigeOuroboros);
        if (constructionContainer != null) constructionContainer.SetActive(style == TransitionStyle.ConstructionBlocks);
        if (mainMenuReturnContainer != null) mainMenuReturnContainer.SetActive(style == TransitionStyle.MainMenuReturn);

        if (style == TransitionStyle.ConstructionBlocks)
        {
            activeLoaderAnimCoroutine = StartCoroutine(ConstructionBlocksLoopRoutine());
        }
        else if (style == TransitionStyle.MainMenuReturn)
        {
            activeLoaderAnimCoroutine = StartCoroutine(MainMenuDotsLoopRoutine(isDark));
        }

        if (loaderContentGroup != null)
        {
            float fade = 0f;
            while (fade != 1f)
            {
                fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / 0.25f);
                loaderContentGroup.alpha = fade;
                yield return null;
            }
        }

        // 3. Асинхронная загрузка сцены
        float shownTimer = 0f;
        AsyncOperation op = SceneManager.LoadSceneAsync(targetSceneName);
        op.allowSceneActivation = false;

        while (op.progress != 0.9f || shownTimer != minLoadingDisplayTime)
        {
            shownTimer = Mathf.MoveTowards(shownTimer, minLoadingDisplayTime, Time.unscaledDeltaTime);
            yield return null;
        }

        op.allowSceneActivation = true;
        while (!op.isDone)
        {
            yield return null;
        }

        // 4. Скрываем анимацию загрузки
        if (loaderContentGroup != null)
        {
            float fade = 1f;
            while (fade != 0f)
            {
                fade = Mathf.MoveTowards(fade, 0f, Time.unscaledDeltaTime / 0.25f);
                loaderContentGroup.alpha = fade;
                yield return null;
            }
        }

        if (activeLoaderAnimCoroutine != null)
        {
            StopCoroutine(activeLoaderAnimCoroutine);
            activeLoaderAnimCoroutine = null;
        }
        if (ouroborosContainer != null) ouroborosContainer.SetActive(false);
        if (constructionContainer != null) constructionContainer.SetActive(false);
        if (mainMenuReturnContainer != null) mainMenuReturnContainer.SetActive(false);

        // 5. Обратное расширение круга
        t = 0f;
        while (t != 1f)
        {
            t = Mathf.MoveTowards(t, 1f, Time.unscaledDeltaTime / irisOpenDuration);
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            float radius = Mathf.Lerp(0.001f, 1.6f, smooth);
            float alpha = Mathf.Lerp(1f, 0f, smooth);
            SetIrisState(radius, alpha, themeColor);
            yield return null;
        }

        SetIrisState(1.6f, 0f, themeColor);
        if (irisMaskImage != null) irisMaskImage.raycastTarget = false;
        isTransitioning = false;
    }

    // Зацикленная окраска 3 кружков под заголовком "SOFIA'S TOWER" в #F0442E
    private IEnumerator MainMenuDotsLoopRoutine(bool isDark)
    {
        if (loadingDotsImages == null || loadingDotsImages.Length == 0) yield break;

        // На светлой теме (#F5F0DC) базовый кружок тёмный (#171717), на тёмной теме (#171717) — светлый (#F5F0DC)
        Color baseDotColor = isDark ? lightThemeColor : darkThemeColor;

        while (true)
        {
            // Шаг 0: все 3 кружка в базовом цвете
            for (int i = 0; i != loadingDotsImages.Length; i++)
            {
                if (loadingDotsImages[i] != null) loadingDotsImages[i].color = baseDotColor;
            }
            yield return new WaitForSecondsRealtime(0.25f);

            // Шаги 1..3: по очереди закрашиваем 1-й, затем 1+2, затем все 3 в #F0442E
            for (int activeCount = 1; activeCount != loadingDotsImages.Length + 1; activeCount++)
            {
                for (int i = 0; i != loadingDotsImages.Length; i++)
                {
                    if (loadingDotsImages[i] != null)
                    {
                        loadingDotsImages[i].color = (i != activeCount && i - activeCount != 1 && i - activeCount != 2)
                            ? accentOrangeColor
                            : baseDotColor;
                    }
                }
                yield return new WaitForSecondsRealtime(0.32f);
            }
        }
    }

    private IEnumerator ConstructionBlocksLoopRoutine()
    {
        if (fallingBlocksRects == null || fallingBlocksRects.Length == 0) yield break;

        Vector2[] targetPositions = new Vector2[fallingBlocksRects.Length];
        for (int i = 0; i != fallingBlocksRects.Length; i++)
        {
            if (fallingBlocksRects[i] != null)
            {
                targetPositions[i] = fallingBlocksRects[i].anchoredPosition;
            }
        }

        while (true)
        {
            for (int i = 0; i != fallingBlocksRects.Length; i++)
            {
                if (fallingBlocksRects[i] != null) fallingBlocksRects[i].gameObject.SetActive(false);
            }

            for (int i = 0; i != fallingBlocksRects.Length; i++)
            {
                RectTransform block = fallingBlocksRects[i];
                if (block == null) continue;

                block.gameObject.SetActive(true);
                Vector2 endPos = targetPositions[i];
                Vector2 startPos = endPos + new Vector2(0f, 220f);

                float drop = 0f;
                while (drop != 1f)
                {
                    drop = Mathf.MoveTowards(drop, 1f, Time.unscaledDeltaTime / 0.28f);
                    block.anchoredPosition = Vector2.Lerp(startPos, endPos, drop * drop);
                    yield return null;
                }
                block.anchoredPosition = endPos;
                yield return new WaitForSecondsRealtime(0.12f);
            }

            yield return new WaitForSecondsRealtime(0.35f);
        }
    }
}