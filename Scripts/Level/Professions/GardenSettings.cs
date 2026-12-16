using UnityEngine;

[CreateAssetMenu(fileName = "GardenSettings", menuName = "Rooftop/Garden Settings")]
public class GardenSettings : ScriptableObject
{
    [Header("Длительность работ (игровые часы)")]
    public float sowHours = 0.5f;
    public float waterHours = 0.3f;
    public float harvestHours = 0.5f;

    [Header("Рост")]
    [Tooltip("Сколько игровых часов нужно при достаточной влаге.")]
    public float growHours = 8f;
    public float moistureDrainPerHour = 15f;
    [Tooltip("Ниже этой влаги рост останавливается.")]
    public float growMoistureThreshold = 20f;
    [Tooltip("Ниже этой влаги огород просит полив (запас времени до остановки).")]
    public float waterRequestThreshold = 40f;

    [Header("Урожай")]
    public float yieldFood = 4f;

    [Header("Увядание (по умолчанию выключено)")]
    public bool witheringEnabled = false;
    public float witherAfterDryHours = 12f;

    public float DurationOf(GardenTask task) => task switch
    {
        GardenTask.Sow => sowHours,
        GardenTask.Water => waterHours,
        GardenTask.Harvest => harvestHours,
        _ => 1f
    };
}