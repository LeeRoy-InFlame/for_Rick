using UnityEngine;

// Визуальный цикл суток: интенсивность, цвет солнца,ambient и медленный ход светила.
[RequireComponent(typeof(Light))]
public class DayNightLight : MonoBehaviour
{
    [SerializeField] private GameClock clock;
    [SerializeField] private float dayIntensity = 1.15f;
    [SerializeField] private float nightIntensity = 0.28f;
    [SerializeField] private Color dayColor = new Color(1f, 0.96f, 0.88f);
    [SerializeField] private Color nightColor = new Color(0.45f, 0.55f, 0.85f);
    [SerializeField] private float dayAmbient = 1f;
    [SerializeField] private float nightAmbient = 0.35f;
    [SerializeField] private float transitionHours = 1f;
    [SerializeField] private bool rotateSun = true;

    private Light sun;
    private float sunPitch;

    private void Awake()
    {
        sun = GetComponent<Light>();
        if (clock == null) clock = FindFirstObjectByType<GameClock>();
        sunPitch = transform.eulerAngles.x;
    }

    private void Update()
    {
        if (clock == null) return;
        float t = clock.HourOfDay;

        float dawn = Mathf.InverseLerp(clock.DayStartHour - transitionHours, clock.DayStartHour + transitionHours, t);
        float dusk = 1f - Mathf.InverseLerp(clock.NightStartHour - transitionHours, clock.NightStartHour + transitionHours, t);
        float daylight = Mathf.Clamp01(Mathf.Min(dawn, dusk));

        sun.intensity = Mathf.Lerp(nightIntensity, dayIntensity, daylight);
        sun.color = Color.Lerp(nightColor, dayColor, daylight);
        RenderSettings.ambientIntensity = Mathf.Lerp(nightAmbient, dayAmbient, daylight);

        if (rotateSun)
            transform.rotation = Quaternion.Euler(sunPitch, (t / 24f) * 360f - 90f, 0f);
    }
}