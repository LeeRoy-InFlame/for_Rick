using UnityEngine;

// Сценарий работы на рабочей точке. Владеет только своей последовательностью.
// Состоянием, движением и бронями владеет CharacterBrain — через его глаголы.
public class WorkRoutine : MonoBehaviour
{
    private CharacterBrain brain;

    private void Awake()
    {
        brain = GetComponentInParent<CharacterBrain>();
        if (brain == null)
            Debug.LogWarning($"{name}: WorkRoutine должен быть внутри персонажа с CharacterBrain.", this);
    }

    public void AssignWork(WorkPoint point, CommandSource source)
    {
        if (brain == null) return;
        GameCharacter u = brain.Unit;

        if (u.Stats.IsUnconscious || point == null) return;
        if (!point.CanAssign(u)) { GameToast.Show("Нет свободных мест на рабочей точке"); return; }

        brain.Cancel();
        int slot = point.TryReserve(u);
        if (slot < 0) { brain.SetState(CharacterState.Idle); return; }

        brain.WorkSlot = point;
        brain.LastWorkPoint = point;
        brain.Book(() => point.Release(u), survivesHaul: true);

        brain.SetState(CharacterState.GoingToWork);
        brain.SetSource(source);
        brain.Arrive(() =>
        {
            point.MarkArrived(u);
            brain.SetActivity(CharacterActivity.Working);
            brain.SetState(CharacterState.Working);
            brain.Face(point.transform.position);
        });
        brain.Move(point.GetSlotPosition(slot));
    }

    // Прямое восстановление: место уже забронировано загрузкой сейва.
    public void RestoreWork(WorkPoint point, bool arrived)
    {
        if (brain == null || point == null) return;
        GameCharacter u = brain.Unit;

        brain.Cancel();
        brain.WorkSlot = point;
        brain.LastWorkPoint = point;
        brain.Book(() => point.Release(u), survivesHaul: true);
        brain.SetSource(CommandSource.None);

        if (arrived)
        {
            brain.SetActivity(CharacterActivity.Working);
            brain.SetState(CharacterState.Working);
            brain.Face(point.transform.position);
        }
        else
        {
            brain.SetState(CharacterState.GoingToWork);
            brain.Arrive(() =>
            {
                point.MarkArrived(u);
                brain.SetActivity(CharacterActivity.Working);
                brain.SetState(CharacterState.Working);
                brain.Face(point.transform.position);
            });
            brain.Move(point.GetSlotPositionFor(u));
        }
    }
}