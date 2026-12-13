using UnityEngine;

[CreateAssetMenu(fileName = "NeedsSettings", menuName = "Rooftop/Needs Settings")]
public class NeedsSettings : ScriptableObject
{
    [Header("Сытость (100 = сыт, 0 = голод)")]
    public float satietyDrainAwake = 2f;
    public float satietyDrainWorking = 3f;
    public float satietyDrainSleeping = 1f;
    public float eatRestorePerHour = 30f;
    public float foodPerEatHour = 2f;
    public float criticalSatiety = 25f;

    [Header("Автоматика")]
    public bool autoEat = true;
    public bool autoSleep = true;
    public bool returnToWorkAfterNeeds = true;
    public float retryCooldownHours = 1f;
    [Tooltip("Сытость наполняется только анимацией питья из чашки, а не фактом подхода к прилавку.")]
    public bool eatRequiresCup = true;

    [Header("Приоритет приказов игрока")]
    [Tooltip("Авто-потребности не сбивают приказ игрока.")]
    public bool protectPlayerCommands = true;
    [Tooltip("Кроме аварии: если сытость/силы ниже порога — перебить приказ.")]
    public bool allowEmergencyOverride = true;
    public float emergencySatiety = 8f;
    public float emergencyStamina = 8f;
}