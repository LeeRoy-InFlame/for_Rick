using UnityEngine;

public enum CharacterState
{
    Idle, Moving,
    GoingToWork, Working,
    GoingToSleep, Sleeping,
    GoingToEat, Eating,
    GoingToGarden, GardenWorking,
    Hauling, ReturningToWork,
    GoingToHelp, Carrying,
    AwaitingHelp, BeingCarried,
    Unconscious
}

public enum CommandSource { None, Player, Auto }

// Машина состояний. Приказ игрока защищён от авто-потребностей.
public class CharacterBrain : MonoBehaviour
{
    [SerializeField] private GameClock clock;

    [Header("Поза пострадавшего на плечах")]
    [SerializeField] private Vector3 carryAttachOffset = new Vector3(0f, 0.6f, 0f);
    [SerializeField] private Vector3 carryAttachEuler = new Vector3(0f, 90f, 0f);

    public CharacterState State { get; private set; } = CharacterState.Idle;
    public CommandSource Source { get; private set; } = CommandSource.None;
    public bool IsPlayerCommand => Source == CommandSource.Player;
    public float CarriedFood { get; private set; }
    public GardenTask CurrentGardenTask => gardenTask;

    public bool IsBusyWithOthers =>
        State == CharacterState.GoingToHelp || State == CharacterState.Carrying ||
        State == CharacterState.AwaitingHelp || State == CharacterState.BeingCarried;

    private GameCharacter character;
    private CharacterNeeds needs;
    private WorkPoint workPoint;
    private WorkPoint lastWorkPoint;
    private Shelter shelter;
    private Canteen canteen;
    private GardenPlot garden;
    private GardenTask gardenTask = GardenTask.None;
    private float gardenProgress;
    private GameCharacter helpVictim;
    private Shelter helpShelter;
    private Vector3? pendingDestination;

    private void Awake()
    {
        character = GetComponent<GameCharacter>();
        needs = GetComponent<CharacterNeeds>();
        if (clock == null) clock = FindFirstObjectByType<GameClock>();
        if (canteen == null) canteen = FindFirstObjectByType<Canteen>();
    }

    private void Start()
    {
        character.Motor.Arrived += OnArrived;
        character.Motor.BodyReady += OnBodyReady;
        character.Motor.MoveFailed += OnMoveFailed;
        character.Stats.PassedOut += OnPassedOut;
        if (character.Stats.IsUnconscious) State = CharacterState.Unconscious;
    }

    private void OnDestroy()
    {
        if (character != null)
        {
            character.Motor.Arrived -= OnArrived;
            character.Motor.BodyReady -= OnBodyReady;
            character.Motor.MoveFailed -= OnMoveFailed;
            character.Stats.PassedOut -= OnPassedOut;
        }
        if (workPoint != null) workPoint.Release(character);
        if (shelter != null) shelter.Release(character);
        if (canteen != null) { canteen.Release(character); canteen.ReleaseDelivery(character); }
        if (garden != null) garden.Release(character);
        ReleaseHelp(false);
    }

    // ---------- ПРИКАЗЫ ----------

    public void AssignMove(Vector3 point, CommandSource source = CommandSource.Player)
    {
        if (character.Stats.IsUnconscious) return;
        CancelCurrent();
        lastWorkPoint = null;
        State = CharacterState.Moving;
        Source = source;
        MoveBody(point);
    }

    public void AssignWork(WorkPoint point, CommandSource source = CommandSource.Player)
    {
        if (character.Stats.IsUnconscious || point == null) return;
        if (!point.CanAssign(character)) { GameToast.Show("Нет свободных мест на рабочей точке"); return; }

        CancelCurrent();
        int slot = point.TryReserve(character);
        if (slot < 0) { State = CharacterState.Idle; return; }

        workPoint = point;
        lastWorkPoint = point;
        State = CharacterState.GoingToWork;
        Source = source;
        MoveBody(point.GetSlotPosition(slot));
    }

