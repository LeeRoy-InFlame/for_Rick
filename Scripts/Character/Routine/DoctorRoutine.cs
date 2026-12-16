using UnityEngine;

// Сценарий врача: заступить в палатку и лечить поступивших.
public class DoctorRoutine : MonoBehaviour
{
    [Header("Данные текущего задания (смотреть в Play)")]
    [SerializeField] private MedTent tent;

    private CharacterBrain brain;

    private void Awake()
    {
        brain = GetComponentInParent<CharacterBrain>();
        if (brain == null)
            Debug.LogWarning($"{name}: DoctorRoutine должен быть внутри персонажа с CharacterBrain.", this);
    }

    public void AssignDoctor(MedTent target, CommandSource source)
    {
        if (brain == null || target == null) return;
        GameCharacter u = brain.Unit;

        if (u.Stats.IsUnconscious) return;
        if (brain.IsBusyWithOthers) { GameToast.Show($"{u.DisplayName} занят спасением"); return; }
        if (u.Profession != Profession.Doctor) { GameToast.Show($"{u.DisplayName} не врач"); return; }
        if (brain.State == CharacterState.Doctoring || brain.State == CharacterState.GoingToDoctor) return;
        if (!target.CanDoctor(u)) { GameToast.Show("Место врача уже занято"); return; }

        brain.Cancel();
        int slot = target.TryReserveDoctor(u);
        if (slot < 0) { brain.SetState(CharacterState.Idle); return; }

        brain.Book(() => target.ReleaseDoctor(u));
        tent = target;

        brain.SetState(CharacterState.GoingToDoctor);
        brain.SetSource(source);
        brain.Arrive(() =>
        {
            target.MarkDoctorArrived(u);
            brain.SetActivity(CharacterActivity.Working);
            brain.SetState(CharacterState.Doctoring);
            brain.Face(target.GetStandPointFor(u));
        });
        brain.Move(target.DoctorPosition);
        GameToast.Show($"{u.DisplayName} заступил в палатку");
    }

    // Прямое восстановление: пост уже забронирован загрузкой сейва.
    public void RestoreDoctor(MedTent target)
    {
        if (brain == null || target == null) return;
        GameCharacter u = brain.Unit;

        brain.Cancel();
        brain.Book(() => target.ReleaseDoctor(u));
        tent = target;

        brain.SetState(CharacterState.Doctoring);
        brain.SetSource(CommandSource.None);
        brain.SetActivity(CharacterActivity.Working);
        brain.Face(target.GetStandPointFor(u));
    }
}