using UnityEngine;

// Сценарий огорода: дойти, работать, собрать урожай и унести его в столовую.
public class GardenRoutine : MonoBehaviour
{
    [Header("Данные текущего задания (смотреть в Play)")]
    [SerializeField] private GardenPlot plot;
    [SerializeField] private GardenTask task;
    [SerializeField] private float progress;

    public float Progress => progress;
    public GardenTask Task => task;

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
        brain.Arrive(() => ArriveAtPlot(target));
        StartProgressTick();
        brain.Move(target.WorkPosition);
        GameToast.Show($"{u.DisplayName} идёт {target.TaskName(task)} огород");
    }

    // Прямое восстановление: место уже забронировано загрузкой сейва, прогресс сохранён.
    public void RestoreGarden(GardenPlot target, GardenTask t, float prog, bool arrived)
    {
        if (brain == null || target == null) return;
        GameCharacter u = brain.Unit;

        if (u.Stats.IsUnconscious) return;
        if (t == GardenTask.None) { brain.SetState(CharacterState.Idle); return; }

        brain.Cancel();
        if (!target.TryReserve(u)) { brain.SetState(CharacterState.Idle); return; }

        booking = brain.Book(() => target.Release(u));
        plot = target;
        task = t;
        progress = Mathf.Clamp01(prog);
        brain.GardenTask = t;
        brain.SetSource(CommandSource.None);

        StartProgressTick();

        if (arrived) ArriveAtPlot(target);
        else
        {
            brain.SetState(CharacterState.GoingToGarden);
            brain.Arrive(() => ArriveAtPlot(target));
            brain.Move(target.WorkPosition);
        }
    }

    private void ArriveAtPlot(GardenPlot target)
    {
        target.MarkArrived(brain.Unit);
        brain.SetActivity(CharacterActivity.Working);
        brain.SetState(CharacterState.GardenWorking);
        brain.Face(target.transform.position);
    }

    private void StartProgressTick()
    {
        GardenPlot target = plot;
        GardenTask t = task;
        GameCharacter u = brain.Unit;

        brain.Tick(dh =>
        {
            if (brain.State != CharacterState.GardenWorking || dh <= 0f) return;
            float duration = Mathf.Max(0.01f, target.Settings.DurationOf(t));
            progress += dh * Mathf.Max(0.1f, u.Stats.Efficiency) / duration;
            if (progress >= 1f) CompleteGarden();
        });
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