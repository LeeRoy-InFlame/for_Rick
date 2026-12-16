using TMPro;
using UnityEngine;

// Строка производства. Перестраиваем текст только когда цифры изменились.
public class WorkHud : MonoBehaviour
{
    [SerializeField] private WorkPoint workPoint;
    [SerializeField] private TMP_Text workText;

    private int lastProduced = -1, lastWorkers = -1, lastReserved = -1, lastCapacity = -1;

    private void Awake()
    {
        if (workPoint == null) workPoint = GameRefs.WorkPoint;
    }

    private void Update()
    {
        if (workPoint == null || workText == null) return;

        int produced = Mathf.FloorToInt(workPoint.TotalProduced);
        int workers = workPoint.WorkersCount;
        int reserved = workPoint.ReservedCount;
        int capacity = workPoint.Capacity;

        if (produced == lastProduced && workers == lastWorkers &&
            reserved == lastReserved && capacity == lastCapacity) return;

        lastProduced = produced; lastWorkers = workers;
        lastReserved = reserved; lastCapacity = capacity;

        workText.text = $"Продукт: {produced} · Работают: {workers}/{capacity} · Резерв: {reserved}";
    }
}