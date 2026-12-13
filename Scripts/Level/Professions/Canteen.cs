using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Столовая: пункты сдачи, очередь за едой, повар и запас еды.
// Очередь — МАРШРУТ по NavMesh, огибает постройки сама.
public class Canteen : MonoBehaviour
{
    [SerializeField] private Transform depositPoint;
    [SerializeField] private float initialFood = 8f;

    [Header("Пункты сдачи: по одному на работника")]
    [SerializeField] private Transform[] deliverySlots;

    [Header("Очередь за едой")]
    [Tooltip("Якорь очереди. Место 0 — где стоит ПЕРВЫЙ ЕДОК. Его forward смотрит на прилавок.")]
    [SerializeField] private Transform servePoint;
    [SerializeField] private float queueSpacing = 1.1f;
    [SerializeField] private int queueCapacity = 6;
    [SerializeField] private float queueDetourExtra = 3f;
    [SerializeField] private float queueMinSpacing = 0.45f;
    [SerializeField] private float queueRefreshInterval = 0.5f;
    [SerializeField] private float queueLevelTolerance = 0.6f;

    [Header("Повар")]
    [Tooltip("Где повар стоит, когда мешает.")]
    [SerializeField] private Transform cookSpot;
    [Tooltip("Меш котла. Повар смотрит на него при помешивании.")]
    [SerializeField] private Transform cauldron;
    [Tooltip("Где повар стоит ЗА прилавком, когда берёт чашку. НЕ место едока!")]
    [SerializeField] private Transform serveStandPoint;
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
    public Vector3 CauldronPosition => cauldron != null ? cauldron.position : DepositPosition;
    public Transform CupSocket => cupSocket;
    public CupProp Cup => cup;
    public bool CupOnCounter => cup != null && cup.IsHome;

    // Место повара за прилавком. Если не назначено — отступаем от едока в сторону прилавка.
    public Vector3 ServeStandPosition => serveStandPoint != null
        ? serveStandPoint.position
        : ServePosition + (servePoint != null ? servePoint.forward : transform.forward) * 0.8f;

    [Header("Чашка")]
    [Tooltip("Точка на прилавке, где стоит чашка. Дом чашки.")]
    [SerializeField] private Transform cupSocket;
    [Tooltip("Сама чашка. Ребёнок точки Cup Socket, на ней висит CupProp.")]
    [SerializeField] private CupProp cup;

    public GameCharacter FrontEater => frontEating && queue.Count > 0 ? queue[0] : null;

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

    private GameCharacter lastServedEater;

    private NavMeshPath queuePath;
    private Vector3[] seatPositions;
    private Vector3[] prevSeats;
    private readonly Vector3[] cornerBuffer = new Vector3[32];
    private bool queueDirty = true;
    private float queueRefreshTimer;

    private void Awake()
    {
        queuePath = new NavMeshPath();

        if (clock == null) clock = GameRefs.Clock;
        FoodStock = Mathf.Max(0f, initialFood);

        delivery = SlotSet.FromTransforms(deliverySlots, DepositPosition);

        cookSlot = new SlotSet(cookSpot != null ? 1 : 0);
        if (cookSpot != null) cookSlot.SetSlot(0, cookSpot.position, cookSpot.GetComponent<Renderer>());
        else if (requireCook)
            Debug.LogWarning($"{name}: не назначен Cook Spot — кухня не сможет открыться.", this);

        if (servePoint == null)
            Debug.LogWarning($"{name}: не назначен Serve Point — очередь пойдёт от точки сдачи.", this);
        if (serveStandPoint == null)
            Debug.LogWarning($"{name}: не назначен Serve Stand Point — повар встанет по умолчанию за прилавком.", this);

        delivery.Changed += RaiseChanged;
        cookSlot.Changed += RaiseChanged;

        if (delivery.Capacity == 0)
            Debug.LogWarning($"{name}: не назначены пункты сдачи (Delivery Slots).", this);

        lastAnchorPos = ServePosition;
        lastAnchorRot = servePoint != null ? servePoint.rotation : transform.rotation;
        queueDirty = true;
    }

    private void OnEnable()
    {
        PlaceableBuilding.RegistryChanged += OnWorldChanged;
        queueDirty = true;
    }

    private void OnDisable()
    {
        PlaceableBuilding.RegistryChanged -= OnWorldChanged;
    }

