using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Столовая: запас еды, пункты сдачи, кухня с поваром и динамическая очередь.
// Места в очереди не расставляются руками — вычисляются от якоря и направления.
public class Canteen : MonoBehaviour
{
    [SerializeField] private Transform depositPoint;
    [SerializeField] private float initialFood = 8f;

    [Header("Пункты сдачи: по одному на персонажа")]
    [SerializeField] private Transform[] deliverySlots;

    [Header("Очередь за едой")]
    [Tooltip("Окно выдачи: здесь ест первый. Его forward — куда смотрят юниты; линия растёт назад.")]
    [SerializeField] private Transform servePoint;
    [Tooltip("Шаг между людьми в очереди. Не меньше двух радиусов агента плюс зазор.")]
    [SerializeField] private float queueSpacing = 1.1f;
    [SerializeField] private int queueCapacity = 6;

    [Header("Кухня")]
    [SerializeField] private Transform cookSpot;
    [SerializeField] private bool requireCook = true;
    [SerializeField] private bool autoStaff = true;
    [SerializeField] private float serveGraceHours = 0f;
    [SerializeField] private GameClock clock;

    public float FoodStock { get; private set; }
    public event Action Changed;

    public int Capacity => Mathf.Max(0, queueCapacity);
    public int EatersCount => frontEating ? 1 : 0;
    public int ReservedCount => Mathf.Max(0, queue.Count - (frontEating ? 1 : 0));
    public int FreeCount => Mathf.Max(0, Capacity - queue.Count);
    public bool HasFreeSeat => FreeCount > 0;
    public bool HasFood => FoodStock > 0.01f;
    public Vector3 DepositPosition => depositPoint != null ? depositPoint.position : transform.position;
    public Vector3 ServePosition => servePoint != null ? servePoint.position : DepositPosition;
    public bool HasCook => cookSlot != null && cookSlot.OccupiedCount > 0;
    public Vector3 CookPosition => cookSpot != null ? cookSpot.position : DepositPosition;

    public bool CanServe
    {
        get
        {
            if (!HasFood) return false;
            if (!requireCook || HasCook) return true;
            return serveGraceHours > 0f && clock != null && clock.TotalHours <= serveUntilHours;
        }
    }

    private SlotSet delivery;
    private SlotSet cookSlot;
    private readonly List<GameCharacter> queue = new List<GameCharacter>();
    private bool frontEating;
    private float serveUntilHours;
    private float staffTimer;
    private Vector3 lastAnchorPos;
    private Quaternion lastAnchorRot = Quaternion.identity;

    private void Awake()
    {
        if (clock == null) clock = GameRefs.Clock;
        FoodStock = Mathf.Max(0f, initialFood);

        delivery = SlotSet.FromTransforms(deliverySlots, DepositPosition);

        cookSlot = new SlotSet(cookSpot != null ? 1 : 0);
        if (cookSpot != null) cookSlot.SetSlot(0, cookSpot.position, cookSpot.GetComponent<Renderer>());
        else if (requireCook)
            Debug.LogWarning($"{name}: не назначен Cook Spot — кухня не сможет работать.", this);

        if (servePoint == null)
            Debug.LogWarning($"{name}: не назначен Serve Point — очередь будет строиться от точки сдачи.", this);

        delivery.Changed += RaiseChanged;
        cookSlot.Changed += RaiseChanged;

        if (delivery.Capacity == 0)
            Debug.LogWarning($"{name}: не назначены пункты сдачи (Delivery Slots).", this);

        lastAnchorPos = ServePosition;
        lastAnchorRot = servePoint != null ? servePoint.rotation : transform.rotation;
    }

    private void OnDestroy()
    {
        if (delivery != null) delivery.Changed -= RaiseChanged;
        if (cookSlot != null) cookSlot.Changed -= RaiseChanged;
    }

    private void RaiseChanged() => Changed?.Invoke();

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (delivery != null) delivery.TickVisuals(dt, 0.5f);
        if (cookSlot != null) cookSlot.TickVisuals(dt, 0.5f);

        if (HasCook && clock != null) serveUntilHours = clock.TotalHours + serveGraceHours;

        CheckAnchorMoved();

