using System;
using UnityEngine;

// Убежище: кровати с резервацией. Изголовье = локальный +Z кровати.
public class Shelter : MonoBehaviour
{
    [SerializeField] private Transform[] beds;
    [SerializeField] private float approachDistance = 1.5f;

    [Header("Ориентация спящего (подгон под клип)")]
    [Tooltip("Разворот тела относительно изголовья. 0 или 180 — если ноги у подушки, переключи.")]
    [SerializeField] private float sleepYawOffset = 180f;
    [Tooltip("Сдвиг тела вдоль кровати в её локальных осях. Минус Z — ближе к ногам.")]
    [SerializeField] private Vector3 sleepLocalOffset = new Vector3(0f, 0f, -0.15f);

    public int Capacity => slots != null ? slots.Capacity : 0;
    public event Action Changed;

    public int OccupiedCount => slots != null ? slots.OccupiedCount : 0;
    public int ReservedCount => slots != null ? slots.ReservedCount : 0;
    public int FreeCount => slots != null ? slots.FreeCount : 0;
    public bool HasFreeBed => slots != null && slots.HasFree;

    private SlotSet slots;
    private Vector3[] sleepPosition;
    private float[] sleepYaw;

    private void Awake()
    {
        int n = beds != null ? beds.Length : 0;
        slots = new SlotSet(n);
        sleepPosition = new Vector3[n];
        sleepYaw = new float[n];
        slots.Changed += RaiseChanged;

        if (n == 0)
        {
            Debug.LogWarning($"{name}: не назначены кровати (Beds).", this);
            return;
        }

        for (int i = 0; i < n; i++)
        {
            Transform t = beds[i];
            if (t == null) continue;

            float halfH = t.localScale.y * 0.5f;
            float floorY = t.position.y - halfH;
            float topY = t.position.y + halfH;

            Vector3 stand = t.position - t.forward * approachDistance;
            Vector3 shift = t.TransformDirection(sleepLocalOffset);

            slots.SetSlot(i, new Vector3(stand.x, floorY, stand.z), t.GetComponent<MeshRenderer>());
            sleepPosition[i] = new Vector3(t.position.x + shift.x, topY, t.position.z + shift.z);
            sleepYaw[i] = t.eulerAngles.y + sleepYawOffset;
        }
    }

    private void OnDestroy() { if (slots != null) slots.Changed -= RaiseChanged; }
    private void RaiseChanged() => Changed?.Invoke();

    private void Update()
    {
        if (slots != null) slots.TickVisuals(Time.unscaledDeltaTime, 0.45f);
    }

    public int TryReserve(GameCharacter c) => slots.TryReserve(c);
    public void Release(GameCharacter c) => slots.Release(c);
    public void MarkArrived(GameCharacter c) => slots.MarkArrived(c);
    public int GetBedIndex(GameCharacter c) => slots.Index(c);
    public bool CanAssign(GameCharacter c) => slots.CanAssign(c);
    public Vector3 GetStandPoint(int index) => slots.PositionAt(index);

    public Vector3 GetStandPointFor(GameCharacter c)
        => slots.PositionFor(c, c != null ? c.transform.position - Vector3.up : transform.position);

    public Vector3 GetSleepPositionFor(GameCharacter c)
    {
        int i = slots.Index(c);
        if (i >= 0) return sleepPosition[i];
        return c != null ? c.transform.position - Vector3.up : transform.position;
    }

    public float GetSleepYawFor(GameCharacter c)
    {
        int i = slots.Index(c);
        if (i >= 0) return sleepYaw[i];
        return c != null ? c.transform.eulerAngles.y : transform.eulerAngles.y;
    }

    public int TryReserveAt(int index, GameCharacter c) => slots.TryReserveAt(index, c);
}