using System;
using System.Collections.Generic;
using UnityEngine;

public enum CharacterState
{
    Idle, Moving,
    GoingToWork, Working,
    GoingToSleep, Sleeping,
    GoingToEat, Eating, WaitingFood,
    GoingToCook, Cooking,
    GoingToDoctor, Doctoring, Treating,
    GoingToGarden, GardenWorking,
    Hauling, ReturningToWork,
    GoingToHelp, Carrying,
    AwaitingHelp, BeingCarried,
    Unconscious
}

public enum CommandSource { None, Player, Auto }

// Ядро: движение, брони, отмена, политика возврата. Приказы — в CharacterBrain.Orders.cs.
public partial class CharacterBrain : MonoBehaviour
{
    [SerializeField] private GameClock clock;

    [Header("Поза пострадавшего на плечах")]
    [SerializeField] private Vector3 carryAttachOffset = new Vector3(0f, 0.6f, 0f);
    [SerializeField] private Vector3 carryAttachEuler = new Vector3(0f, 90f, 0f);

    [SerializeField] private float defaultCarryLimit = 5f;

    public float CarryLimit => self != null && self.Profile != null
    ? self.Profile.carryCapacity
    : defaultCarryLimit;
    // Единственный порог «мешок полон». Все проверки идут через него.
    public bool IsBagFull => CarriedFood >= CarryLimit - 0.001f;

    public CharacterState State { get; private set; } = CharacterState.Idle;
    public CommandSource Source { get; private set; } = CommandSource.None;
    public bool IsPlayerCommand => Source == CommandSource.Player;
    public float CarriedFood { get; private set; }
    public GardenTask CurrentGardenTask => gardenTask;

    public bool IsBusyWithOthers =>
        State == CharacterState.GoingToHelp || State == CharacterState.Carrying ||
        State == CharacterState.AwaitingHelp || State == CharacterState.BeingCarried;

    private GameCharacter self;
    private CharacterNeeds needs;
    private Canteen canteen;

    private bool destroying;
    private bool bagWaitNotified;

    // Рабочий слот живёт в ядре: разгрузка его СОХРАНЯЕТ, а возврат к работе — про него.
    private WorkPoint workSlot;
    private WorkPoint lastWorkPoint;

    private GardenTask gardenTask = GardenTask.None;
    private Vector3? pendingDestination;

    private readonly List<Booking> bookings = new List<Booking>();
    private Action onArrival;
    private Action<float> onTick;

    private sealed class Booking
    {
        public readonly Action release;
        public readonly bool survivesHaul;
        public Booking(Action release, bool survivesHaul)
        { this.release = release; this.survivesHaul = survivesHaul; }
    }

    private void Awake()
    {
        self = GetComponent<GameCharacter>();
        needs = GetComponent<CharacterNeeds>();
        if (clock == null) clock = GameRefs.Clock;
        if (canteen == null) canteen = GameRefs.Canteen;
    }

    private void Start()
    {
        self.Motor.Arrived += OnArrived;
        self.Motor.BodyReady += OnBodyReady;
        self.Motor.MoveFailed += OnMoveFailed;
        self.Stats.PassedOut += OnPassedOut;
        if (self.Stats.IsUnconscious) State = CharacterState.Unconscious;
    }

    private void OnDestroy()
    {
        destroying = true;
        if (self != null)
        {
            self.Motor.Arrived -= OnArrived;
            self.Motor.BodyReady -= OnBodyReady;
            self.Motor.MoveFailed -= OnMoveFailed;
            self.Stats.PassedOut -= OnPassedOut;
        }
        ReleaseBookings(false);
        ReleaseHelp(false);
    }

    // ---------- БРОНИ МЕСТ ----------

    private Booking Book(Action release, bool survivesHaul = false)
    {
        Booking b = new Booking(release, survivesHaul);
        bookings.Add(b);
        return b;
    }

    private void Unbook(Booking b) { if (b != null) bookings.Remove(b); }

    private void ReleaseBookings(bool keepPersistent)
    {
        for (int i = bookings.Count - 1; i >= 0; i--)
        {
            if (keepPersistent && bookings[i].survivesHaul) continue;
            bookings[i].release?.Invoke();
            bookings.RemoveAt(i);
        }
    }

    // ---------- ДВИЖЕНИЕ ----------

    private void MoveBody(Vector3 dest)
    {
        if (self.Motor.IsBodyDown || self.Motor.IsClimbing) pendingDestination = dest;
        else self.Motor.MoveTo(dest);
    }

    private void OnBodyReady()
    {
        if (!pendingDestination.HasValue) return;
        Vector3 d = pendingDestination.Value;
        pendingDestination = null;
        self.Motor.MoveTo(d);
    }

    private void OnArrived()
    {
        if (State == CharacterState.Moving)
        {
            State = CharacterState.Idle;
            Source = CommandSource.None;
            onArrival = null;
            return;
        }

        Action a = onArrival;
        onArrival = null;
        a?.Invoke();
    }

