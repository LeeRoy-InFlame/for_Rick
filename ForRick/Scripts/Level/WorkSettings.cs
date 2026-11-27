using UnityEngine;

[CreateAssetMenu(fileName = "WorkSettings", menuName = "Rooftop/Work Settings")]
public class WorkSettings : ScriptableObject
{
    public int capacity = 4;
    public float productionPerWorkerPerHour = 10f;
    public float slotRadius = 1.2f;

    [Tooltip("Сколько ресурсов наберётся в мешок, прежде чем персонаж понесёт их в столовую.")]
    public float carryCapacity = 5f;
}