    public void AssignSleep(Shelter target, CommandSource source = CommandSource.Player)
    {
        if (character.Stats.IsUnconscious || target == null) return;
        if (State == CharacterState.Sleeping || State == CharacterState.GoingToSleep) return;
        if (character.Stats.Stamina >= 99.99f) { GameToast.Show($"{character.DisplayName}: силы уже полные"); return; }
        if (!target.CanAssign(character)) { GameToast.Show("Нет свободных мест"); return; }

        CancelCurrent();
        int bed = target.TryReserve(character);
        if (bed < 0) { State = CharacterState.Idle; return; }

        shelter = target;
        State = CharacterState.GoingToSleep;
        Source = source;
        MoveBody(target.GetStandPoint(bed));
    }

    public void AssignEat(Canteen target, CommandSource source = CommandSource.Player)
    {
        if (character.Stats.IsUnconscious || target == null) return;
        if (State == CharacterState.Eating || State == CharacterState.GoingToEat) return;
        if (!target.HasFood) { GameToast.Show("В столовой нет еды"); return; }
        if (!target.CanAssign(character)) { GameToast.Show("В столовой нет свободных мест"); return; }

        CancelCurrent();
        int seat = target.TryReserve(character);
        if (seat < 0) { State = CharacterState.Idle; return; }

        canteen = target;
        State = CharacterState.GoingToEat;
        Source = source;
        MoveBody(target.GetSeatPosition(seat));
    }

    public void AssignGarden(GardenPlot plot, CommandSource source = CommandSource.Player)
    {
        if (character.Stats.IsUnconscious || plot == null) return;
        if (IsBusyWithOthers) { GameToast.Show($"{character.DisplayName} занят спасением"); return; }

        GardenTask task = plot.GetAvailableTask();
        if (task == GardenTask.None)
        {
            GameToast.Show($"Огород не требует работы: {plot.StatusText}");
            return;
        }
        if (!plot.CanAssign(character)) { GameToast.Show("Огород занят другим персонажем"); return; }

        CancelCurrent();
        if (!plot.TryReserve(character)) { State = CharacterState.Idle; return; }

        garden = plot;
        gardenTask = task;
        gardenProgress = 0f;
        State = CharacterState.GoingToGarden;
        Source = source;
        MoveBody(plot.WorkPosition);
        GameToast.Show($"{character.DisplayName} идёт {plot.TaskName(task)} огород");
    }

    public void AssignHaul(Canteen target, CommandSource source = CommandSource.Player)
    {
        if (character.Stats.IsUnconscious || target == null) return;
        if (IsBusyWithOthers) { GameToast.Show($"{character.DisplayName} занят спасением"); return; }
        if (State == CharacterState.Hauling) { GameToast.Show($"{character.DisplayName} уже несёт еду"); return; }
        if (CarriedFood <= 0.05f) { GameToast.Show($"{character.DisplayName}: мешок пуст"); return; }

        if (!target.TryReserveDelivery(character))
        {
            GameToast.Show("Пункт сдачи занят, подожди");
            return;
        }

        if (workPoint != null) workPoint.MarkAway(character);
        else CancelCurrent();

        canteen = target;
        character.Motor.SetCarrying(true);
        character.Stats.SetActivity(CharacterActivity.Working);
        State = CharacterState.Hauling;
        Source = source;
        MoveBody(target.GetDepositPositionFor(character));
        GameToast.Show($"{character.DisplayName} несёт {CarriedFood:0.#} еды");
    }

    public void AssignHelp(GameCharacter victim, Shelter target, CommandSource source = CommandSource.Player)
    {
        if (character.Stats.IsUnconscious || victim == null || target == null) return;
        if (victim == character) return;
        if (!victim.Stats.IsUnconscious) { GameToast.Show($"{victim.DisplayName} в сознании"); return; }
        if (victim.Brain.State == CharacterState.AwaitingHelp || victim.Brain.State == CharacterState.BeingCarried)
        { GameToast.Show("Этому уже помогают"); return; }
        if (!target.HasFreeBed && target.GetBedIndex(victim) < 0) { GameToast.Show("Нет свободных мест"); return; }

        CancelCurrent();
        int bed = target.TryReserve(victim);
        if (bed < 0) { GameToast.Show("Нет свободных мест"); State = CharacterState.Idle; return; }

        helpVictim = victim;
        helpShelter = target;
        victim.Brain.SetAwaitingHelp();
        State = CharacterState.GoingToHelp;
        Source = source;
        MoveBody(victim.transform.position);
    }

