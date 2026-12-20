using UnityEngine;

// Сценарий повара: котёл → чашка → зачерпывание → прилавок → котёл.
// Владеет только данными задания. Состоянием и движением владеет CharacterBrain.
public class CookRoutine : MonoBehaviour
{
    public Canteen Kitchen => kitchen;

    [Header("Данные текущего задания (смотреть в Play)")]
    [SerializeField] private Canteen kitchen;
    [SerializeField] private CupProp cup;

    private CharacterBrain brain;

    private void Awake()
    {
        brain = GetComponentInParent<CharacterBrain>();
        if (brain == null)
            Debug.LogWarning($"{name}: CookRoutine должен быть внутри персонажа с CharacterBrain.", this);
    }

    private void FaceCauldron()
    {
        if (kitchen != null) brain.FacePoint(kitchen.CauldronPosition);
    }

    private void FaceCounter()
    {
        if (kitchen == null) return;
        if (kitchen.CupSocket != null) brain.Face(kitchen.CupSocket);
        else brain.FacePoint(kitchen.ServePosition);
    }

    // ---------- НАНЯТЬСЯ К КОТЛУ ----------

    public void AssignCook(Canteen target, CommandSource source)
    {
        if (brain == null) return;
        GameCharacter u = brain.Unit;

        if (u.Stats.IsUnconscious || target == null) return;
        if (brain.IsBusyWithOthers) { GameToast.Show($"{u.DisplayName} занят спасением"); return; }
        if (u.Profession != Profession.Cook) { GameToast.Show($"{u.DisplayName} не повар"); return; }
        if (brain.State == CharacterState.Cooking || brain.State == CharacterState.GoingToCook) return;
        if (!target.CanCook(u)) { GameToast.Show("Кухня уже занята поваром"); return; }

        brain.Cancel();
        int slot = target.TryReserveCook(u);
        if (slot < 0) { brain.SetState(CharacterState.Idle); return; }

        brain.Book(() => target.ReleaseCook(u));

        kitchen = target;
        cup = null;

        brain.SetState(CharacterState.GoingToCook);
        brain.SetSource(source);
        brain.Arrive(() =>
        {
            target.MarkCookArrived(u);
            brain.SetActivity(CharacterActivity.Cooking);
            brain.SetState(CharacterState.Cooking);
            FaceCauldron();
        });
        brain.Move(target.CookPosition);
        GameToast.Show($"{u.DisplayName} встал к котлу");
    }

    // ---------- ИДТИ ЗА ЧАШКОЙ ----------

    public void AssignServe(Canteen target, GameCharacter eater)
    {
        if (brain == null || target == null) return;
        if (brain.Unit.Stats.IsUnconscious) return;
        if (brain.State != CharacterState.Cooking) return;

        kitchen = target;
        cup = target.Cup;

        brain.SetState(CharacterState.GoingToServe);
        brain.Arrive(() =>
        {
            FaceCounter();
            TakeCupNow();
        });
        brain.Move(kitchen.ServeStandPosition);
    }

    private void TakeCupNow()
    {
        cup = kitchen != null ? kitchen.Cup : null;

        if (cup == null)
            Debug.LogWarning($"{name}: у кухни не назначена чашка (Cup).", this);
        else if (brain.Hands == null || !brain.Hands.Hold(cup))
            Debug.LogWarning($"{name}: CharacterHands не взял чашку — проверь Left Hand " +
                             "именно на ЭТОМ персонаже.", this);

        ReturnToStir();
    }

    // ---------- ЗАЧЕРПНУТЬ ----------

    public void BeginLadle(Canteen target, CupProp target_cup)
    {
        if (brain == null || target == null || target_cup == null) return;
        if (brain.Unit.Stats.IsUnconscious) return;

        CharacterState s = brain.State;
        if (s != CharacterState.Cooking && s != CharacterState.GoingToCook) return;

        kitchen = target;
        cup = target_cup;

        brain.Arrive(null);
        brain.StopMoving();

        brain.SetState(CharacterState.Ladling);
        FaceCauldron();

        brain.Signal(key => { if (key == "cup_filled") CompleteLadle(); });
        brain.Tick(dh =>
        {
            if (brain.Anim == null) return;
            if (brain.Anim.PoseFinished(CharacterPose.Ladle)) CompleteLadle();
        });
    }

    private void CompleteLadle()
    {
        brain.ClearHandlers();
        if (cup != null) cup.SetFull(true);
        DeliverCup();
    }

    // ---------- ОТНЕСТИ ПОЛНУЮ ЧАШКУ ----------

    private void DeliverCup()
    {
        if (kitchen == null) { ReturnToStir(); return; }

        brain.SetState(CharacterState.GoingToServe);
        brain.Arrive(() =>
        {
            FaceCounter();
            if (cup != null) cup.ReturnHome();
            ReturnToStir();
        });
        brain.Move(kitchen.ServeStandPosition);
    }

    // ---------- ВЕРНУТЬСЯ К КОТЛУ ----------

    private void ReturnToStir()
    {
        if (kitchen == null) kitchen = GameRefs.Canteen;
        if (kitchen == null) { brain.SetState(CharacterState.Idle); return; }

        CupProp carried = cup;

        brain.SetState(CharacterState.GoingToCook);
        brain.Arrive(() =>
        {
            FaceCauldron();

            // С пустой чашкой идём сразу в зачерпывание.
            // Иначе мелькает помешивание (маска только правой руки) — левая рука проваливается.
            if (carried != null && !carried.IsFull)
            {
                BeginLadle(kitchen, carried);
                return;
            }

            cup = null;
            brain.SetState(CharacterState.Cooking);
        });
        brain.Move(kitchen.CookPosition);
    }

    // ---------- ВОССТАНОВЛЕНИЕ ИЗ СЕЙВА ----------

    public void RestoreCook(Canteen target)
    {
        if (brain == null || target == null) return;
        GameCharacter u = brain.Unit;

        brain.Cancel();
        brain.Book(() => target.ReleaseCook(u));
        brain.Canteen = target;

        kitchen = target;
        cup = null;

        brain.SetState(CharacterState.Cooking);
        brain.SetSource(CommandSource.None);
        brain.SetActivity(CharacterActivity.Cooking);
        FaceCauldron();
    }
}