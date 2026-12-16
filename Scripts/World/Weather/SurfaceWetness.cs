using System;
using System.Collections.Generic;
using UnityEngine;

// Влажность поверхностей: один скаляр 0..1 на весь мир.
// Список наружных материалов живёт в ассете — позиции зданий скрипту не важны.
// Правим свойства самого материала: инстансы не плодим, SRP Batcher цел.
public class SurfaceWetness : MonoBehaviour
{
    [SerializeField] private WetnessSettings settings;
    [SerializeField] private GameClock clock;

    [Header("Отладка (смотреть в Play, не редактировать)")]
    [SerializeField] private float dbgWetness;
    [SerializeField] private int dbgMaterialCount;

    public float Wetness01 { get; private set; }
    public event Action<float> WetnessChanged;

    private Material[] mat;
    private float[] drySmoothness;
    private Color[] dryColor;
    private float[] wetSmoothness;
    private float[] darken;
    private bool[] hasSmooth;
    private bool[] hasColor;
    private float applied = -1f;
    private bool captured;

    private void Awake()
    {
        if (clock == null) clock = GameRefs.Clock;
        if (settings == null)
        {
            Debug.LogWarning($"{name}: не назначен WetnessSettings — мокнуть нечему.", this);
            enabled = false;
            return;
        }
        Capture();
    }

    // Снимаем СУХИЕ значения прямо с материалов — авторить их руками не надо.
    private void Capture()
    {
        List<WetnessSettings.Entry> list = settings.surfaces;
        int n = list != null ? list.Count : 0;

        mat = new Material[n];
        drySmoothness = new float[n];
        dryColor = new Color[n];
        wetSmoothness = new float[n];
        darken = new float[n];
        hasSmooth = new bool[n];
        hasColor = new bool[n];

        int count = 0;
        for (int i = 0; i < n; i++)
        {
            WetnessSettings.Entry e = list[i];
            if (e == null || e.material == null) continue;

            mat[i] = e.material;
            hasSmooth[i] = e.material.HasProperty("_Smoothness");
            hasColor[i] = e.material.HasProperty("_BaseColor");
            drySmoothness[i] = hasSmooth[i] ? e.material.GetFloat("_Smoothness") : 0f;
            dryColor[i] = hasColor[i] ? e.material.GetColor("_BaseColor") : Color.white;
            wetSmoothness[i] = Mathf.Clamp01(e.wetSmoothness);
            darken[i] = Mathf.Clamp(e.darkenMul, 0.3f, 1f);
            count++;
        }

        captured = true;
        dbgMaterialCount = count;
        applied = -1f;
    }

    private void Update()
    {
        if (!captured) return;

        float dh = clock != null ? clock.DeltaHours : 0f;
        GameWeather weather = GameRefs.Weather;
        float target = weather != null ? weather.Intensity01 : 0f;

        if (dh > 0f)
        {
            float hours = target > Wetness01 ? settings.wetHours : settings.dryHours;
            Wetness01 = Mathf.MoveTowards(Wetness01, target, dh / Mathf.Max(0.01f, hours));
        }

        dbgWetness = Wetness01;

        // Работа только когда цифра реально ушла. В спокойном кадре — ноль.
        if (Mathf.Abs(Wetness01 - applied) > 0.002f) Apply(Wetness01);
    }

    private void Apply(float w)
    {
        applied = w;
        for (int i = 0; i < mat.Length; i++)
        {
            if (mat[i] == null) continue;

            if (hasSmooth[i])
                mat[i].SetFloat("_Smoothness", Mathf.Lerp(drySmoothness[i], wetSmoothness[i], w));

            if (hasColor[i])
            {
                float k = Mathf.Lerp(1f, darken[i], w);
                Color c = dryColor[i];
                mat[i].SetColor("_BaseColor", new Color(c.r * k, c.g * k, c.b * k, c.a));
            }
        }
        WetnessChanged?.Invoke(Wetness01);
    }

    // Обязательно возвращаем сухие значения — иначе материал останется мокрым навсегда.
    private void RestoreDry()
    {
        if (!captured) return;
        for (int i = 0; i < mat.Length; i++)
        {
            if (mat[i] == null) continue;
            if (hasSmooth[i]) mat[i].SetFloat("_Smoothness", drySmoothness[i]);
            if (hasColor[i]) mat[i].SetColor("_BaseColor", dryColor[i]);
        }
        applied = -1f;
    }

    private void OnDisable() => RestoreDry();
    private void OnApplicationQuit() => RestoreDry();

    // ---------------- СЕЙВ ----------------

    public void Restore(float wetness)
    {
        Wetness01 = Mathf.Clamp01(wetness);
        dbgWetness = Wetness01;
        Apply(Wetness01);
    }
}