    public void StopAll(CommandSource source = CommandSource.Player)
    {
        if (character.Stats.IsUnconscious) return;
        CancelCurrent();
        lastWorkPoint = null;
    }

    public void AddCarried(float amount)
    {
        if (amount <= 0f) return;
        CarriedFood += amount;
    }

    // ---------- ЗАВЕРШЕНИЯ ----------

    // Задача кончилась — защита снята, потребности получают слово, потом возврат к работе.
    private void FinishTaskAndDecide()
    {
        Source = CommandSource.None;
        if (needs != null && needs.TryAutoAct()) return;
        TryResumeWork();
    }

    public void FinishEating(bool full)
    {
        if (canteen != null) canteen.Release(character);
        character.Stats.SetActivity(CharacterActivity.Awake);
        State = CharacterState.Idle;
        GameToast.Show(full ? $"{character.DisplayName} наелся" : $"{character.DisplayName}: еда закончилась",
            full ? NotificationType.Success : NotificationType.Warning);
        FinishTaskAndDecide();
    }

    private void CompleteGardenTask()
    {
        GardenPlot plot = garden;
        GardenTask task = gardenTask;
        garden = null;
        gardenTask = GardenTask.None;
        gardenProgress = 0f;

        float harvested = 0f;
        if (plot != null)
        {
            if (task == GardenTask.Sow) plot.Sow();
            else if (task == GardenTask.Water) plot.Water();
            else if (task == GardenTask.Harvest) harvested = plot.Harvest();
            plot.Release(character);
        }

        character.Stats.SetActivity(CharacterActivity.Awake);
        State = CharacterState.Idle;

        if (harvested > 0f)
        {
            AddCarried(harvested);
            if (canteen != null) { AssignHaul(canteen, CommandSource.Auto); return; }
        }
        FinishTaskAndDecide();
    }

    private void TryResumeWork()
    {
        if (lastWorkPoint == null || workPoint != null) return;
        if (needs == null || needs.Settings == null || !needs.Settings.returnToWorkAfterNeeds) return;
        if (character.Stats.IsUnconscious) return;
        if (!lastWorkPoint.CanAssign(character)) { lastWorkPoint = null; return; }
        AssignWork(lastWorkPoint, CommandSource.Auto);
    }

    // ---------- СОСТОЯНИЯ ПОСТРАДАВШЕГО ----------

    public void SetAwaitingHelp()
    {
        if (State == CharacterState.Unconscious) State = CharacterState.AwaitingHelp;
    }

    public void SetBeingCarried() => State = CharacterState.BeingCarried;

    public void ReturnToUnconscious()
    {
        if (State == CharacterState.AwaitingHelp || State == CharacterState.BeingCarried)
            State = CharacterState.Unconscious;
    }

    public void BeginSleepAfterDelivery(Shelter target)
    {
        shelter = target;
        State = CharacterState.Sleeping;
        character.Stats.SetActivity(CharacterActivity.Sleeping);
        character.Motor.LieDown(target.GetSleepPositionFor(character), target.GetSleepYawFor(character));
    }

    // ---------- ВНУТРЕННЕЕ ----------

    private void MoveBody(Vector3 dest)
    {
        if (character.Motor.IsBodyDown || character.Motor.IsClimbing) pendingDestination = dest;
        else character.Motor.MoveTo(dest);
    }

    private void OnBodyReady()
    {
        if (!pendingDestination.HasValue) return;
        Vector3 d = pendingDestination.Value;
        pendingDestination = null;
        character.Motor.MoveTo(d);
    }

