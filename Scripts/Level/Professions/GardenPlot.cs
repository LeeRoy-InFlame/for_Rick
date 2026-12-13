using System;
using UnityEngine;

public enum GardenStage { Empty, Growing, Ready }
public enum GardenTask { None, Sow, Water, Harvest }

// Грядка: засеять → полить → ждать → собрать.
// Рост идёт только при достаточной влаге; на паузе всё замирает само.
public class GardenPlot : MonoBehaviour
{
    [SerializeField] private GardenSettings settings;
    [SerializeField] private GameClock clock;
    [SerializeField] private Transform soil;
    [SerializeField] private Transform workSpot;
    [SerializeField] private Transform[] sprouts;
    [SerializeField] private Transform[] fruits;
    [SerializeField] private Color drySoil = new Color(0.545f, 0.427f, 0.298f);
    [SerializeField] private Color wetSoil = new Color(0.243f, 0.173f, 0.110f);

    public GardenStage Stage { get; private set; } = GardenStage.Empty;
    public float Growth01 { get; private set; }
    public float Moisture { get; private set; }
    public GardenSettings Settings => settings;
    public bool IsReserved => reservedBy != null;
    public bool IsOccupied => worker != null;
    public GameCharacter Worker => worker;
    public Vector3 WorkPosition => workSpot != null ? workSpot.position : transform.position;
    public event Action Changed;

    public string StatusText => Stage switch
    {
        GardenStage.Empty => "пусто · нужно засеять",
        GardenStage.Ready => "урожай готов · нужно собрать",
        _ => $"рост {Mathf.RoundToInt(Growth01 * 100f)}% · влага {Mathf.RoundToInt(Moisture)}%"
    };

    private GameCharacter reservedBy;
    private GameCharacter worker;
    private MeshRenderer soilRenderer;
    private Vector3[] sproutScale;
    private Vector3[] sproutPos;
    private Vector3[] fruitScale;
    private float soilTop;
    private float dryHours;
    private bool waterNotified;

    private void Awake()
    {
        if (clock == null) clock = GameRefs.Clock;
        if (settings == null)
        {
            Debug.LogWarning($"{name}: не назначен GardenSettings, использую стандартные цифры.", this);
            settings = ScriptableObject.CreateInstance<GardenSettings>();
        }

        if (soil != null)
        {
            soilRenderer = soil.GetComponent<MeshRenderer>();
            soilTop = soil.position.y + soil.localScale.y * 0.5f;
        }

        int n = sprouts != null ? sprouts.Length : 0;
        sproutScale = new Vector3[n];
        sproutPos = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            if (sprouts[i] == null) continue;
            sproutScale[i] = sprouts[i].localScale;
            sproutPos[i] = sprouts[i].position;
        }

        int m = fruits != null ? fruits.Length : 0;
        fruitScale = new Vector3[m];
        for (int i = 0; i < m; i++)
            if (fruits[i] != null) fruitScale[i] = fruits[i].localScale;

