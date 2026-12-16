using UnityEngine;

// Сценарий сдачи еды: донести мешок до пункта сдачи и вернуться на рабочее место.
public class HaulRoutine : MonoBehaviour
{
    [Header("Данные текущего задания (смотреть в Play)")]
    [SerializeField] private Canteen kitchen;
    [SerializeField] private float carriedAtStart;

    private CharacterBrain brain;
    private CharacterBrain.Booking delivery;

    private void Awake()
    {
        brain = GetComponentInParent<CharacterBrain>();
        if (brain == null)
            Debug.LogWarning($"{name}: HaulRoutine должен быть внутри персонажа с CharacterBrain.", this);
    }

    public void AssignHaul(Canteen target, CommandSource source)
    {
        if (brain == null || target == null) return;
        GameCharacter u = brain.Unit;

        if (u.Stats.IsUnconscious) return;
        if (brain.IsBusyWithOthers) { GameToast.Show($"{u.DisplayName} занят спасением"); return; }
        if (brain.State == CharacterState.Hauling) { GameToast.Show($"{u.DisplayName} уже несёт еду"); return; }
        if (brain.CarriedFood <= 0.05f) { GameToast.Show($"{u.DisplayName}: мешок пуст"); return; }
        if (!target.TryReserveDelivery(u)) { GameToast.Show("Пункт сдачи занят, подожди"); return; }

        // Рабочий слот СОХРАНЯЕМ — после сдачи персонаж вернётся на своё место.
        WorkPoint returnTo = brain.WorkSlot;
        if (returnTo != null) returnTo.MarkAway(u);

        brain.Cancel(keepPersistent: returnTo != null);
        delivery = brain.Book(() => target.ReleaseDelivery(u));

        kitchen = target;
        carriedAtStart = brain.CarriedFood;
        brain.Canteen = target;
        brain.Motor.SetCarrying(true);
        brain.SetActivity(CharacterActivity.Working);
        brain.SetState(CharacterState.Hauling);
        brain.SetSource(source);

        brain.Arrive(() =>
        {
            target.Deposit(brain.CarriedFood);
            EventLogUI.Add($"{u.DisplayName} сдал {brain.CarriedFood:0.#} еды", NotificationType.Info);
            brain.ClearCarried();
            brain.Motor.SetCarrying(false);
            target.ReleaseDelivery(u);
            brain.Unbook(delivery);
            delivery = null;

            // Естественная пауза: сначала потребности, потом работа.
            if (brain.Needs != null && brain.Needs.TryAutoAct()) return;

            WorkPoint wp = brain.WorkSlot;
            if (wp != null)
            {
                brain.SetState(CharacterState.ReturningToWork);
                brain.Arrive(() =>
                {
                    wp.MarkArrived(u);
                    brain.SetActivity(CharacterActivity.Working);
                    brain.SetState(CharacterState.Working);
                    brain.Face(wp.transform.position);
                });
                brain.Move(wp.GetSlotPositionFor(u));
            }
            else
            {
                brain.SetActivity(CharacterActivity.Awake);
                brain.SetState(CharacterState.Idle);
                brain.FinishTask();
            }
        });

        brain.Move(target.GetDepositPositionFor(u));
        GameToast.Show($"{u.DisplayName} несёт {carriedAtStart:0.#} еды");
    }
}