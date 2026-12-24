using UnityEngine;
using UnityEngine.EventSystems;

public class FloorClickDetector : MonoBehaviour, IPointerDownHandler
{
    private Floor floorScript;

    private void Awake()
    {
        floorScript = GetComponent<Floor>();
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
            return;

        if (floorScript != null && !floorScript.IsPlaced)
            return;

        TowerBuilder builder = Object.FindAnyObjectByType<TowerBuilder>();
        if (builder != null && builder.HasFloorInCrane)
            return;

        if (TowerWeldManager.Instance != null && TowerWeldManager.Instance.IsWeldingModeActive)
            return;

        RepairManager repairManager = Object.FindAnyObjectByType<RepairManager>();
        if (repairManager != null)
        {
            repairManager.SelectFloorToRepair(floorScript);
        }
    }
}
