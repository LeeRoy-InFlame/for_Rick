using UnityEngine;

// Приказы персонажа. Каждый метод сам бронирует место, сам описывает прибытие и работу.
public partial class CharacterBrain
{
    public void AssignMove(Vector3 point, CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious) return;
        CancelCurrent();
        lastWorkPoint = null;
        State = CharacterState.Moving;
        Source = source;
        MoveBody(point);
    }

    public void StopAll(CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious) return;
        CancelCurrent();
        lastWorkPoint = null;
    }

    public void AssignWork(WorkPoint point, CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious || point == null) return;
        if (!point.CanAssign(self)) { GameToast.Show("Нет свободных мест на рабочей точке"); return; }

        CancelCurrent();
        int slot = point.TryReserve(self);
        if (slot < 0) { State = CharacterState.Idle; return; }

        workSlot = point;
        lastWorkPoint = point;
        Book(() => point.Release(self), survivesHaul: true);

        State = CharacterState.GoingToWork;
        Source = source;
        onArrival = () =>
        {
            point.MarkArrived(self);
            self.Stats.SetActivity(CharacterActivity.Working);
            State = CharacterState.Working;
            FaceTarget(point.transform.position);
        };
        MoveBody(point.GetSlotPosition(slot));
    }

    public void AssignSleep(Shelter target, CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious || target == null) return;
        if (State == CharacterState.Sleeping || State == CharacterState.GoingToSleep) return;
        if (self.Stats.Stamina >= 99.99f) { GameToast.Show($"{self.DisplayName}: силы уже полные"); return; }
        if (!target.CanAssign(self)) { GameToast.Show("Нет свободных мест"); return; }

        CancelCurrent();
        int bed = target.TryReserve(self);
        if (bed < 0) { State = CharacterState.Idle; return; }

        Book(() =>
        {
            Vector3 stand = target.GetStandPointFor(self);
            bool wasSleeping = State == CharacterState.Sleeping;
            target.Release(self);
            if (wasSleeping && !destroying) self.Motor.GetUp(stand);
        });

        State = CharacterState.GoingToSleep;
        Source = source;
        onArrival = () =>
        {
            target.MarkArrived(self);
            self.Stats.SetActivity(CharacterActivity.Sleeping);
            State = CharacterState.Sleeping;
            self.Motor.LieDown(target.GetSleepPositionFor(self), target.GetSleepYawFor(self));
        };
        onTick = dh =>
        {
            if (State == CharacterState.Sleeping && self.Stats.Stamina >= 99.99f) WakeFromSleep();
        };
        MoveBody(target.GetStandPoint(bed));
    }

    public void AssignEat(Canteen target, CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious || target == null) return;
        if (State == CharacterState.Eating || State == CharacterState.GoingToEat ||
            State == CharacterState.WaitingFood) return;
        if (!target.HasFood) { GameToast.Show("В столовой нет еды"); return; }
        if (!target.CanServe) { GameToast.Show("Столовая закрыта: нужен повар"); return; }
        if (!target.CanAssign(self)) { GameToast.Show("В столовой нет свободных мест"); return; }

        CancelCurrent();
        int idx = target.TryReserve(self);
        if (idx < 0) { State = CharacterState.Idle; return; }

        canteen = target;
        Book(() => target.Release(self));

        Source = source;
        MoveToQueueSlot(target, idx);
        GameToast.Show(idx == 0 ? $"{self.DisplayName} идёт есть" : $"{self.DisplayName} встаёт в очередь за едой");
    }

    // Идти на своё место в очереди. Нулевое место — ест, остальные — ждут.
    private void MoveToQueueSlot(Canteen target, int idx)
    {
        State = CharacterState.GoingToEat;
        onArrival = () =>
        {
            int i = target.GetSeatIndex(self);
            if (i == 0 && target.CanServe)
            {
                target.MarkArrived(self);
                self.Stats.SetActivity(CharacterActivity.Eating);
                State = CharacterState.Eating;
            }
            else
            {
                State = CharacterState.WaitingFood;
            }
            FaceTarget(target.ServePosition);
        };
        MoveBody(target.GetSeatPosition(idx));
    }

    // Очередь сдвинулась — наш индекс изменился, идём на новое место.
    public void OnFoodQueueAdvanced(int newIndex)
    {
        if (canteen == null) return;
        if (State != CharacterState.WaitingFood && State != CharacterState.GoingToEat) return;
        MoveToQueueSlot(canteen, newIndex);
    }

    public void AssignGarden(GardenPlot plot, CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious || plot == null) return;
        if (IsBusyWithOthers) { GameToast.Show($"{self.DisplayName} занят спасением"); return; }

        GardenTask task = plot.GetAvailableTask();
        if (task == GardenTask.None)
        {
            GameToast.Show($"Огород не требует работы: {plot.StatusText}");
            return;
        }
        if (!plot.CanAssign(self)) { GameToast.Show("Огород занят другим персонажем"); return; }

        CancelCurrent();
        if (!plot.TryReserve(self)) { State = CharacterState.Idle; return; }

        Booking booking = Book(() => plot.Release(self));
        gardenTask = task;
        float progress = 0f;

        State = CharacterState.GoingToGarden;
        Source = source;
        onArrival = () =>
        {
            plot.MarkArrived(self);
            self.Stats.SetActivity(CharacterActivity.Working);
            State = CharacterState.GardenWorking;
            FaceTarget(plot.transform.position);
        };
        onTick = dh =>
        {
            if (State != CharacterState.GardenWorking || dh <= 0f) return;
            float duration = Mathf.Max(0.01f, plot.Settings.DurationOf(task));
            progress += dh * Mathf.Max(0.1f, self.Stats.Efficiency) / duration;
            if (progress >= 1f) CompleteGarden(plot, task, booking);
        };
        MoveBody(plot.WorkPosition);
        GameToast.Show($"{self.DisplayName} идёт {plot.TaskName(task)} огород");
    }

    private void CompleteGarden(GardenPlot plot, GardenTask task, Booking booking)
    {
        float harvested = 0f;
        if (task == GardenTask.Sow) plot.Sow();
        else if (task == GardenTask.Water) plot.Water();
        else if (task == GardenTask.Harvest) harvested = plot.Harvest();

        plot.Release(self);
        Unbook(booking);

        gardenTask = GardenTask.None;
        onArrival = null;
        onTick = null;
        self.Stats.SetActivity(CharacterActivity.Awake);
        State = CharacterState.Idle;

        if (harvested > 0f)
        {
            AddCarried(harvested);
            if (canteen != null) { AssignHaul(canteen, CommandSource.Auto); return; }
        }
        FinishTaskAndDecide();
    }

    public void AssignHaul(Canteen target, CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious || target == null) return;
        if (IsBusyWithOthers) { GameToast.Show($"{self.DisplayName} занят спасением"); return; }
        if (State == CharacterState.Hauling) { GameToast.Show($"{self.DisplayName} уже несёт еду"); return; }
        if (CarriedFood <= 0.05f) { GameToast.Show($"{self.DisplayName}: мешок пуст"); return; }
        if (!target.TryReserveDelivery(self)) { GameToast.Show("Пункт сдачи занят, подожди"); return; }

        // Рабочий слот СОХРАНЯЕМ — после сдачи персонаж вернётся на своё место.
        bool returnToWork = workSlot != null;
        if (returnToWork) workSlot.MarkAway(self);

        CancelCurrent(keepPersistent: returnToWork);
        Booking delivery = Book(() => target.ReleaseDelivery(self));

        canteen = target;
        self.Motor.SetCarrying(true);
        self.Stats.SetActivity(CharacterActivity.Working);
        State = CharacterState.Hauling;
        Source = source;

        onArrival = () =>
        {
            target.Deposit(CarriedFood);
            EventLogUI.Add($"{self.DisplayName} сдал {CarriedFood:0.#} еды", NotificationType.Info);
            CarriedFood = 0f;
            self.Motor.SetCarrying(false);
            target.ReleaseDelivery(self);
            Unbook(delivery);

            // Естественная пауза: сначала потребности, потом работа.
            if (needs != null && needs.TryAutoAct()) return;

            if (workSlot != null)
            {
                WorkPoint wp = workSlot;
                State = CharacterState.ReturningToWork;
                onArrival = () =>
                {
                    wp.MarkArrived(self);
                    self.Stats.SetActivity(CharacterActivity.Working);
                    State = CharacterState.Working;
                    FaceTarget(wp.transform.position);
                };
                MoveBody(wp.GetSlotPositionFor(self));
            }
            else
            {
                self.Stats.SetActivity(CharacterActivity.Awake);
                State = CharacterState.Idle;
                FinishTaskAndDecide();
            }
        };

        MoveBody(target.GetDepositPositionFor(self));
        GameToast.Show($"{self.DisplayName} несёт {CarriedFood:0.#} еды");
    }

    public void AssignCook(Canteen target, CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious || target == null) return;
        if (IsBusyWithOthers) { GameToast.Show($"{self.DisplayName} занят спасением"); return; }
        if (self.Profession != Profession.Cook) { GameToast.Show($"{self.DisplayName} не повар"); return; }
        if (State == CharacterState.Cooking || State == CharacterState.GoingToCook) return;
        if (!target.CanCook(self)) { GameToast.Show("Кухня уже занята поваром"); return; }

        CancelCurrent();
        int slot = target.TryReserveCook(self);
        if (slot < 0) { State = CharacterState.Idle; return; }

        Book(() => target.ReleaseCook(self));

        State = CharacterState.GoingToCook;
        Source = source;
        onArrival = () =>
        {
            target.MarkCookArrived(self);
            self.Stats.SetActivity(CharacterActivity.Cooking);
            State = CharacterState.Cooking;
            FaceTarget(target.DepositPosition);
        };
        MoveBody(target.CookPosition);
        GameToast.Show($"{self.DisplayName} встал к котлу");
    }

    public void AssignDoctor(MedTent target, CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious || target == null) return;
        if (IsBusyWithOthers) { GameToast.Show($"{self.DisplayName} занят спасением"); return; }
        if (self.Profession != Profession.Doctor) { GameToast.Show($"{self.DisplayName} не врач"); return; }
        if (State == CharacterState.Doctoring || State == CharacterState.GoingToDoctor) return;
        if (!target.CanDoctor(self)) { GameToast.Show("Место врача уже занято"); return; }

        CancelCurrent();
        int slot = target.TryReserveDoctor(self);
        if (slot < 0) { State = CharacterState.Idle; return; }

        Book(() => target.ReleaseDoctor(self));

        State = CharacterState.GoingToDoctor;
        Source = source;
        onArrival = () =>
        {
            target.MarkDoctorArrived(self);
            self.Stats.SetActivity(CharacterActivity.Working);
            State = CharacterState.Doctoring;
            FaceTarget(target.GetStandPointFor(self));
        };
        MoveBody(target.DoctorPosition);
        GameToast.Show($"{self.DisplayName} заступил в палатку");
    }

    // Прямое восстановление сна: койка уже забронирована и помечена как занятая.
    public void RestoreSleep(Shelter target)
    {
        CancelCurrent();
        Book(() =>
        {
            Vector3 stand = target.GetStandPointFor(self);
            bool wasSleeping = State == CharacterState.Sleeping;
            target.Release(self);
            if (wasSleeping && !destroying) self.Motor.GetUp(stand);
        });

        State = CharacterState.Sleeping;
        Source = CommandSource.None;
        self.Stats.SetActivity(CharacterActivity.Sleeping);
        self.Motor.LieDown(target.GetSleepPositionFor(self), target.GetSleepYawFor(self));
        onTick = dh =>
        {
            if (State == CharacterState.Sleeping && self.Stats.Stamina >= 99.99f) WakeFromSleep();
        };
    }
}