    private void FaceTarget(Vector3 target)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
    }

    public void AddCarried(float amount)
    {
        if (amount <= 0f) return;
        CarriedFood = Mathf.Min(CarryLimit, CarriedFood + amount);
    }

    // ---------- ОТМЕНА ----------

    private void CancelCurrent(bool keepPersistent = false)
    {
        pendingDestination = null;
        onArrival = null;
        onTick = null;

        ReleaseHelp(true);
        ReleaseBookings(keepPersistent);   // бронь сама вернёт тело, если персонаж лежал

        if (!keepPersistent) workSlot = null;
        gardenTask = GardenTask.None;

        self.Motor.SetCarrying(false);
        self.Motor.Stop();
        if (!self.Stats.IsUnconscious) self.Stats.SetActivity(CharacterActivity.Awake);
        State = CharacterState.Idle;
        Source = CommandSource.None;
        transform.localScale = Vector3.one;
    }

    // ---------- ЗАВЕРШЕНИЕ И ВОЗВРАТ ----------

    private void FinishTaskAndDecide()
    {
        Source = CommandSource.None;
        if (needs != null && needs.TryAutoAct()) return;
        TryResumeWork();
    }

    private void TryResumeWork()
    {
        if (lastWorkPoint == null || workSlot != null) return;
        if (needs == null || needs.Settings == null || !needs.Settings.returnToWorkAfterNeeds) return;
        if (self.Stats.IsUnconscious) return;
        if (!lastWorkPoint.CanAssign(self)) { lastWorkPoint = null; return; }
        AssignWork(lastWorkPoint, CommandSource.Auto);
    }

    private void WakeFromSleep()
    {
        if (self.Stats.IsUnconscious) self.Stats.WakeUp();
        CancelCurrent();   // бронь кровати сама поднимет тело на нужную точку
        GameToast.Show($"{self.DisplayName}: сон завершён", NotificationType.Success);
        FinishTaskAndDecide();
    }

    public void FinishEating(bool full)
    {
        GameToast.Show(full ? $"{self.DisplayName} наелся" : $"{self.DisplayName}: еда закончилась",
            full ? NotificationType.Success : NotificationType.Warning);
        CancelCurrent();
        FinishTaskAndDecide();
    }

    // ---------- СОБЫТИЯ ----------

    private void OnMoveFailed()
    {
        if (self.Stats.IsUnconscious) return;
        GameToast.Show($"{self.DisplayName}: не могу добраться до цели", NotificationType.Warning);
        CancelCurrent();
        lastWorkPoint = null;
    }

    private void OnPassedOut()
    {
        ReleaseHelp(true);
        onArrival = null;
        onTick = null;
        ReleaseBookings(false);
        workSlot = null;
        gardenTask = GardenTask.None;
        State = CharacterState.Unconscious;
        Source = CommandSource.None;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        float dh = clock != null ? clock.DeltaHours : 0f;

        onTick?.Invoke(dh);
        // Первый в очереди начинает есть, как только кухня открылась.
        if (State == CharacterState.WaitingFood && canteen != null &&
            canteen.GetSeatIndex(self) == 0 && canteen.CanServe)
        {
            canteen.MarkArrived(self);
            self.Stats.SetActivity(CharacterActivity.Eating);
            State = CharacterState.Eating;
            FaceTarget(canteen.ServePosition);
        }

        self.Motor.SetCarrying(CarriedFood > 0.05f || State == CharacterState.Carrying);

        bool bagFull = IsBagFull;
        bool idleWithBag = State == CharacterState.Idle && Source == CommandSource.None && CarriedFood > 0.05f;
        if (canteen != null && ((State == CharacterState.Working && bagFull) || idleWithBag)
            && canteen.CanDeliver(self))
        {
            AssignHaul(canteen, Source == CommandSource.Player ? CommandSource.Player : CommandSource.Auto);
            return;
        }

        if (bagFull && (State == CharacterState.Working || State == CharacterState.Idle) &&
    canteen != null && !canteen.CanDeliver(self))
        {
            if (!bagWaitNotified)
            {
                bagWaitNotified = true;
                GameToast.Show($"{self.DisplayName}: мешок полон, ждёт свободный пункт сдачи",
                    NotificationType.Warning);
            }
        }
        else bagWaitNotified = false;

        if (State != CharacterState.BeingCarried) transform.localScale = Vector3.one;
    }

    public WorkPoint CurrentWorkPoint => workSlot;
    public Canteen CurrentCanteen => canteen;

    public void PrepareForLoad()
    {
        CancelCurrent();
        lastWorkPoint = null;
        CarriedFood = 0f;
        gardenTask = GardenTask.None;
        State = CharacterState.Idle;
        Source = CommandSource.None;
    }

    public void RestoreCarried(float amount) => CarriedFood = Mathf.Max(0f, amount);

    public void RestoreUnconscious()
    {
        State = CharacterState.Unconscious;
        Source = CommandSource.None;
        self.Motor.SetKnockedOut(true);
    }
}