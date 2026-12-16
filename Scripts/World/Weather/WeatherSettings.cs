using UnityEngine;

[CreateAssetMenu(fileName = "WeatherSettings", menuName = "Rooftop/Weather Settings")]
public class WeatherSettings : ScriptableObject
{
    [Header("Первый дождь (гарантированно)")]
    [Tooltip("Через сколько игровых часов после старта пойдёт первый дождь. 3 ч ≈ 45 сек.")]
    public float firstRainDelayHours = 3f;

    [Header("Интервал между дождями (игровые часы)")]
    public float minGapHours = 8f;
    public float maxGapHours = 16f;

    [Header("Длительность дождя")]
    public float minRainHours = 1.5f;
    public float maxRainHours = 5f;
    [Tooltip("Плавный разгон и затухание интенсивности.")]
    public float fadeHours = 0.4f;

    [Header("Влияние на мир")]
    [Tooltip("Влага грядки в час при полной интенсивности.")]
    public float moisturePerHour = 45f;
}