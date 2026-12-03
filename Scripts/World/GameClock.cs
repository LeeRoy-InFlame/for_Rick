using UnityEngine;

// Единственные часы проекта.
// Все будущие системы (силы, работа, сон) берут время отсюда и сами время не считают.
public class GameClock : MonoBehaviour
{
    [SerializeField] private TimeSettings settings;

    public float TotalHours { get; private set; }  // игровых часов с начала игры
    public float DeltaHours { get; private set; }  // игровых часов за последний кадр (0 на паузе)

    public bool IsPaused { get; private set; }
    public bool IsFast { get; private set; }

    public int Day => Mathf.FloorToInt(TotalHours / 24f) + 1;
    public float HourOfDay => TotalHours % 24f;
    public int Hour => Mathf.FloorToInt(HourOfDay);
    public int Minute => Mathf.FloorToInt((HourOfDay - Hour) * 60f);

    public bool IsDay => HourOfDay >= settings.dayStartHour && HourOfDay < settings.nightStartHour;

    public float FastMultiplier => settings.fastMultiplier;
    public float DayStartHour => settings.dayStartHour;
    public float NightStartHour => settings.nightStartHour;

    // 0 на паузе, 1 обычно, ×3 на ускорении
    public float SpeedMultiplier => IsPaused ? 0f : (IsFast ? settings.fastMultiplier : 1f);

    // 24 игровых часа за 6 реальных минут → 1 игровой час = 15 реальных секунд
    private float HoursPerRealSecond => 24f / (settings.realMinutesPerDay * 60f);

    private void Awake()
    {
        if (settings == null)
        {
            Debug.LogError("GameClock: не назначен TimeSettings! Перетащи файл настроек в поле Settings.");
            enabled = false;
            return;
        }
        TotalHours = settings.startHour;
    }

    private void Update()
    {
        // Time.deltaTime — сколько реальных секунд прошло с прошлого кадра.
        // Превращаем их в игровые часы и прибавляем к общему счётчику.
        DeltaHours = Time.deltaTime * HoursPerRealSecond * SpeedMultiplier;
        TotalHours += DeltaHours;
    }

    public void TogglePause() => IsPaused = !IsPaused;
    public void SetPaused(bool value) => IsPaused = value;
    public void ToggleSpeed() => IsFast = !IsFast;

    public string GetTimeString() => $"{Hour:00}:{Minute:00}";

    public void RestoreHours(float hours) { TotalHours = Mathf.Max(0f, hours); }

    public void RestoreSpeed(bool paused, bool fast)
    {
        if (IsPaused != paused) TogglePause();
        if (IsFast != fast) ToggleSpeed();
    }
}