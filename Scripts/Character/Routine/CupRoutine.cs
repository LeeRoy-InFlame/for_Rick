using UnityEngine;

// Сценарий едока: взять полную чашку → пить → вернуть пустую.
public class CupRoutine : MonoBehaviour
{
    [Header("Данные текущего задания (смотреть в Play)")]
    [SerializeField] private Canteen kitchen;
    [SerializeField] private CupProp cup;

    private CharacterBrain brain;

    private void Awake()
    {
        brain = GetComponentInParent<CharacterBrain>();
        if (brain == null)
            Debug.LogWarning($"{name}: CupRoutine должен быть внутри персонажа с CharacterBrain.", this);
    }

    public void BeginTakeCup(Canteen target, CupProp target_cup)
    {
        if (brain == null || target == null || target_cup == null) return;
        if (brain.Unit.Stats.IsUnconscious) return;
        if (brain.State != CharacterState.Eating) return;

        kitchen = target;
        cup = target_cup;

        brain.SetState(CharacterState.TakingCup);
        brain.Face(kitchen.ServePosition);

        bool gotEvent = false;

        brain.Signal(key =>
        {
            if (key != "cup_taken") return;
            gotEvent = true;
            TakeCupDone();
        });

        brain.Tick(dh =>
        {
            if (brain.Anim == null || !brain.Anim.PoseFinished(CharacterPose.TakeCup)) return;
            if (!gotEvent)
                Debug.LogWarning($"{name}: клип TakeCup доиграл БЕЗ евента 'cup_taken'. " +
                                 "Проверь евент на клипе и CharacterAnimationSignals на Animator.", this);
            TakeCupDone();
        });
    }

    private void TakeCupDone()
    {
        brain.ClearHandlers();

        if (brain.Hands == null || !brain.Hands.Hold(cup))
            Debug.LogWarning($"{name}: не смог взять чашку — проверь Left Hand.", this);

        brain.SetState(CharacterState.Drinking);
        brain.SetActivity(CharacterActivity.Eating);

        // Пьёт, пока сытость не полная или еда не кончилась.
        brain.Tick(dh =>
        {
            bool full = brain.Needs != null && brain.Needs.Satiety >= 99.99f;
            if (full || kitchen == null || !kitchen.HasFood) BeginReturnCup();
        });
    }

    private void BeginReturnCup()
    {
        brain.ClearHandlers();

        brain.SetState(CharacterState.ReturningCup);
        if (kitchen != null) brain.Face(kitchen.ServePosition);

        bool gotEvent = false;

        brain.Signal(key =>
        {
            if (key != "cup_placed") return;
            gotEvent = true;
            ReturnCupDone();
        });

        brain.Tick(dh =>
        {
            if (brain.Anim == null || !brain.Anim.PoseFinished(CharacterPose.PutCup)) return;
            if (!gotEvent)
                Debug.LogWarning($"{name}: клип PutCup доиграл БЕЗ евента 'cup_placed'. " +
                                 "Проверь евент на клипе и CharacterAnimationSignals на Animator.", this);
            ReturnCupDone();
        });
    }

    private void ReturnCupDone()
    {
        brain.ClearHandlers();

        if (cup != null)
        {
            cup.ReturnHome();
            cup.SetFull(false);      // пустая — повар может наполнить снова
        }
        cup = null;

        brain.FinishEating(brain.Needs != null && brain.Needs.Satiety >= 99.99f);
    }
}