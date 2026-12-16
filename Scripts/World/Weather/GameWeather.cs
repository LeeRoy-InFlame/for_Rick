using System;
using UnityEngine;
using UnityEngine.InputSystem;

public enum WeatherState { Clear, Rain }

// Единственная погода проекта. Геймплейное время — только через GameClock.
// Дождь ГАРАНТИРОВАННО приходит по расписанию, без рулетки. F6 — форс для теста.
public class GameWeather : MonoBehaviour
{
    [SerializeField] private WeatherSettings settings;
    [SerializeField] private GameClock clock;
    [SerializeField] private bool forceHotkey = true;
    [SerializeField] private bool logDebug = false;

    [Header("Отладка (смотреть в Play, не редактировать)")]
    [SerializeField] private WeatherState dbgState;
    [SerializeField] private float dbgIntensity;
    [SerializeField] private float dbgHoursToRain;
    [SerializeField] private float dbgRainHoursLeft;

    public WeatherState State { get; private set; } = WeatherState.Clear;
    public float Intensity01 { get; private set; }
    public float RainHoursLeft { get; private set; }
    public float RollHoursLeft { get; private set; }

    public bool IsRaining => State == WeatherState.Rain;
    public float RainMoisturePerHour => IsRaining && settings != null
        ? settings.moisturePerHour * Intensity01 : 0f;

    public event Action Changed;
    public event Action<float> IntensityChanged;

    private float rainElapsed;
    private float rainTotal;

    private void Awake()
    {
        if (clock == null) clock = GameRefs.Clock;
        if (settings == null)
        {
            Debug.LogWarning($"{name}: не назначен WeatherSettings, использую стандартные цифры.", this);
            settings = ScriptableObject.CreateInstance<WeatherSettings>();
        }
        RollHoursLeft = Mathf.Max(0.1f, settings.firstRainDelayHours);
        SyncDebug();
    }

    private void Update()
    {
        if (forceHotkey)
        {
            Keyboard kb = Keyboard.current;
            if (kb != null && kb.f6Key.wasPressedThisFrame)
            {
                if (IsRaining) ForceClear(); else ForceRain();
            }
        }

        float dh = clock != null ? clock.DeltaHours : 0f;
        if (dh <= 0f) { SyncDebug(); return; }

        float fade = Mathf.Max(0.01f, settings.fadeHours);

        if (State == WeatherState.Clear)
        {
            SetIntensity(Mathf.MoveTowards(Intensity01, 0f, dh / fade));

            RollHoursLeft -= dh;
            if (RollHoursLeft <= 0f) BeginRain();   // гарантированно, без рулетки
        }
        else
        {
            rainElapsed += dh;
            RainHoursLeft = Mathf.Max(0f, rainTotal - rainElapsed);

            float target = rainElapsed < rainTotal - fade ? 1f : 0f;
            SetIntensity(Mathf.MoveTowards(Intensity01, target, dh / fade));

            if (rainElapsed >= rainTotal) EndRain();
        }

        SyncDebug();
    }

    // ---------- ФОРС ДЛЯ ТЕСТА / БУДУЩЕГО UI ----------

    public void ForceRain()
    {
        if (State == WeatherState.Rain) return;
        BeginRain();
    }

    public void ForceClear()
    {
        if (State == WeatherState.Clear) return;
        EndRain();
    }

    // ---------- МАШИНА СОСТОЯНИЙ ----------

    private void BeginRain()
    {
        State = WeatherState.Rain;
        rainTotal = UnityEngine.Random.Range(settings.minRainHours,
            Mathf.Max(settings.minRainHours, settings.maxRainHours));
        rainElapsed = 0f;
        RainHoursLeft = rainTotal;
        Changed?.Invoke();
        GameToast.Show("Пошёл дождь — огород поливается сам", NotificationType.Info);
        if (logDebug) Debug.Log($"[Weather] Дождь начался, длительность {rainTotal:0.0} ч.", this);
    }

    private void EndRain()
    {
        State = WeatherState.Clear;
        RainHoursLeft = 0f;
        RollHoursLeft = UnityEngine.Random.Range(settings.minGapHours,
            Mathf.Max(settings.minGapHours, settings.maxGapHours));
        Changed?.Invoke();
        GameToast.Show("Дождь закончился", NotificationType.Info);
        if (logDebug) Debug.Log($"[Weather] Дождь закончился, следующий через {RollHoursLeft:0.0} ч.", this);
    }

    private void SetIntensity(float value)
    {
        value = Mathf.Clamp01(value);
        if (Mathf.Abs(value - Intensity01) < 0.0001f) return;
        Intensity01 = value;
        IntensityChanged?.Invoke(Intensity01);
    }

    private void SyncDebug()
    {
        dbgState = State;
        dbgIntensity = Intensity01;
        dbgHoursToRain = Mathf.Max(0f, RollHoursLeft);
        dbgRainHoursLeft = RainHoursLeft;
    }

    // ---------------- СЕЙВ ----------------

    public void Restore(int state, float intensity, float hoursLeft, float rollLeft)
    {
        State = state == (int)WeatherState.Rain && hoursLeft > 0f
            ? WeatherState.Rain : WeatherState.Clear;
        Intensity01 = Mathf.Clamp01(intensity);
        RainHoursLeft = Mathf.Max(0f, hoursLeft);
        rainTotal = Mathf.Max(RainHoursLeft, Mathf.Max(0.01f, settings.fadeHours));
        rainElapsed = rainTotal - RainHoursLeft;
        RollHoursLeft = rollLeft > 0f ? rollLeft : Mathf.Max(0.1f, settings.firstRainDelayHours);
        Changed?.Invoke();
        IntensityChanged?.Invoke(Intensity01);
        SyncDebug();
    }
}