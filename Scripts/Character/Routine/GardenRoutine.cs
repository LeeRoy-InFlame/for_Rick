using UnityEngine;

// Сценарий огорода: дойти, работать, собрать урожай и унести его в столовую.
public class GardenRoutine : MonoBehaviour
{
    [Header("Данные текущего задания (смотреть в Play)")]
    [SerializeField] private GardenPlot plot;
    [SerializeField] private GardenTask task;
    [SerializeField] private float progress;

    private CharacterBrain brain;
    private CharacterBrain.Booking booking;

    private void Awake()
    {
        brain = GetComponentInParent<CharacterBrain>();
        if (brain == null)
            Debug.LogWarning($"{name}: GardenRoutine должен быть внутри персонажа с CharacterBrain.", this);
    }

    public void AssignGarden(GardenPlot target, CommandSource source)
    {
        if (brain == null || target == null) return;
        GameCharacter u = brain.Unit;

        if (u.Stats.IsUnconscious) return;
        if (brain.IsBusyWithOthers) { GameToast.Show($"{u.DisplayName} занят спасением"); return; }

        GardenTask t = target.GetAvailableTask();
        if (t == GardenTask.None)
        {
            GameToast.Show($"Огород не требует работы: {target.StatusText}");
            return;
        }
        if (!target.CanAssign(u)) { GameToast.Show("Огород занят другим персонажем"); return; }

        brain.Cancel();
        if (!target.TryReserve(u)) { brain.SetState(CharacterState.Idle); return; }

        booking = brain.Book(() => target.Release(u));
        plot = target;
        task = t;
        progress = 0f;
        brain.GardenTask = t;

        brain.SetState(CharacterState.GoingToGarden);
        brain.SetSource(source);
        brain.Arrive(() =>
        {
            target.MarkArrived(u);
            brain.SetActivity(CharacterActivity.Working);
            brain.SetState(CharacterState.GardenWorking);
            brain.Face(target.transform.position);
        });
        brain.Tick(dh =>
        {
            if (brain.State != CharacterState.GardenWorking || dh <= 0f) return;
            float duration = Mathf.Max(0.01f, target.Settings.DurationOf(task));
            progress += dh * Mathf.Max(0.1f, u.Stats.Efficiency) / duration;
            if (progress >= 1f) CompleteGarden();
        });
        brain.Move(target.WorkPosition);
        GameToast.Show($"{u.DisplayName} идёт {target.TaskName(task)} огород");
    }

    private void CompleteGarden()
    {
        if (plot == null) { brain.FinishTask(); return; }
        GameCharacter u = brain.Unit;

        float harvested = 0f;
        if (task == GardenTask.Sow) plot.Sow();
        else if (task == GardenTask.Water) plot.Water();
        else if (task == GardenTask.Harvest) harvested = plot.Harvest();

        plot.Release(u);
        brain.Unbook(booking);
        booking = null;

        brain.GardenTask = GardenTask.None;
        brain.ClearHandlers();
        brain.SetActivity(CharacterActivity.Awake);
        brain.SetState(CharacterState.Idle);

        if (harvested > 0f)
        {
            brain.AddCarried(harvested);
            Canteen haulTo = brain.Canteen != null ? brain.Canteen : GameRefs.Canteen;
            if (haulTo != null) { brain.AssignHaul(haulTo, CommandSource.Auto); return; }
        }
        brain.FinishTask();
    }
}