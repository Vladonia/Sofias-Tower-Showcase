using UnityEngine;
using UnityEngine.UI;

[ExecuteAlways]
[RequireComponent(typeof(CanvasRenderer))]
public class UILineConnector : MaskableGraphic
{
    [Header("Узлы связи (Перетащи кнопки сюда)")]
    [SerializeField] private RectTransform startNode;
    [SerializeField] private RectTransform endNode;

    [Header("Форма ломаной линии")]
    [SerializeField] private float lineThickness = 6f;
    [Tooltip("Галочка: сначала идёт вбок, потом вверх/вниз. Без галочки: сначала вверх/вниз, потом вбок")]
    [SerializeField] private bool horizontalFirst = false;
    [Range(0.05f, 0.95f)]
    [Tooltip("Где именно происходит изгиб (0.5 = ровно посередине между кнопками)")]
    [SerializeField] private float bendRatio = 0.5f;

    [Header("Цвета состояния")]
    [SerializeField] private Color lockedLightThemeColor = Color.black;
    [SerializeField] private Color lockedDarkThemeColor = new Color(0.25f, 0.25f, 0.25f, 1f);
    [SerializeField] private Color unlockedAccentColor = new Color(0.941f, 0.267f, 0.180f, 1f); // #F0442E

    private bool isUnlocked = false;
    private bool isDarkTheme = false;

    private Vector3 lastStartPos;
    private Vector3 lastEndPos;

    protected override void Awake()
    {
        base.Awake();
        raycastTarget = false; // Линии не мешают таскать ScrollView
        RefreshColor();
    }
#if UNITY_EDITOR
    private void Update()
    {
        if (startNode == null || endNode == null) return;

        // Автоматически перерисовываем линию, если ты двигаешь кнопки в редакторе
        if (startNode.position != lastStartPos || endNode.position != lastEndPos)
        {
            lastStartPos = startNode.position;
            lastEndPos = endNode.position;
            SetVerticesDirty();
        }
    }
#endif

    public void SetUnlocked(bool unlocked)
    {
        isUnlocked = unlocked;
        if (isUnlocked)
        {
            // Поднимаем активную линию поверх закрытых чёрных на перекрёстках
            transform.SetAsLastSibling();
        }
        RefreshColor();
    }

    public void SetTheme(bool darkTheme)
    {
        isDarkTheme = darkTheme;
        RefreshColor();
    }

    private void RefreshColor()
    {
        color = isUnlocked
            ? unlockedAccentColor
            : (isDarkTheme ? lockedDarkThemeColor : lockedLightThemeColor);
        SetMaterialDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (startNode == null || endNode == null) return;

        Vector2 p0 = transform.InverseTransformPoint(startNode.position);
        Vector2 p3 = transform.InverseTransformPoint(endNode.position);

        Vector2 p1, p2;
        if (horizontalFirst)
        {
            float midX = Mathf.Lerp(p0.x, p3.x, bendRatio);
            p1 = new Vector2(midX, p0.y);
            p2 = new Vector2(midX, p3.y);
        }
        else
        {
            float midY = Mathf.Lerp(p0.y, p3.y, bendRatio);
            p1 = new Vector2(p0.x, midY);
            p2 = new Vector2(p3.x, midY);
        }

        // Рисуем 3 отрезка ломаной с нахлёстом в полтолщины, чтобы углы 90° были идеально острыми
        AddSegmentQuad(vh, p0, p1, lineThickness);
        AddSegmentQuad(vh, p1, p2, lineThickness);
        AddSegmentQuad(vh, p2, p3, lineThickness);
    }

    private void AddSegmentQuad(VertexHelper vh, Vector2 a, Vector2 b, float thickness)
    {
        Vector2 dir = (b - a);
        if (dir.sqrMagnitude < 0.0001f) return;

        dir.Normalize();
        float half = thickness * 0.5f;

        // Продлеваем концы на half для идеальной стыковки углов без ступенек
        Vector2 start = a - dir * half;
        Vector2 end = b + dir * half;
        Vector2 normal = new Vector2(-dir.y, dir.x) * half;

        int idx = vh.currentVertCount;

        vh.AddVert(start - normal, color, Vector2.zero);
        vh.AddVert(start + normal, color, Vector2.zero);
        vh.AddVert(end + normal, color, Vector2.zero);
        vh.AddVert(end - normal, color, Vector2.zero);

        vh.AddTriangle(idx, idx + 1, idx + 2);
        vh.AddTriangle(idx + 2, idx + 3, idx);
    }

#if UNITY_EDITOR
    protected override void OnValidate()
    {
        base.OnValidate();
        raycastTarget = false;
        RefreshColor();
        SetVerticesDirty();
    }
#endif
}