    private void OnDestroy()
    {
        if (delivery != null) delivery.Changed -= RaiseChanged;
        if (cookSlot != null) cookSlot.Changed -= RaiseChanged;
    }

    private void OnWorldChanged() => queueDirty = true;

    private void RaiseChanged() => Changed?.Invoke();

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (delivery != null) delivery.TickVisuals(dt, 0.5f);
        if (cookSlot != null) cookSlot.TickVisuals(dt, 0.5f);

        if (HasCook && clock != null) serveUntilHours = clock.TotalHours + serveGraceHours;

        CheckAnchorMoved();

        queueRefreshTimer -= dt;
        if (queueDirty || queueRefreshTimer <= 0f)
        {
            RebuildQueue();
            queueRefreshTimer = Mathf.Max(0.1f, queueRefreshInterval);
            queueDirty = false;
        }

        staffTimer -= dt;
        if (staffTimer <= 0f)
        {
            staffTimer = 0.5f;
            TryAutoStaff();
        }

        TryStartServe();
    }

    // Выдача запускается ФАКТОМ: у прилавка новый первый едок. Никаких таймеров.
    private void TryStartServe()
    {
        GameCharacter front = FrontEater;
        if (front == null) { lastServedEater = null; return; }
        if (front == lastServedEater) return;

        GameCharacter cook = FindActiveCook();
        if (cook == null) return;

        lastServedEater = front;
        cook.Brain.AssignServe(this, front);
    }

    private GameCharacter FindActiveCook()
    {
        for (int i = 0; i < GameCharacter.All.Count; i++)
        {
            GameCharacter c = GameCharacter.All[i];
            if (c == null || c.Profession != Profession.Cook) continue;
            if (c.Stats == null || c.Brain == null) continue;
            if (c.Stats.IsUnconscious) continue;
            if (c.Brain.State == CharacterState.Cooking) return c;
        }
        return null;
    }

    private void CheckAnchorMoved()
    {
        Vector3 a = ServePosition;
        Quaternion r = servePoint != null ? servePoint.rotation : transform.rotation;

        if ((a - lastAnchorPos).sqrMagnitude < 0.0025f && Quaternion.Angle(r, lastAnchorRot) < 1f) return;

        lastAnchorPos = a;
        lastAnchorRot = r;
        queueDirty = true;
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

    private Vector3 LineDirection()
    {
        Vector3 d = servePoint != null ? -servePoint.forward : -transform.forward;
        d.y = 0f;
        return d.sqrMagnitude > 0.0001f ? d.normalized : Vector3.back;
    }

    // ---------- МАРШРУТ ОЧЕРЕДИ ----------

    private void RebuildQueue()
    {
        int n = Mathf.Max(1, Capacity);
        if (seatPositions == null || seatPositions.Length != n)
        {
            seatPositions = new Vector3[n];
            prevSeats = new Vector3[n];
        }
        Array.Copy(seatPositions, prevSeats, n);

        Vector3 start = ServePosition;
        Vector3 dir = LineDirection();
        float spacing = Mathf.Max(0.3f, queueSpacing);

        if (!NavMesh.SamplePosition(start, out NavMeshHit sh, 2f, NavMesh.AllAreas))
        {
            for (int i = 0; i < n; i++) seatPositions[i] = start;
            NotifyMoved();
            return;
        }
        start = sh.position;

        float need = spacing * (n - 1);
        Vector3 goal = start + dir * (need + Mathf.Max(0f, queueDetourExtra));
        if (NavMesh.SamplePosition(goal, out NavMeshHit gh, 3f, NavMesh.AllAreas) &&
            Mathf.Abs(gh.position.y - start.y) <= queueLevelTolerance)
            goal = gh.position;

        bool ok = NavMesh.CalculatePath(start, goal, NavMesh.AllAreas, queuePath);
        int count = ok ? queuePath.GetCornersNonAlloc(cornerBuffer) : 0;

        if (count < 2)
        {
            for (int i = 0; i < n; i++)
            {
                Vector3 raw = start + dir * spacing * i;
                seatPositions[i] = NavMesh.SamplePosition(raw, out NavMeshHit fh, 1.5f, NavMesh.AllAreas)
                    ? fh.position : raw;
            }
            NotifyMoved();
            return;
        }

        int usable = 1;
        for (int i = 1; i < count; i++)
        {
            if (Mathf.Abs(cornerBuffer[i].y - start.y) > queueLevelTolerance) break;
            usable = i + 1;
        }
        if (usable < 2) usable = 2;

        float total = 0f;
        for (int i = 1; i < usable; i++) total += Vector3.Distance(cornerBuffer[i - 1], cornerBuffer[i]);

        float step = spacing;
        if (n > 1 && total < need) step = Mathf.Max(queueMinSpacing, total / (n - 1));

        seatPositions[0] = start;

        int seg = 1;
        float segStart = 0f;
        float segLen = Vector3.Distance(cornerBuffer[0], cornerBuffer[1]);

        for (int i = 1; i < n; i++)
        {
            float want = step * i;
            while (seg < usable - 1 && segStart + segLen < want)
            {
                segStart += segLen;
                seg++;
                segLen = Vector3.Distance(cornerBuffer[seg - 1], cornerBuffer[seg]);
            }
            float t = segLen > 0.0001f ? Mathf.Clamp01((want - segStart) / segLen) : 1f;
            Vector3 p = Vector3.Lerp(cornerBuffer[seg - 1], cornerBuffer[seg], t);
            seatPositions[i] = NavMesh.SamplePosition(p, out NavMeshHit ph, 0.3f, NavMesh.AllAreas)
                ? ph.position : p;
        }

        NotifyMoved();
    }

    private void NotifyMoved()
    {
        for (int i = 0; i < queue.Count; i++)
        {
            GameCharacter c = queue[i];
            if (c == null || c.Brain == null) continue;
            if (i >= seatPositions.Length) continue;
            if ((seatPositions[i] - prevSeats[i]).sqrMagnitude < 0.01f) continue;
            c.Brain.OnFoodQueueAdvanced(i);
        }
    }

    // ---------- ПОВАР ----------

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
        if (c == lastServedEater) lastServedEater = null;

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

    public Vector3 GetSeatPosition(int index)
    {
        if (seatPositions == null || seatPositions.Length == 0) return ServePosition;
        return seatPositions[Mathf.Clamp(index, 0, seatPositions.Length - 1)];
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

    // ---------- ГИЗМО ----------

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        if (Application.isPlaying && seatPositions != null)
        {
            for (int i = 0; i < seatPositions.Length; i++)
            {
                Gizmos.DrawWireSphere(seatPositions[i], 0.22f);
                if (i > 0) Gizmos.DrawLine(seatPositions[i - 1], seatPositions[i]);
            }
        }

        // Едок — жёлтый, повар за прилавком — оранжевый, котёл — красный.
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(ServePosition, 0.26f);

        Gizmos.color = new Color(1f, 0.5f, 0f);
        Gizmos.DrawWireSphere(ServeStandPosition, 0.26f);
        Gizmos.DrawLine(ServeStandPosition, ServePosition);

        if (cookSpot != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(CookPosition, 0.26f);
            Gizmos.DrawLine(CookPosition, CauldronPosition);
        }

        // Дом чашки — голубой куб.
        if (cupSocket != null)
        {
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireCube(cupSocket.position, Vector3.one * 0.18f);
        }
    }

    [ContextMenu("Тест: чашка в руку повара")]
    private void TestCupToHand()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Только в Play Mode."); return; }
        if (cup == null) { Debug.LogWarning($"{name}: поле Cup не назначено.", this); return; }

        GameCharacter cook = null;
        for (int i = 0; i < GameCharacter.All.Count; i++)
        {
            GameCharacter c = GameCharacter.All[i];
            if (c != null && c.Profession == Profession.Cook) { cook = c; break; }
        }
        if (cook == null) { Debug.LogWarning($"{name}: нет персонажа с профессией Cook.", this); return; }

        CharacterHands hands = cook.GetComponentInChildren<CharacterHands>(true);
        if (hands == null) { Debug.LogWarning($"{cook.name}: нет компонента CharacterHands.", cook); return; }
        if (hands.LeftHand == null) { Debug.LogWarning($"{cook.name}: не назначен Left Hand.", cook); return; }

        cup.AttachTo(hands.LeftHand);
    }

    [ContextMenu("Тест: чашка домой")]
    private void TestCupHome()
    {
        if (!Application.isPlaying) { Debug.LogWarning("Только в Play Mode."); return; }
        if (cup == null) { Debug.LogWarning($"{name}: поле Cup не назначено.", this); return; }
        cup.ReturnHome();
    }

    public void RestoreFood(float value)
    {
        FoodStock = Mathf.Max(0f, value);
        Changed?.Invoke();
    }
}