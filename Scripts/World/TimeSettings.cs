using UnityEngine;

// Коробка с настройками времени. Цифры крутятся в Inspector, код не трогаем.
[CreateAssetMenu(fileName = "TimeSettings", menuName = "Rooftop/Time Settings")]
public class TimeSettings : ScriptableObject
{
    [Tooltip("Сколько реальных минут длится одни игровые сутки (24 часа).")]
    public float realMinutesPerDay = 6f;

    [Tooltip("Во сколько начинается день.")]
    public float dayStartHour = 6f;

    [Tooltip("Во сколько начинается ночь.")]
    public float nightStartHour = 22f;

    [Tooltip("Множитель быстрой скорости.")]
    public float fastMultiplier = 3f;

    [Tooltip("В котором часу начинается игра (День 1).")]
    public float startHour = 6f;
}