    private void CancelCurrent()
    {
        pendingDestination = null;
        ReleaseHelp(true);

        if (shelter != null)
        {
            bool wasSleeping = State == CharacterState.Sleeping;
            Vector3 stand = shelter.GetStandPointFor(character);
            shelter.Release(character);
            shelter = null;
            if (wasSleeping) character.Motor.GetUp(stand);
        }

        if (workPoint != null) { workPoint.Release(character); workPoint = null; }
        if (canteen != null) { canteen.Release(character); canteen.ReleaseDelivery(character); }
        if (garden != null) { garden.Release(character); garden = null; }
        gardenTask = GardenTask.None;
        gardenProgress = 0f;

        character.Motor.SetCarrying(false);
        character.Motor.Stop();
        if (!character.Stats.IsUnconscious) character.Stats.SetActivity(CharacterActivity.Awake);
        State = CharacterState.Idle;
        Source = CommandSource.None;
        transform.localScale = Vector3.one;
    }

    private void OnArrived()
    {
        if (State == CharacterState.Moving) { State = CharacterState.Idle; Source = CommandSource.None; return; }

        if (State == CharacterState.GoingToWork && workPoint != null)
        {
            workPoint.MarkArrived(character);
            character.Stats.SetActivity(CharacterActivity.Working);
            State = CharacterState.Working;
            FaceTarget(workPoint.transform.position);
            return;
        }

        if (State == CharacterState.GoingToSleep && shelter != null)
        {
            shelter.MarkArrived(character);
            character.Stats.SetActivity(CharacterActivity.Sleeping);
            State = CharacterState.Sleeping;
            // Кровать говорит, где изголовье — тело ложится головой туда.
            character.Motor.LieDown(shelter.GetSleepPositionFor(character), shelter.GetSleepYawFor(character));
            return;
        }

        if (State == CharacterState.GoingToEat && canteen != null)
        {
            canteen.MarkArrived(character);
            character.Stats.SetActivity(CharacterActivity.Eating);
            State = CharacterState.Eating;
            FaceTarget(canteen.transform.position);
            return;
        }

        if (State == CharacterState.GoingToGarden && garden != null)
        {
            garden.MarkArrived(character);
            character.Stats.SetActivity(CharacterActivity.Working);
            State = CharacterState.GardenWorking;
            gardenProgress = 0f;
            FaceTarget(garden.transform.position);
            return;
        }

        if (State == CharacterState.Hauling && canteen != null)
        {
            canteen.Deposit(CarriedFood);
            canteen.ReleaseDelivery(character);
            EventLogUI.Add($"{character.DisplayName} сдал {CarriedFood:0.#} еды", NotificationType.Info);
            CarriedFood = 0f;
            character.Motor.SetCarrying(false);

            // Естественная пауза: сначала потребности, потом работа.
            if (needs != null && needs.TryAutoAct()) return;

            if (workPoint != null)
            {
                State = CharacterState.ReturningToWork;
                MoveBody(workPoint.GetSlotPositionFor(character));
            }
            else
            {
                character.Stats.SetActivity(CharacterActivity.Awake);
                State = CharacterState.Idle;
                FinishTaskAndDecide();
            }
            return;
        }

        if (State == CharacterState.ReturningToWork && workPoint != null)
        {
            workPoint.MarkArrived(character);
            character.Stats.SetActivity(CharacterActivity.Working);
            State = CharacterState.Working;
            FaceTarget(workPoint.transform.position);
            return;
        }

        if (State == CharacterState.GoingToHelp && helpVictim != null) { PickUpVictim(); return; }
        if (State == CharacterState.Carrying && helpVictim != null) DeliverVictim();
    }

