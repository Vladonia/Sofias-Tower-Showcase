using UnityEngine;

[System.Serializable]
public struct FloorType
{
    public string name;            // Название типа этажа
    public GameObject floorPrefab; // Полный оптимизированный префаб
    public Color color;           // Цвет редкости (можно использовать как фильтр/подсветку)
    public double goldGeneration; // Заработок в секунду
    [Range(0f, 100f)]
    public float dropChance;      // Шанс выпадения
    public float maxHealth;       // Максимальное ХП этажа

    [Header("Новая Шейдерная Система")]
    [Tooltip("Пул уникальных PNG текстур для этого варианта этажа. Скрипт сам выберет случайную.")]
    public Sprite[] floorSpritesPool; // ИСПРАВЛЕНО: Теперь это массив вместо одиночного Sprite
}
