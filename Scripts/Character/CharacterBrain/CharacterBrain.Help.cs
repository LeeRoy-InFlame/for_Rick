using UnityEngine;

// Спасение: подход к упавшему, переноска в палатку, доставка. Всё на нижнем уровне, без лестниц.
public partial class CharacterBrain
{
    private GameCharacter helpVictim;
    private MedTent helpTent;

    public void AssignHelp(GameCharacter victim, MedTent target, CommandSource source = CommandSource.Player)
    {
        if (self.Stats.IsUnconscious || victim == null || target == null) return;
        if (victim == self) return;
        if (!victim.Stats.IsUnconscious) { GameToast.Show($"{victim.DisplayName} в сознании"); return; }
        if (victim.Brain.State == CharacterState.AwaitingHelp || victim.Brain.State == CharacterState.BeingCarried ||
            victim.Brain.State == CharacterState.Treating)
        { GameToast.Show("Этому уже помогают"); return; }
        if (!target.CanAcceptPatient(victim)) { GameToast.Show("В палатке нет свободных коек"); return; }

        CancelCurrent();
        int cot = target.TryReservePatient(victim);
        if (cot < 0) { GameToast.Show("В палатке нет свободных коек"); State = CharacterState.Idle; return; }

        helpVictim = victim;
        helpTent = target;
        victim.Brain.SetAwaitingHelp();

        State = CharacterState.GoingToHelp;
        Source = source;
        onArrival = PickUpVictim;
        MoveBody(victim.transform.position);
    }

    private void PickUpVictim()
    {
        helpVictim.Brain.SetBeingCarried();
        helpVictim.Motor.AttachTo(transform, carryAttachOffset, Quaternion.Euler(carryAttachEuler));

        self.Motor.SetCarrying(true);
        self.Stats.SetActivity(CharacterActivity.Working);
        State = CharacterState.Carrying;
        onArrival = DeliverVictim;
        MoveBody(helpTent.GetStandPointFor(helpVictim));
        GameToast.Show($"{self.DisplayName} несёт {helpVictim.DisplayName} в палатку");
    }

    private void DeliverVictim()
    {
        GameCharacter victim = helpVictim;
        MedTent target = helpTent;
        helpVictim = null;
        helpTent = null;
        self.Motor.SetCarrying(false);

        victim.Motor.Detach();
        target.MarkPatientArrived(victim);
        victim.Brain.BeginTreatmentAfterDelivery(target);

        self.Stats.SetActivity(CharacterActivity.Awake);
        State = CharacterState.Idle;
        GameToast.Show($"{victim.DisplayName} доставлен в палатку", NotificationType.Success);
        FinishTaskAndDecide();
    }

    private void ReleaseHelp(bool dropBody)
    {
        self.Motor.SetCarrying(false);
        if (helpVictim == null) return;

        GameCharacter victim = helpVictim;
        MedTent target = helpTent;
        helpVictim = null;
        helpTent = null;

        if (dropBody && victim != null && victim.Brain != null && victim.Brain.State == CharacterState.BeingCarried)
        {
            victim.Motor.Detach();
            Vector3 p = transform.position + transform.right * 0.7f;
            victim.Motor.LieDown(new Vector3(p.x, transform.position.y - 1f, p.z), transform.eulerAngles.y);
            GameToast.Show($"{victim.DisplayName} снова на земле");
        }

        if (victim != null && victim.Brain != null) victim.Brain.ReturnToUnconscious();
        if (target != null && victim != null) target.ReleasePatient(victim);
    }

    // ---------- состояния пострадавшего ----------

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

    // Пациент лёг в палатку. Встанет только на 100% сил.
    public void BeginTreatmentAfterDelivery(MedTent target)
    {
        CancelCurrent();
        Book(() =>
        {
            Vector3 stand = target.GetStandPointFor(self);
            bool wasTreating = State == CharacterState.Treating;
            target.ReleasePatient(self);
            if (wasTreating && !destroying) self.Motor.GetUp(stand);
        });

        State = CharacterState.Treating;
        Source = CommandSource.None;
        self.Stats.SetActivity(CharacterActivity.Treating);
        self.Motor.LieDown(target.GetPatientPositionFor(self), target.GetPatientYawFor(self));

        onTick = dh =>
        {
            if (State == CharacterState.Treating && self.Stats.Stamina >= 99.99f) LeaveTent();
        };
    }

    private void LeaveTent()
    {
        if (self.Stats.IsUnconscious) self.Stats.WakeUp();
        CancelCurrent();
        GameToast.Show($"{self.DisplayName} вылечился и встал в строй", NotificationType.Success);
        FinishTaskAndDecide();
    }

    public GameCharacter HelpVictim => helpVictim;
}