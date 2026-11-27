using TMPro;
using UnityEngine;

// Строка производства под часами. Читает WorkPoint, решений не принимает.
public class WorkHud : MonoBehaviour
{
    [SerializeField] private WorkPoint workPoint;
    [SerializeField] private TMP_Text workText;

    private void Awake()
    {
        if (workPoint == null) workPoint = FindFirstObjectByType<WorkPoint>();
    }

    private void Update()
    {
        if (workPoint == null || workText == null) return;
        workText.text = $"Продукт: {Mathf.FloorToInt(workPoint.TotalProduced)}   ·   Работают: {workPoint.WorkersCount}/{workPoint.Capacity}   ·   Резерв: {workPoint.ReservedCount}";
    }
}