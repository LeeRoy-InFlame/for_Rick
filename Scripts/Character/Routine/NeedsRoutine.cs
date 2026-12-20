using UnityEngine;

// Сценарии потребностей: поесть (очередь у столовой) и поспать (койка).
public class NeedsRoutine : MonoBehaviour
{
    [Header("Данные текущего задания (смотреть в Play)")]
    [SerializeField] private Canteen kitchen;

    private CharacterBrain brain;

    private void Awake()
    {
        brain = GetComponentInParent<CharacterBrain>();
        if (brain == null)
            Debug.LogWarning($"{name}: NeedsRoutine должен быть внутри персонажа с CharacterBrain.", this);
    }

    // Вся очередь смотрит на прилавок, а не на точку под ногами.
    private void FaceCounter(Canteen target)
    {
        if (target == null) return;
        if (target.CupSocket != null) brain.Face(target.CupSocket);
        else brain.FacePoint(target.ServePosition);
    }

    // ---------- ПОЕСТЬ ----------

    public void AssignEat(Canteen target, CommandSource source)
    {
        if (brain == null || target == null) return;
        GameCharacter u = brain.Unit;

        if (u.Stats.IsUnconscious) return;
        if (brain.State == CharacterState.Eating || brain.State == CharacterState.GoingToEat ||
            brain.State == CharacterState.WaitingFood) return;
        if (!target.HasFood) { GameToast.Show("В столовой нет еды"); return; }
        if (!target.CanServe) { GameToast.Show("Столовая закрыта: нужен повар"); return; }
        if (!target.CanAssign(u)) { GameToast.Show("В столовой нет свободных мест"); return; }

        brain.Cancel();
        int idx = target.TryReserve(u);
        if (idx < 0) { brain.SetState(CharacterState.Idle); return; }

        brain.Canteen = target;
        kitchen = target;
        brain.Book(() => target.Release(u));

        brain.SetSource(source);
        MoveToQueueSlot(target, idx);
        GameToast.Show(idx == 0 ? $"{u.DisplayName} идёт есть" : $"{u.DisplayName} встаёт в очередь за едой");
    }

    // Идти на своё место в очереди. Нулевое место — ест, остальные — ждут.
    private void MoveToQueueSlot(Canteen target, int idx)
    {
        GameCharacter u = brain.Unit;

        brain.SetState(CharacterState.GoingToEat);
        brain.Arrive(() =>
        {
            int i = target.GetSeatIndex(u);
            if (i == 0 && target.CanServe)
            {
                target.MarkArrived(u);
                brain.SetActivity(CharacterActivity.Eating);
                brain.SetState(CharacterState.Eating);
            }
            else
            {
                brain.SetState(CharacterState.WaitingFood);
            }
            FaceCounter(target);
        });
        brain.Move(target.GetSeatPosition(idx));
    }

    // Очередь сдвинулась — наш индекс изменился, идём на новое место.
    public void OnFoodQueueAdvanced(int newIndex)
    {
        if (brain == null) return;
        if (brain.Canteen == null) return;
        if (brain.State != CharacterState.WaitingFood && brain.State != CharacterState.GoingToEat) return;
        MoveToQueueSlot(brain.Canteen, newIndex);
    }

    // ---------- ПОСПАТЬ ----------

    public void AssignSleep(Shelter target, CommandSource source)
    {
        if (brain == null || target == null) return;
        GameCharacter u = brain.Unit;

        if (u.Stats.IsUnconscious) return;
        if (brain.State == CharacterState.Sleeping || brain.State == CharacterState.GoingToSleep) return;
        if (u.Stats.Stamina >= 99.99f) { GameToast.Show($"{u.DisplayName}: силы уже полные"); return; }
        if (!target.CanAssign(u)) { GameToast.Show("Нет свободных мест"); return; }

        brain.Cancel();
        int bed = target.TryReserve(u);
        if (bed < 0) { brain.SetState(CharacterState.Idle); return; }

        brain.Book(() =>
        {
            Vector3 stand = target.GetStandPointFor(u);
            bool wasSleeping = brain.State == CharacterState.Sleeping;
            target.Release(u);
            if (wasSleeping && !brain.Destroying) brain.Motor.GetUp(stand);
        });

        brain.SetState(CharacterState.GoingToSleep);
        brain.SetSource(source);
        brain.Arrive(() =>
        {
            target.MarkArrived(u);
            brain.SetActivity(CharacterActivity.Sleeping);
            brain.SetState(CharacterState.Sleeping);
            brain.Motor.LieDown(target.GetSleepPositionFor(u), target.GetSleepYawFor(u));
        });
        brain.Tick(dh =>
        {
            if (brain.State == CharacterState.Sleeping && u.Stats.Stamina >= 99.99f) brain.WakeUp();
        });
        brain.Move(target.GetStandPoint(bed));
    }

    // Прямое восстановление сна: койка уже забронирована загрузкой сейва.
    public void RestoreSleep(Shelter target)
    {
        if (brain == null || target == null) return;
        GameCharacter u = brain.Unit;

        brain.Cancel();
        brain.Book(() =>
        {
            Vector3 stand = target.GetStandPointFor(u);
            bool wasSleeping = brain.State == CharacterState.Sleeping;
            target.Release(u);
            if (wasSleeping && !brain.Destroying) brain.Motor.GetUp(stand);
        });

        brain.SetState(CharacterState.Sleeping);
        brain.SetSource(CommandSource.None);
        brain.SetActivity(CharacterActivity.Sleeping);
        brain.Motor.LieDown(target.GetSleepPositionFor(u), target.GetSleepYawFor(u));
        brain.Tick(dh =>
        {
            if (brain.State == CharacterState.Sleeping && u.Stats.Stamina >= 99.99f) brain.WakeUp();
        });
    }
}