    private void FaceTarget(Vector3 target)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
    }

    private void PickUpVictim()
    {
        helpVictim.Brain.SetBeingCarried();
        helpVictim.Motor.AttachTo(transform, carryAttachOffset, Quaternion.Euler(carryAttachEuler));

        character.Motor.SetCarrying(true);
        character.Stats.SetActivity(CharacterActivity.Working);
        State = CharacterState.Carrying;
        MoveBody(helpShelter.GetStandPointFor(helpVictim));
        GameToast.Show($"{character.DisplayName} несёт {helpVictim.DisplayName}");
    }

    private void DeliverVictim()
    {
        GameCharacter victim = helpVictim;
        Shelter target = helpShelter;
        helpVictim = null;
        helpShelter = null;
        character.Motor.SetCarrying(false);

        victim.Motor.Detach();
        target.MarkArrived(victim);
        victim.Brain.BeginSleepAfterDelivery(target);

        character.Stats.SetActivity(CharacterActivity.Awake);
        State = CharacterState.Idle;
        GameToast.Show($"{victim.DisplayName} доставлен в убежище", NotificationType.Success);
        FinishTaskAndDecide();
    }

    private void ReleaseHelp(bool dropBody)
    {
        character.Motor.SetCarrying(false);
        if (helpVictim == null) return;

        GameCharacter victim = helpVictim;
        Shelter target = helpShelter;
        helpVictim = null;
        helpShelter = null;

        if (dropBody && victim != null && victim.Brain != null && victim.Brain.State == CharacterState.BeingCarried)
        {
            victim.Motor.Detach();
            Vector3 p = transform.position + transform.right * 0.7f;
            victim.Motor.LieDown(new Vector3(p.x, transform.position.y - 1f, p.z), transform.eulerAngles.y);
            GameToast.Show($"{victim.DisplayName} снова на земле");
        }

        if (victim != null && victim.Brain != null) victim.Brain.ReturnToUnconscious();
        if (target != null && victim != null) target.Release(victim);
    }

    // До цели не добраться — снимаем резервации и честно говорим игроку.
    private void OnMoveFailed()
    {
        if (character.Stats.IsUnconscious) return;
        GameToast.Show($"{character.DisplayName}: не могу добраться до цели", NotificationType.Warning);
        CancelCurrent();
        lastWorkPoint = null;
    }

    private void OnPassedOut()
    {
        ReleaseHelp(true);
        if (workPoint != null) { workPoint.Release(character); workPoint = null; }
        if (shelter != null) { shelter.Release(character); shelter = null; }
        if (canteen != null) { canteen.Release(character); canteen.ReleaseDelivery(character); }
        if (garden != null) { garden.Release(character); garden = null; }
        gardenTask = GardenTask.None;
        State = CharacterState.Unconscious;
        Source = CommandSource.None;
        transform.localScale = Vector3.one;
    }

    private void Update()
    {
        if (State == CharacterState.Sleeping && character.Stats.Stamina >= 99.99f)
        {
            WakeFromSleep();
            return;
        }

        float dh = clock != null ? clock.DeltaHours : 0f;

        character.Motor.SetCarrying(CarriedFood > 0.05f || State == CharacterState.Carrying);

        if (State == CharacterState.GardenWorking && garden != null && dh > 0f)
        {
            float duration = Mathf.Max(0.01f, garden.Settings.DurationOf(gardenTask));
            gardenProgress += dh * Mathf.Max(0.1f, character.Stats.Efficiency) / duration;
            if (gardenProgress >= 1f) CompleteGardenTask();
        }

        bool bagFull = workPoint != null && CarriedFood >= workPoint.CarryCapacity;
        bool idleWithBag = State == CharacterState.Idle && Source == CommandSource.None && CarriedFood > 0.05f;
        if (canteen != null && ((State == CharacterState.Working && bagFull) || idleWithBag)
            && canteen.CanDeliver(character))
        {
            AssignHaul(canteen, Source == CommandSource.Player ? CommandSource.Player : CommandSource.Auto);
            return;
        }

        if (State != CharacterState.BeingCarried)
            transform.localScale = Vector3.one;
    }

    private void WakeFromSleep()
    {
        Vector3 stand = shelter != null ? shelter.GetStandPointFor(character) : transform.position - Vector3.up;
        if (shelter != null) { shelter.Release(character); shelter = null; }

        if (character.Stats.IsUnconscious) character.Stats.WakeUp();
        character.Stats.SetActivity(CharacterActivity.Awake);
        State = CharacterState.Idle;
        character.Motor.GetUp(stand);
        GameToast.Show($"{character.DisplayName}: сон завершён", NotificationType.Success);
        FinishTaskAndDecide();
    }
}