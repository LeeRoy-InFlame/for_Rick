using System;
using UnityEngine;

public class WorkPoint : MonoBehaviour
{
    [SerializeField] private WorkSettings settings;
    [SerializeField] private GameClock clock;

    public float TotalProduced { get; private set; }
    public int Capacity => slots != null ? slots.Capacity : 0;
    public float CarryCapacity => settings != null ? settings.carryCapacity : 5f;
    public event Action Changed;

    public int WorkersCount => slots != null ? slots.OccupiedCount : 0;
    public int ReservedCount => slots != null ? slots.ReservedCount : 0;
    public int FreeCount => slots != null ? slots.FreeCount : 0;
    public bool HasFreeSlot => slots != null && slots.HasFree;

    private SlotSet slots;
    private MeshRenderer rend;
    private Color baseColor;
    private Vector3 baseScale;

    private void Awake()
    {
        if (clock == null) clock = GameRefs.Clock;
        if (settings == null)
        {
            Debug.LogWarning($"{name}: не назначен WorkSettings, использую стандартные цифры.", this);
            settings = ScriptableObject.CreateInstance<WorkSettings>();
        }

        slots = SlotSet.Circle(settings.capacity, transform.position, settings.slotRadius, 0.1f);
        slots.Changed += RaiseChanged;

        rend = GetComponent<MeshRenderer>();
        if (rend != null) baseColor = rend.sharedMaterial.color;
        baseScale = transform.localScale;
    }

    private void OnDestroy() { if (slots != null) slots.Changed -= RaiseChanged; }
    private void RaiseChanged() => Changed?.Invoke();

    private void Update()
    {
        float dh = clock != null ? clock.DeltaHours : 0f;
        float efficiencySum = 0f;

        for (int i = 0; i < slots.Capacity; i++)
        {
            GameCharacter c = slots.OwnerAt(i);
            if (c == null || !slots.ArrivedAt(i) || c.Stats.IsUnconscious) continue;
            // Мешок полон — он не производит, а ждёт разгрузки. Не считаем его в сумму.
            if (c.Brain != null && c.Brain.IsBagFull) continue;

            float eff = c.Stats.Efficiency;
            efficiencySum += eff;
            if (dh > 0f && c.Brain != null)
                c.Brain.AddCarried(eff * settings.productionPerWorkerPerHour * dh);
        }

        if (dh > 0f && efficiencySum > 0f)
            TotalProduced += efficiencySum * settings.productionPerWorkerPerHour * dh;

        if (rend != null)
        {
            bool active = WorkersCount > 0;
            Color target = active ? Color.Lerp(baseColor, Color.white, 0.4f) : baseColor;
            rend.material.color = Color.Lerp(rend.material.color, target, Time.unscaledDeltaTime * 5f);
            float pulse = active ? 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
            transform.localScale = new Vector3(baseScale.x * pulse, baseScale.y, baseScale.z * pulse);
        }
    }

    public int TryReserve(GameCharacter c) => slots.TryReserve(c);
    public void Release(GameCharacter c) => slots.Release(c);
    public void MarkArrived(GameCharacter c) => slots.MarkArrived(c);
    public void MarkAway(GameCharacter c) => slots.MarkAway(c);
    public int GetSlotIndex(GameCharacter c) => slots.Index(c);
    public Vector3 GetSlotPosition(int index) => slots.PositionAt(index);
    public bool CanAssign(GameCharacter c) => slots.CanAssign(c);

    public Vector3 GetSlotPositionFor(GameCharacter c)
        => slots.PositionFor(c, c != null ? c.transform.position : transform.position);
    public void RestoreProduced(float value) { TotalProduced = Mathf.Max(0f, value); }

    public int TryReserveAt(int index, GameCharacter c) => slots.TryReserveAt(index, c);
}