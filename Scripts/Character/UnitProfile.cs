using UnityEngine;

// Все цифры юнита в одном ассете. Новый тип юнита = новый ассет, код не трогается.
[CreateAssetMenu(fileName = "UnitProfile", menuName = "Rooftop/Unit Profile")]
public class UnitProfile : ScriptableObject
{
    [Header("Отображение")]
    public string displayName = "Обычный";
    [TextArea] public string description = "";

    [Header("Силы (единиц за игровой час)")]
    public float awakeDrain = 3f;
    public float workDrain = 5f;
    public float sleepRecovery = 12f;
    [Tooltip("Восстановление в палатке. Медленнее сна.")]
    public float treatRecovery = 6f;
    [Tooltip("Расход еды на пациента в час.")]
    public float treatFoodPerHour = 2f;
    public float criticalStamina = 20f;
    public float emergencyStamina = 8f;

    [Header("Эффективность от сил")]
    public float highThreshold = 50f;
    public float lowThreshold = 20f;
    [Range(0f, 2f)] public float highEfficiency = 1f;
    [Range(0f, 2f)] public float midEfficiency = 0.8f;
    [Range(0f, 2f)] public float lowEfficiency = 0.5f;

    [Header("Сытость (единиц за игровой час)")]
    public float satietyAwakeDrain = 2f;
    public float satietyWorkDrain = 3f;
    public float satietySleepDrain = 1f;
    public float eatRestorePerHour = 30f;
    public float foodPerEatHour = 2f;
    public float criticalSatiety = 25f;
    public float emergencySatiety = 8f;

    [Header("Движение и груз")]
    public float moveSpeed = 2f;
    [Tooltip("Относительно своей же скорости ходьбы.")]
    [Range(0.2f, 1f)] public float loadedSpeedMul = 0.65f;
    [Tooltip("Относительно скорости, заданной лестницей.")]
    [Range(0.2f, 2f)] public float climbSpeedMul = 1f;
    public float carryCapacity = 5f;
}