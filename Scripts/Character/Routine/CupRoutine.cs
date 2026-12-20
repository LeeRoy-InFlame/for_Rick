using UnityEngine;

// Сценарий едока: взять полную чашку → пить → вернуть пустую.
//
// Ключи Animation Event (Function = Signal, ключ в поле String):
//   cup_taken     — НАЧАЛО клипа TakeCup (~0.05): чашка переходит в руку. Состояние НЕ меняется.
//   cup_take_done — КОНЕЦ клипа TakeCup (~0.92): начинаем пить.
//   cup_placed    — КОНЕЦ клипа PutCup (~0.92): чашка возвращается на прилавок пустой.
public class CupRoutine : MonoBehaviour
{
    [Header("Данные текущего задания (смотреть в Play)")]
    [SerializeField] private Canteen kitchen;
    [SerializeField] private CupProp cup;

    private CharacterBrain brain;
    private CharacterBrain.Booking cupBooking;

    private void Awake()
    {
        brain = GetComponentInParent<CharacterBrain>();
        if (brain == null)
            Debug.LogWarning($"{name}: CupRoutine должен быть внутри персонажа с CharacterBrain.", this);
    }

    // Смотрим на прилавок, а не на точку под собственными ногами.
    private void FaceCounter()
    {
        if (kitchen == null) return;
        if (kitchen.CupSocket != null) brain.Face(kitchen.CupSocket);
        else brain.FacePoint(kitchen.ServePosition);
    }

    // ---------- ВЗЯТЬ ЧАШКУ ----------

    public void BeginTakeCup(Canteen target, CupProp target_cup)
    {
        if (brain == null || target == null || target_cup == null) return;
        if (brain.Unit.Stats.IsUnconscious) return;
        if (brain.State != CharacterState.Eating) return;

        kitchen = target;
        cup = target_cup;

        // Прервали на любом кадре — чашка возвращается на прилавок, а не едет в руке.
        cupBooking = brain.Book(ReleaseCup);

        brain.SetState(CharacterState.TakingCup);
        FaceCounter();

        bool gotStart = false;
        bool gotEnd = false;

        brain.Signal(key =>
        {
            if (key == "cup_taken")
            {
                gotStart = true;
                AttachCup();
                return;
            }

            if (key == "cup_take_done")
            {
                gotEnd = true;
                StartDrinking();
            }
        });

        brain.Tick(dh =>
        {
            if (brain.State != CharacterState.TakingCup) return;
            if (brain.Anim == null || !brain.Anim.PoseFinished(CharacterPose.TakeCup)) return;

            if (!gotStart)
                Debug.LogWarning($"{name}: в клипе TakeCup нет евента 'cup_taken' в начале (~0.05) — " +
                                 "чашка прыгнула в руку только в конце жеста.", this);
            if (!gotEnd)
                Debug.LogWarning($"{name}: в клипе TakeCup нет евента 'cup_take_done' в конце (~0.92) — " +
                                 "жест закрыт по доигрыванию клипа.", this);

            AttachCup();
            StartDrinking();
        });
    }

    // Только перенос пропа. Состоянием не владеет.
    private void AttachCup()
    {
        if (cup == null) return;

        CharacterHands hands = brain.Hands;
        if (hands == null)
        {
            Debug.LogWarning($"{name}: не найден CharacterHands на этом персонаже.", this);
            return;
        }

        if (hands.HeldCup == cup) return;

        if (!hands.Hold(cup))
            Debug.LogWarning($"{name}: не смог взять чашку — проверь Left Hand.", this);
    }

    // ---------- ПИТЬ ----------

    private void StartDrinking()
    {
        if (brain.State != CharacterState.TakingCup) return;

        brain.ClearHandlers();
        AttachCup();

        brain.SetState(CharacterState.Drinking);
        brain.SetActivity(CharacterActivity.Eating);

        brain.Tick(dh =>
        {
            if (brain.State != CharacterState.Drinking) return;

            bool full = brain.Needs != null && brain.Needs.Satiety >= 99.99f;
            if (full || kitchen == null || !kitchen.HasFood) BeginReturnCup();
        });
    }

    // ---------- ВЕРНУТЬ ЧАШКУ ----------

    private void BeginReturnCup()
    {
        if (brain.State != CharacterState.Drinking) return;

        brain.ClearHandlers();

        brain.SetState(CharacterState.ReturningCup);
        FaceCounter();

        bool gotEnd = false;

        brain.Signal(key =>
        {
            if (key != "cup_placed") return;
            gotEnd = true;
            ReturnCupDone();
        });

        brain.Tick(dh =>
        {
            if (brain.State != CharacterState.ReturningCup) return;
            if (brain.Anim == null || !brain.Anim.PoseFinished(CharacterPose.PutCup)) return;

            if (!gotEnd)
                Debug.LogWarning($"{name}: в клипе PutCup нет евента 'cup_placed' в конце (~0.92) — " +
                                 "чашка вернулась по доигрыванию клипа.", this);

            ReturnCupDone();
        });
    }

    private void ReturnCupDone()
    {
        if (brain.State != CharacterState.ReturningCup) return;

        brain.ClearHandlers();

        bool full = brain.Needs != null && brain.Needs.Satiety >= 99.99f;

        if (cup != null)
        {
            CharacterHands hands = brain.Hands;
            if (hands != null && hands.HeldCup == cup) hands.DropCup();
            else cup.ReturnHome();

            cup.SetFull(false);
        }

        cup = null;
        if (cupBooking != null) { brain.Unbook(cupBooking); cupBooking = null; }

        brain.FinishEating(full);
    }

    // ---------- СТРАХОВКА ----------

    private void ReleaseCup()
    {
        CupProp c = cup;
        cup = null;
        cupBooking = null;

        if (c == null) return;

        if (brain != null && !brain.Destroying && brain.Hands != null && brain.Hands.HeldCup == c)
            brain.Hands.DropCup();
        else
            c.ReturnHome();
    }
}