        UpdateVisuals();
    }

    private void Update()
    {
        float dh = clock != null ? clock.DeltaHours : 0f;

        if (dh > 0f && Stage == GardenStage.Growing)
        {
            // Дождь поливает грядку сам — через единственный источник погоды.
            GameWeather weather = GameRefs.Weather;
            if (weather != null)
                Moisture = Mathf.Clamp(Moisture + weather.RainMoisturePerHour * dh, 0f, 100f);

            Moisture = Mathf.Max(0f, Moisture - settings.moistureDrainPerHour * dh);

            bool thirsty = Moisture <= settings.waterRequestThreshold;
            if (thirsty && !waterNotified)
            {
                waterNotified = true;
                GameToast.Show("Огород просит воды", NotificationType.Warning);
            }
            if (!thirsty) waterNotified = false;

            if (Moisture > settings.growMoistureThreshold)
            {
                dryHours = 0f;
                Growth01 = Mathf.Clamp01(Growth01 + dh / Mathf.Max(0.01f, settings.growHours));
                if (Growth01 >= 1f)
                {
                    Stage = GardenStage.Ready;
                    GameToast.Show("Урожай готов — можно собирать", NotificationType.Success);
                    Changed?.Invoke();
                }
            }
            else
            {
                dryHours += dh;
                if (settings.witheringEnabled && dryHours >= settings.witherAfterDryHours)
                {
                    Reset();
                    GameToast.Show("Огород засох", NotificationType.Danger);
                }
            }
        }

        UpdateVisuals();
    }

    // ---------- ЗАДАНИЯ ----------

    public GardenTask GetAvailableTask()
    {
        if (Stage == GardenStage.Empty) return GardenTask.Sow;
        if (Stage == GardenStage.Ready) return GardenTask.Harvest;
        if (Moisture <= settings.waterRequestThreshold) return GardenTask.Water;
        return GardenTask.None;
    }

    public string TaskName(GardenTask task) => task switch
    {
        GardenTask.Sow => "засеять",
        GardenTask.Water => "полить",
        GardenTask.Harvest => "собрать",
        _ => "ничего"
    };

    public void Sow()
    {
        Stage = GardenStage.Growing;
        Growth01 = 0f;
        Moisture = 0f;
        dryHours = 0f;
        waterNotified = false;
        GameToast.Show("Огород засеян — теперь нужна вода", NotificationType.Info);
        Changed?.Invoke();
    }

    public void Water()
    {
        Moisture = 100f;
        dryHours = 0f;
        waterNotified = false;
        GameToast.Show("Огород полит", NotificationType.Success);
        Changed?.Invoke();
    }

    public float Harvest()
    {
        float amount = settings.yieldFood;
        Reset();
        GameToast.Show($"Собрано {amount:0.#} еды", NotificationType.Success);
        return amount;
    }

    private void Reset()
    {
        Stage = GardenStage.Empty;
        Growth01 = 0f;
        Moisture = 0f;
        dryHours = 0f;
        waterNotified = false;
        Changed?.Invoke();
    }

    // ---------- РЕЗЕРВАЦИЯ (одно место) ----------

    public bool CanAssign(GameCharacter c) => reservedBy == null || reservedBy == c;

    public bool TryReserve(GameCharacter c)
    {
        if (!CanAssign(c)) return false;
        reservedBy = c;
        Changed?.Invoke();
        return true;
    }

    public void MarkArrived(GameCharacter c)
    {
        if (reservedBy != c) return;
        worker = c;
        Changed?.Invoke();
    }

    public void Release(GameCharacter c)
    {
        if (reservedBy != c) return;
        reservedBy = null;
        worker = null;
        Changed?.Invoke();
    }

    // ---------- ВИЗУАЛ ----------

    private void UpdateVisuals()
    {
        if (soilRenderer != null)
            soilRenderer.material.color = Color.Lerp(drySoil, wetSoil, Moisture / 100f);

        bool grown = Stage != GardenStage.Empty;
        float k = Mathf.Lerp(0.15f, 1f, Growth01);

        for (int i = 0; i < sproutScale.Length; i++)
        {
            if (sprouts[i] == null) continue;
            sprouts[i].gameObject.SetActive(grown);
            if (!grown) continue;

            Vector3 bs = sproutScale[i];
            sprouts[i].localScale = new Vector3(bs.x, bs.y * k, bs.z);
            sprouts[i].position = new Vector3(sproutPos[i].x, soilTop + bs.y * k, sproutPos[i].z);
        }

        bool ready = Stage == GardenStage.Ready;
        float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 4f);
        for (int i = 0; i < fruitScale.Length; i++)
        {
            if (fruits[i] == null) continue;
            fruits[i].gameObject.SetActive(ready);
            if (ready) fruits[i].localScale = fruitScale[i] * pulse;
        }
    }

    public void RestoreGarden(int stage, float growth, float moisture)
    {
        Stage = (GardenStage)Mathf.Clamp(stage, 0, 2);
        Growth01 = Mathf.Clamp01(growth);
        Moisture = Mathf.Clamp(moisture, 0f, 100f);
        dryHours = 0f;
        waterNotified = false;
        Changed?.Invoke();
    }
}