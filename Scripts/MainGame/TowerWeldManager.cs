using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using TMPro;

public class TowerWeldManager : MonoBehaviour
{
    public static TowerWeldManager Instance { get; private set; }

    [Header("Настройки Престижа и UI")]
    [Tooltip("Разблокирована ли механика скрепления этажей в Престиже")]
    public bool prestigeWeldingUnlocked = false;

    [Tooltip("Опциональный текст-подсказка на экране (можно оставить пустым)")]
    [SerializeField] private TextMeshProUGUI weldStatusPromptText;

    private enum WeldState { Idle, SelectingYellow, ConfirmingGreen }
    private WeldState currentState = WeldState.Idle;

    private List<Floor> sourceGroup = new List<Floor>();
    private List<List<Floor>> candidateGroups = new List<List<Floor>>();
    private List<Floor> selectedGreenGroup = new List<Floor>();

    private HashSet<Floor> highlightedFloors = new HashSet<Floor>();
    private MaterialPropertyBlock tintBlock;
    private static readonly int WeldTintId = Shader.PropertyToID("_WeldTint");
    private int weldingStartFrame = -1;

    public bool IsWeldingModeActive => currentState != WeldState.Idle;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);

        tintBlock = new MaterialPropertyBlock();
    }

    private void Start()
    {
        UpdatePromptText("");
    }

    private void Update()
    {
        if (currentState == WeldState.Idle) return;

        float pulse = Mathf.PingPong(Time.time * 3.5f, 1.5f);
        float brightness = Mathf.Lerp(0.7f, 1.0f, pulse);

        // Исходная выбранная группа подсвечивается голубым цветом
        Color sourceBlue = new Color(0.25f, 0.75f, 1.0f, 1f);
        ApplyTintToGroup(sourceGroup, sourceBlue);

        if (currentState == WeldState.SelectingYellow)
        {
            Color yellowPulse = new Color(1f * brightness, 0.92f * brightness, 0.15f * brightness, 1f);
            foreach (var group in candidateGroups)
            {
                ApplyTintToGroup(group, yellowPulse);
            }
        }
        else if (currentState == WeldState.ConfirmingGreen)
        {
            Color greenPulse = new Color(0.2f * brightness, 1.0f * brightness, 0.3f * brightness, 1f);
            ApplyTintToGroup(selectedGreenGroup, greenPulse);
        }

        HandleWeldClickInput();
    }
    public void RestoreWeldedGroupFromSave(List<Floor> groupFloors)
    {
        if (groupFloors == null || groupFloors.Count <= 1) return;
        ExecuteWeldMerge(new List<Floor> { groupFloors[0] }, groupFloors.GetRange(1, groupFloors.Count - 1));
    }
    public void StartWeldingFromFloor(Floor initialFloor)
    {
        if (!prestigeWeldingUnlocked || initialFloor == null || !initialFloor.IsPlaced) return;
        if (initialFloor.IsBurning || initialFloor.IsGasLeaking) return;

        CancelWeldingMode();

        weldingStartFrame = Time.frameCount;
        sourceGroup = GetConnectedComponent(initialFloor);
        candidateGroups = FindAdjacentGroups(sourceGroup);

        foreach (Floor f in sourceGroup) highlightedFloors.Add(f);
        foreach (var group in candidateGroups)
        {
            foreach (Floor f in group) highlightedFloors.Add(f);
        }

        currentState = WeldState.SelectingYellow;

        if (candidateGroups.Count == 0)
        {
            UpdatePromptText("Все соседние ярусы уже скреплены! Нажмите в любое место, чтобы выйти");
        }
        else
        {
            UpdatePromptText("Выберите желтый ярус для скрепления");
        }
    }

    private void HandleWeldClickInput()
    {
        // Защита от мгновенного сброса в тот же кадр, когда нажата кнопка "Скрепить этажи"
        if (Time.frameCount == weldingStartFrame) return;

        var pointer = UnityEngine.InputSystem.Pointer.current;
        if (pointer == null || !pointer.press.wasPressedThisFrame) return;

        // Если игрок кликнул по любой кнопке или панели UI (Магазин, Фарм и т.д.) — сбрасываем режим скрепления
        if (EventSystem.current != null &&
            (EventSystem.current.IsPointerOverGameObject() || EventSystem.current.IsPointerOverGameObject(0)))
        {
            CancelWeldingMode();
            return;
        }

        if (candidateGroups.Count == 0)
        {
            CancelWeldingMode();
            return;
        }

        Vector2 worldPos = Camera.main.ScreenToWorldPoint(pointer.position.ReadValue());
        RaycastHit2D hit = Physics2D.Raycast(worldPos, Vector2.zero);

        if (hit.collider == null)
        {
            CancelWeldingMode();
            return;
        }

        Floor clickedFloor = hit.collider.GetComponentInParent<Floor>();
        if (clickedFloor == null || !clickedFloor.IsPlaced)
        {
            CancelWeldingMode();
            return;
        }

        if (currentState == WeldState.SelectingYellow)
        {
            List<Floor> matchedGroup = null;
            foreach (var group in candidateGroups)
            {
                if (group.Contains(clickedFloor))
                {
                    matchedGroup = group;
                    break;
                }
            }

            if (matchedGroup == null)
            {
                CancelWeldingMode();
                return;
            }

            foreach (var group in candidateGroups)
            {
                if (group != matchedGroup) ResetTintForGroup(group);
            }

            selectedGreenGroup = matchedGroup;
            currentState = WeldState.ConfirmingGreen;

            double cost = CalculateWeldCost(sourceGroup, selectedGreenGroup);
            UpdatePromptText($"Нажмите на зеленый для подтверждения\n{UIManager.FormatNumber(cost, false)} <sprite=1>");
        }
        else if (currentState == WeldState.ConfirmingGreen)
        {
            if (selectedGreenGroup.Contains(clickedFloor))
            {
                double cost = CalculateWeldCost(sourceGroup, selectedGreenGroup);
                if (GameManager.Instance != null && GameManager.Instance.TrySpendGold(cost))
                {
                    ExecuteWeldMerge(sourceGroup, selectedGreenGroup);
                }
                CancelWeldingMode();
            }
            else
            {
                CancelWeldingMode();
            }
        }
    }
    public void CancelWeldingMode()
    {
        foreach (Floor f in highlightedFloors)
        {
            SetFloorWeldTint(f, Color.white);
        }

        highlightedFloors.Clear();
        sourceGroup.Clear();
        candidateGroups.Clear();
        selectedGreenGroup.Clear();
        currentState = WeldState.Idle;
        UpdatePromptText("");
    }

    public double CalculateWeldCost(List<Floor> groupA, List<Floor> groupB)
    {
        double totalPurchaseValue = 0;
        foreach (Floor f in groupA) if (f != null) totalPurchaseValue += f.PurchaseCost;
        foreach (Floor f in groupB) if (f != null) totalPurchaseValue += f.PurchaseCost;
        return totalPurchaseValue * 0.5;
    }

    private void ExecuteWeldMerge(List<Floor> groupA, List<Floor> groupB)
    {
        // Записываем связи ТОЛЬКО между физически соседними ярусами (разница по ярусу == 1),
        // чтобы при взрыве среднего этажа связка честно распадалась на две половины!
        foreach (Floor a in groupA)
        {
            if (a == null) continue;
            int tierA = a.GetTierNumber();

            foreach (Floor b in groupB)
            {
                if (b == null) continue;
                int tierB = b.GetTierNumber();

                if (Mathf.Abs(tierA - tierB) == 1)
                {
                    if (!a.weldedNeighbors.Contains(b)) a.weldedNeighbors.Add(b);
                    if (!b.weldedNeighbors.Contains(a)) b.weldedNeighbors.Add(a);
                }
            }
        }

        List<Floor> mergedFloors = new List<Floor>();
        mergedFloors.AddRange(groupA);
        foreach (Floor b in groupB)
        {
            if (!mergedFloors.Contains(b)) mergedFloors.Add(b);
        }

        HashSet<WeldedGroupController> oldControllers = new HashSet<WeldedGroupController>();
        float totalMass = 0f;

        foreach (Floor f in mergedFloors)
        {
            if (f.CurrentWeldedGroup != null) oldControllers.Add(f.CurrentWeldedGroup);
            totalMass += f.BaseMass;
            f.transform.SetParent(null, true);
            f.SetWeldedGroup(null);
        }

        foreach (var oldCtrl in oldControllers)
        {
            if (oldCtrl != null) Destroy(oldCtrl.gameObject);
        }

        GameObject groupObj = new GameObject("WeldedTowerBlock");
        WeldedGroupController newController = groupObj.AddComponent<WeldedGroupController>();
        newController.InitializeGroup(mergedFloors, totalMass);
        if (MetaProgressionManager.Instance != null) MetaProgressionManager.Instance.RegisterWeldedGroupSize(mergedFloors.Count);
        if (SoundManager.Instance != null) SoundManager.Instance.PlayWeld();
    }

    public void HandleFloorRemovedFromWeld(Floor destroyedFloor)
    {
        if (destroyedFloor == null) return;

        if (IsWeldingModeActive) CancelWeldingMode();

        WeldedGroupController oldGroup = destroyedFloor.CurrentWeldedGroup;
        List<Floor> neighbors = new List<Floor>(destroyedFloor.weldedNeighbors);

        foreach (Floor n in neighbors)
        {
            if (n != null) n.weldedNeighbors.Remove(destroyedFloor);
        }
        destroyedFloor.weldedNeighbors.Clear();
        destroyedFloor.SetWeldedGroup(null);

        if (oldGroup == null) return;

        // Собираем всех выживших из этой связки и сразу открепляем их от старого родителя
        List<Floor> remainingFloors = new List<Floor>();
        foreach (Floor f in oldGroup.memberFloors)
        {
            if (f != null && f != destroyedFloor)
            {
                f.transform.SetParent(null, true);
                f.SetWeldedGroup(null);
                remainingFloors.Add(f);
            }
        }

        // Очищаем список старого контроллера, чтобы повторный вызов из OnDestroy ничего не делал
        oldGroup.memberFloors.Clear();

        if (destroyedFloor.transform.parent == oldGroup.transform)
        {
            destroyedFloor.transform.SetParent(null, true);
        }

        Destroy(oldGroup.gameObject);

        // Разбиваем выживших на новые связные группы или одиночные блоки
        HashSet<Floor> visited = new HashSet<Floor>();
        foreach (Floor startNode in remainingFloors)
        {
            if (visited.Contains(startNode)) continue;

            List<Floor> component = GetConnectedComponent(startNode);
            foreach (Floor c in component) visited.Add(c);

            if (component.Count == 1)
            {
                component[0].RestoreIndividualRigidbody();
            }
            else if (component.Count > 1)
            {
                float subMass = 0f;
                foreach (Floor c in component) subMass += c.BaseMass;

                GameObject subObj = new GameObject("WeldedTowerBlock");
                WeldedGroupController subCtrl = subObj.AddComponent<WeldedGroupController>();
                subCtrl.InitializeGroup(component, subMass);
                if (subCtrl.GroupRigidbody != null)
                {
                    subCtrl.GroupRigidbody.constraints = RigidbodyConstraints2D.None;
                    subCtrl.GroupRigidbody.linearVelocity = new Vector2(0f, -0.1f);
                    subCtrl.GroupRigidbody.WakeUp();
                }
            }
        }
    }

    public List<Floor> GetConnectedComponent(Floor startFloor)
    {
        List<Floor> result = new List<Floor>();
        if (startFloor == null) return result;

        Queue<Floor> queue = new Queue<Floor>();
        HashSet<Floor> visited = new HashSet<Floor>();

        queue.Enqueue(startFloor);
        visited.Add(startFloor);

        while (queue.Count > 0)
        {
            Floor current = queue.Dequeue();
            result.Add(current);

            foreach (Floor neighbor in current.weldedNeighbors)
            {
                if (neighbor != null && neighbor.IsPlaced && !visited.Contains(neighbor))
                {
                    visited.Add(neighbor);
                    queue.Enqueue(neighbor);
                }
            }
        }
        return result;
    }

    private List<List<Floor>> FindAdjacentGroups(List<Floor> baseGroup)
    {
        List<List<Floor>> resultGroups = new List<List<Floor>>();
        if (baseGroup.Count == 0) return resultGroups;

        int minTier = int.MaxValue;
        int maxTier = int.MinValue;

        foreach (Floor f in baseGroup)
        {
            int t = f.GetTierNumber();
            if (t < minTier) minTier = t;
            if (t > maxTier) maxTier = t;
        }

        int targetLowerTier = minTier - 1;
        int targetUpperTier = maxTier + 1;

        Floor[] allFloors = Object.FindObjectsByType<Floor>(FindObjectsSortMode.None);
        HashSet<Floor> alreadyAdded = new HashSet<Floor>(baseGroup);

        foreach (Floor f in allFloors)
        {
            if (!f.IsPlaced || alreadyAdded.Contains(f)) continue;
            if (f.IsBurning || f.IsGasLeaking) continue;

            int tier = f.GetTierNumber();
            if (tier == targetLowerTier || tier == targetUpperTier)
            {
                List<Floor> candidateComp = GetConnectedComponent(f);
                foreach (Floor member in candidateComp) alreadyAdded.Add(member);
                resultGroups.Add(candidateComp);
            }
        }

        return resultGroups;
    }

    private void ResetTintForGroup(List<Floor> group)
    {
        foreach (Floor f in group)
        {
            SetFloorWeldTint(f, Color.white);
            highlightedFloors.Remove(f);
        }
    }

    private void ApplyTintToGroup(List<Floor> group, Color col)
    {
        foreach (Floor f in group)
        {
            SetFloorWeldTint(f, col);
        }
    }

    private void SetFloorWeldTint(Floor f, Color col)
    {
        if (f != null && f.TryGetComponent<SpriteRenderer>(out var sr))
        {
            sr.GetPropertyBlock(tintBlock);
            tintBlock.SetColor(WeldTintId, col);
            sr.SetPropertyBlock(tintBlock);
        }
    }

    private void UpdatePromptText(string msg)
    {
        if (weldStatusPromptText != null)
        {
            weldStatusPromptText.gameObject.SetActive(!string.IsNullOrEmpty(msg));
            weldStatusPromptText.text = msg;
        }
    }
}