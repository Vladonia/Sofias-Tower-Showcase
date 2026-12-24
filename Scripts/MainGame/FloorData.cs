using UnityEngine;

[System.Serializable]
public struct FloorType
{
    public string name;
    public GameObject floorPrefab;
    public Color color;
    public double goldGeneration;
    [Range(0f, 100f)]
    public float dropChance;
    public float maxHealth;

    [Header("Новая Шейдерная Система")]
    [Tooltip("Пул уникальных PNG текстур для этого варианта этажа. Скрипт сам выберет случайную.")]
    public Sprite[] floorSpritesPool;
}
