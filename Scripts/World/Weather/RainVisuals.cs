using UnityEngine;

// Визуал дождя: читает Intensity01 у GameWeather, сам ничего не решает.
// Брызги — самостоятельные системы, а не sub-emitter: работают всегда,
// даже если у крыши и площадки нет коллайдеров.
public class RainVisuals : MonoBehaviour
{
    [Header("Дождь")]
    [SerializeField] private ParticleSystem rain;
    [SerializeField] private float maxRainEmission = 600f;
    [Tooltip("Наклон дождя от вертикали, градусы.")]
    [SerializeField] private float windTilt = 8f;

    [Header("Брызги — по одной системе на поверхность")]
    [SerializeField] private ParticleSystem[] splashes;
    [SerializeField] private float maxSplashEmission = 250f;

    [Header("Звук")]
    [SerializeField] private AudioSource rainAudio;
    [SerializeField] private float maxVolume = 0.5f;
    [SerializeField] private AudioClip thunderClip;
    [SerializeField] private float thunderVolume = 0.7f;

    [Header("Молнии (ОТДЕЛЬНЫЙ свет, не тот, что крутит DayNightLight!)")]
    [SerializeField] private Light lightningLight;
    [SerializeField] private float flashesPerHour = 1.2f;
    [SerializeField] private float flashDuration = 0.14f;
    [SerializeField] private float flashPower = 2.5f;

    private GameClock clock;
    private float lastIntensity = -1f;
    private float lastTilt = float.NaN;
    private float flashTimer;
    private float flashLeft;
    private float thunderDelay = -1f;

    private void Awake()
    {
        clock = GameRefs.Clock;
        EnsurePlaying(rain);
        if (splashes != null)
            for (int i = 0; i < splashes.Length; i++) EnsurePlaying(splashes[i]);

        if (lightningLight != null) lightningLight.intensity = 0f;
        flashTimer = Random.Range(0.3f, 1.5f);
        lastIntensity = -1f;
    }

    private static void EnsurePlaying(ParticleSystem ps)
    {
        if (ps == null) return;
        var em = ps.emission;
        em.enabled = true;
        if (!ps.isPlaying) ps.Play();
    }

    private static void SetRate(ParticleSystem ps, float rate)
    {
        if (ps == null) return;
        var em = ps.emission;
        em.rateOverTime = rate;
    }

    private void Update()
    {
        GameWeather weather = GameRefs.Weather;
        float intensity = weather != null ? weather.Intensity01 : 0f;
        float dt = Time.unscaledDeltaTime;

        // Эмиссия — только когда цифра реально изменилась. Ноль работы в спокойном кадре.
        if (Mathf.Abs(intensity - lastIntensity) > 0.001f)
        {
            lastIntensity = intensity;
            SetRate(rain, intensity * maxRainEmission);
            if (splashes != null)
                for (int i = 0; i < splashes.Length; i++)
                    SetRate(splashes[i], intensity * maxSplashEmission);
        }

        if (rain != null && !Mathf.Approximately(windTilt, lastTilt))
        {
            lastTilt = windTilt;
            rain.transform.localRotation = Quaternion.Euler(90f + windTilt, 0f, 0f);
        }

        if (rainAudio != null && rainAudio.clip != null)
        {
            if (!rainAudio.isPlaying) rainAudio.Play();
            rainAudio.volume = Mathf.MoveTowards(rainAudio.volume, intensity * maxVolume, dt * 0.6f);
        }

        TickLightning(weather, intensity, dt);
    }

    private void TickLightning(GameWeather weather, float intensity, float dt)
    {
        if (lightningLight == null) return;

        if (thunderDelay >= 0f)
        {
            thunderDelay -= dt;
            if (thunderDelay < 0f && thunderClip != null && rainAudio != null)
                rainAudio.PlayOneShot(thunderClip, thunderVolume);
        }

        if (flashLeft > 0f)
        {
            flashLeft -= dt;
            float k = Mathf.Clamp01(flashLeft / Mathf.Max(0.01f, flashDuration));
            lightningLight.intensity = flashPower * k * k;
            if (flashLeft <= 0f) lightningLight.intensity = 0f;
            return;
        }

        float dh = clock != null ? clock.DeltaHours : 0f;
        if (weather == null || !weather.IsRaining || intensity < 0.55f || dh <= 0f) return;

        flashTimer -= dh * Mathf.Max(0f, flashesPerHour);
        if (flashTimer <= 0f)
        {
            flashTimer = Random.Range(0.5f, 1.8f);
            flashLeft = flashDuration;
            thunderDelay = Random.Range(0.25f, 1.1f);
        }
    }

    private void OnDisable()
    {
        SetRate(rain, 0f);
        if (splashes != null)
            for (int i = 0; i < splashes.Length; i++) SetRate(splashes[i], 0f);
        if (rainAudio != null) rainAudio.volume = 0f;
        if (lightningLight != null) lightningLight.intensity = 0f;
        lastIntensity = -1f;
    }
}