        staffTimer -= dt;
        if (staffTimer > 0f) return;
        staffTimer = 0.5f;
        TryAutoStaff();
    }

    // Здание передвинули или повернули — очередь перестраивается сама.
    // Пригодится, когда появится строительство.
    private void CheckAnchorMoved()
    {
        Vector3 a = ServePosition;
        Quaternion r = servePoint != null ? servePoint.rotation : transform.rotation;

        if ((a - lastAnchorPos).sqrMagnitude < 0.0025f && Quaternion.Angle(r, lastAnchorRot) < 1f) return;

        lastAnchorPos = a;
        lastAnchorRot = r;

        for (int i = 0; i < queue.Count; i++)
        {
            GameCharacter c = queue[i];
            if (c != null && c.Brain != null) c.Brain.OnFoodQueueAdvanced(i);
        }
    }

    private void TryAutoStaff()
    {
        if (!autoStaff || !requireCook || !HasFood) return;
        if (cookSlot == null || cookSlot.Capacity == 0) return;
        if (cookSlot.OccupiedCount > 0 || cookSlot.ReservedCount > 0) return;

        foreach (GameCharacter c in GameCharacter.All)
        {
            if (c == null || c.Profession != Profession.Cook) continue;
            if (c.Stats == null || c.Brain == null || c.Stats.IsUnconscious) continue;
            if (c.Brain.IsBusyWithOthers) continue;
            if (c.Brain.State != CharacterState.Idle) continue;

            c.Brain.AssignCook(this, CommandSource.Auto);
            break;
        }
    }

    // ---------- ГЕОМЕТРИЯ ОЧЕРЕДИ ----------

    private Vector3 LineDirection()
    {
        Vector3 d = servePoint != null ? -servePoint.forward : -transform.forward;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.back;
    }

    // ---------- КУХНЯ ----------

    public bool CanCook(GameCharacter c)
        => c != null && c.Profession == Profession.Cook && cookSlot != null && cookSlot.CanAssign(c);

    public int TryReserveCook(GameCharacter c) => cookSlot != null ? cookSlot.TryReserve(c) : -1;
    public void ReleaseCook(GameCharacter c) { if (cookSlot != null) cookSlot.Release(c); }
    public void MarkCookArrived(GameCharacter c) { if (cookSlot != null) cookSlot.MarkArrived(c); }

    // ---------- ЕДА ----------

    public void Deposit(float amount)
    {
        if (amount <= 0f) return;
        FoodStock += amount;
        Changed?.Invoke();
    }

    public float Consume(float wanted)
    {
        float taken = Mathf.Min(FoodStock, Mathf.Max(0f, wanted));
        if (taken <= 0f) return 0f;
        FoodStock -= taken;
        Changed?.Invoke();
        return taken;
    }

    // ---------- ОЧЕРЕДЬ ----------

    public int TryReserve(GameCharacter c)
    {
        if (c == null) return -1;
        int existing = queue.IndexOf(c);
        if (existing >= 0) return existing;
        if (queue.Count >= Capacity) return -1;
        queue.Add(c);
        Changed?.Invoke();
        return queue.Count - 1;
    }

    public void Release(GameCharacter c)
    {
        int idx = queue.IndexOf(c);
        if (idx < 0) return;

        queue.RemoveAt(idx);
        if (idx == 0) frontEating = false;

        for (int i = idx; i < queue.Count; i++)
        {
            GameCharacter behind = queue[i];
            if (behind != null && behind.Brain != null) behind.Brain.OnFoodQueueAdvanced(i);
        }
        Changed?.Invoke();
    }

    public void MarkArrived(GameCharacter c)
    {
        if (queue.Count > 0 && queue[0] == c && !frontEating)
        {
            frontEating = true;
            Changed?.Invoke();
        }
    }

    public int GetSeatIndex(GameCharacter c) => queue.IndexOf(c);
    public bool CanAssign(GameCharacter c) => c != null && (queue.Contains(c) || FreeCount > 0);

    // Место вычисляется, а не берётся из сцены. Прижимаем к NavMesh, чтобы не встать в стену.
    public Vector3 GetSeatPosition(int index)
    {
        if (index < 0) index = 0;
        Vector3 raw = ServePosition + LineDirection() * Mathf.Max(0.3f, queueSpacing) * index;
        return NavMesh.SamplePosition(raw, out NavMeshHit hit, 1.5f, NavMesh.AllAreas) ? hit.position : raw;
    }

    // ---------- ПУНКТЫ СДАЧИ ----------

    public int DeliverySlotCount => delivery != null ? delivery.Capacity : 0;
    public bool HasFreeDeliverySlot => delivery != null && delivery.HasFree;

    public bool CanDeliver(GameCharacter c)
        => delivery == null || delivery.Capacity == 0 || delivery.CanAssign(c);

    public bool TryReserveDelivery(GameCharacter c)
        => delivery == null || delivery.Capacity == 0 || delivery.TryReserve(c) >= 0;

    public void ReleaseDelivery(GameCharacter c) { if (delivery != null) delivery.Release(c); }

    public Vector3 GetDepositPositionFor(GameCharacter c)
        => delivery != null ? delivery.PositionFor(c, DepositPosition) : DepositPosition;

    // ---------- ВИЗУАЛ ОЧЕРЕДИ В РЕДАКТОРЕ ----------

    private void OnDrawGizmosSelected()
    {
        Vector3 anchor = servePoint != null ? servePoint.position
                       : depositPoint != null ? depositPoint.position : transform.position;
        Vector3 dir = LineDirection();
        float step = Mathf.Max(0.3f, queueSpacing);

        Gizmos.color = Color.yellow;
        for (int i = 0; i < Mathf.Max(1, queueCapacity); i++)
        {
            Vector3 p = anchor + dir * step * i;
            Gizmos.DrawWireSphere(p, 0.22f);
            if (i > 0) Gizmos.DrawLine(anchor + dir * step * (i - 1), p);
        }

        Gizmos.color = Color.green;
        Gizmos.DrawRay(anchor, -dir * 0.9f);   // куда смотрят юниты
    }

    public void RestoreFood(float value)
    {
        FoodStock = Mathf.Max(0f, value);
        Changed?.Invoke();
    }
}