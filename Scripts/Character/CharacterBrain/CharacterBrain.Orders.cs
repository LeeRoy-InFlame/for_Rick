using UnityEngine;

// Публичный API приказов персонажа.
// Сценарии живут в рутинах на дочернем объекте Routines. Здесь — локаторы и переадресация.
// Внешние системы (Canteen, GameSave, SelectionManager, карточка) зовут мозг и про рутины не знают.
public partial class CharacterBrain
{
    // ================= ЛОКАТОРЫ РУТИН =================

    private T FindRoutine<T>(ref T cache, ref bool warned) where T : Component
    {
        if (cache != null) return cache;
        cache = self.GetComponentInChildren<T>(true);
        if (cache == null && !warned)
        {
            warned = true;
            Debug.LogWarning($"{name}: не найден {typeof(T).Name} на дочернем объекте Routines.", this);
        }
        return cache;
    }

    private WorkRoutine workCache; private bool workWarned;
    private NeedsRoutine needsCache; private bool needsWarned;
    private CookRoutine cookCache; private bool cookWarned;
    private CupRoutine cupCache; private bool cupWarned;
    private GardenRoutine gardenCache; private bool gardenWarned;
    private HaulRoutine haulCache; private bool haulWarned;
    private DoctorRoutine doctorCache; private bool doctorWarned;

    public WorkRoutine Work => FindRoutine(ref workCache, ref workWarned);
    public NeedsRoutine NeedsRoutine => FindRoutine(ref needsCache, ref needsWarned);
    public CookRoutine Cook => FindRoutine(ref cookCache, ref cookWarned);
    public CupRoutine Cup => FindRoutine(ref cupCache, ref cupWarned);
    public GardenRoutine Garden => FindRoutine(ref gardenCache, ref gardenWarned);
    public HaulRoutine Haul => FindRoutine(ref haulCache, ref haulWarned);
    public DoctorRoutine Doctor => FindRoutine(ref doctorCache, ref doctorWarned);

    // Мотор для рутин, которым нужны GetUp / LieDown / SetCarrying.
    public CharacterMotor Motor => self.Motor;

    // ================= ПРОСТЫЕ ПРИКАЗЫ =================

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

    // ================= РАБОТА =================

    public void AssignWork(WorkPoint point, CommandSource source = CommandSource.Player)
    {
        if (Work != null) Work.AssignWork(point, source);
    }

    public void RestoreWork(WorkPoint point, bool arrived)
    {
        if (Work != null) Work.RestoreWork(point, arrived);
    }

    // ================= ПОТРЕБНОСТИ =================

    public void AssignEat(Canteen target, CommandSource source = CommandSource.Player)
    {
        if (NeedsRoutine != null) NeedsRoutine.AssignEat(target, source);
    }

    public void OnFoodQueueAdvanced(int newIndex)
    {
        if (NeedsRoutine != null) NeedsRoutine.OnFoodQueueAdvanced(newIndex);
    }

    public void AssignSleep(Shelter target, CommandSource source = CommandSource.Player)
    {
        if (NeedsRoutine != null) NeedsRoutine.AssignSleep(target, source);
    }

    public void RestoreSleep(Shelter target)
    {
        if (NeedsRoutine != null) NeedsRoutine.RestoreSleep(target);
    }

    // ================= ОГОРОД И СДАЧА =================

    public void AssignGarden(GardenPlot plot, CommandSource source = CommandSource.Player)
    {
        if (Garden != null) Garden.AssignGarden(plot, source);
    }

    public void RestoreGarden(GardenPlot plot, GardenTask task, float progress, bool arrived)
    {
        if (Garden != null) Garden.RestoreGarden(plot, task, progress, arrived);
    }

    public void AssignHaul(Canteen target, CommandSource source = CommandSource.Player)
    {
        if (Haul != null) Haul.AssignHaul(target, source);
    }

    // ================= КУХНЯ =================

    public void AssignCook(Canteen target, CommandSource source = CommandSource.Player)
    {
        if (Cook != null) Cook.AssignCook(target, source);
    }

    public void AssignServe(Canteen target, GameCharacter eater)
    {
        if (Cook != null) Cook.AssignServe(target, eater);
    }

    public void BeginLadle(Canteen target, CupProp cup)
    {
        if (Cook != null) Cook.BeginLadle(target, cup);
    }

    public void RestoreCook(Canteen target)
    {
        if (Cook != null) Cook.RestoreCook(target);
    }

    // ================= ЧАШКА (ЕДОК) =================

    public void BeginTakeCup(Canteen target, CupProp cup)
    {
        if (Cup != null) Cup.BeginTakeCup(target, cup);
    }

    // ================= ПАЛАТКА =================

    public void AssignDoctor(MedTent target, CommandSource source = CommandSource.Player)
    {
        if (Doctor != null) Doctor.AssignDoctor(target, source);
    }

    public void RestoreDoctor(MedTent target)
    {
        if (Doctor != null) Doctor.RestoreDoctor(target);
    }
}