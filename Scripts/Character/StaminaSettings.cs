using UnityEngine;

// Все цифры про силы в одном месте. Крутятся в Inspector без кода.
[CreateAssetMenu(fileName = "StaminaSettings", menuName = "Rooftop/Stamina Settings")]
public class StaminaSettings : ScriptableObject
{
    [Header("Расход и восстановление (единиц за игровой час)")]
    public float awakeDrainPerHour = 3f;   // бодрствование
    public float workDrainPerHour = 5f;    // работа (заменяет расход бодрствования)
    public float sleepRecoverPerHour = 12f; // сон

    [Header("Пороги эффективности")]
    public float highThreshold = 50f;  // выше — 100%
    public float lowThreshold = 20f;   // выше — 80%, иначе 50%
    [Range(0f, 1f)] public float midEfficiency = 0.8f;
    [Range(0f, 1f)] public float lowEfficiency = 0.5f;

    [Header("Уведомления")]
    public float criticalThreshold = 20f; // порог «критической усталости»
}