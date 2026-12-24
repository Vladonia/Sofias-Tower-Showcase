using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class UIFireRadar : MonoBehaviour
{
    [Header("UI Элементы Индикаторов (Заанкеренные)")]
    [SerializeField] private GameObject topFireIndicator;
    [SerializeField] private GameObject bottomFireIndicator;
    [SerializeField] private GameObject returnToTopButton;
    [Header("Настройки зоны видимости камеры")]
    [Tooltip("Полувысота экрана в игровых метрах (для дефолтной камеры обычно 5.0)")]
    [SerializeField] private float viewHalfHeight = 5.0f;

    // Кэш для координат целей телепортации
    private float topTargetFloorY;
    private float bottomTargetFloorY;

    private float scanTimer = 0f;
    private const float SCAN_INTERVAL = 0.2f; // Сканируем башню 5 раз в секунду для WebGL оптимизации

    private void Start()
    {
        // Базово выключаем индикаторы, пока ничего не горит
        if (topFireIndicator != null) topFireIndicator.SetActive(false);
        if (bottomFireIndicator != null) bottomFireIndicator.SetActive(false);
    }

    private void Update()
    {
        scanTimer += Time.deltaTime;
        if (scanTimer >= SCAN_INTERVAL)
        {
            scanTimer = 0f;
            ScanTowerForOffscreenFires();
        }
    }

    private void ScanTowerForOffscreenFires()
    {
        if (Camera.main == null) return;

        float camY = Camera.main.transform.position.y;
        float upperBoundary = camY + viewHalfHeight;
        float lowerBoundary = camY - viewHalfHeight;

        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);

        bool showTop = false;
        bool showBottom = false;
        bool anyFireOnTower = false;

        float minTopY = float.MaxValue;
        float maxBottomY = float.MinValue;

        foreach (Floor floor in allFloors)
        {
            if (floor.IsPlaced && floor.IsBurning)
            {
                anyFireOnTower = true;
                float floorY = floor.transform.position.y;

                if (floorY > upperBoundary)
                {
                    showTop = true;
                    if (floorY < minTopY)
                    {
                        minTopY = floorY;
                        topTargetFloorY = floorY;
                    }
                }
                else if (floorY < lowerBoundary)
                {
                    showBottom = true;
                    if (floorY > maxBottomY)
                    {
                        maxBottomY = floorY;
                        bottomTargetFloorY = floorY;
                    }
                }
            }
        }

        if (topFireIndicator != null) topFireIndicator.SetActive(showTop);
        if (bottomFireIndicator != null) bottomFireIndicator.SetActive(showBottom);

        if (SoundManager.Instance != null)
        {
            SoundManager.Instance.SetFireAlarmLoop(anyFireOnTower);
        }

        if (UIManager.Instance != null)
        {
            UIManager.Instance.SetTopFireState(showTop);
        }
    }

    // МЕТОД ДЛЯ КНОПКИ: Тап по верхнему индикатору огня
    public void OnTopIndicatorClick()
    {
        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.FocusOnFloor(topTargetFloorY);
            Debug.Log($"🚀 Радар пожара направил камеру ВВЕРХ к горящему отсеку на Y: {topTargetFloorY}");
        }
    }

    // МЕТОД ДЛЯ КНОПКИ: Тап по нижнему индикатору огня
    public void OnBottomIndicatorClick()
    {
        if (CameraFollow.Instance != null)
        {
            CameraFollow.Instance.FocusOnFloor(bottomTargetFloorY);
            Debug.Log($"🛢️ Радар пожара направил камеру ВНИЗ к горящему отсеку на Y: {bottomTargetFloorY}");
        }
    }
}
