using System;
using UnityEngine;

[RequireComponent(typeof(GameCharacter))]
public class CharacterNeeds : MonoBehaviour
{
    [SerializeField] private NeedsSettings settings;   // только политика
    [SerializeField] private GameClock clock;
    [SerializeField, Range(0f, 100f)] private float initialSatiety = 100f;

    public float Satiety { get; private set; }
    public NeedsSettings Settings => settings;
    public event Action<float> SatietyChanged;

    private GameCharacter character;
    private CharacterBrain brain;

    // Здания появляются и исчезают в рантайме — кэшировать их нельзя.
    private Canteen canteen => GameRefs.Canteen;
    private Shelter shelter => GameRefs.Shelter;

    private float eatCooldown, sleepCooldown;
    private bool emergencyNotified;
    private bool cookStarveNotified;

    private UnitProfile Profile => character != null ? character.Profile : null;
    public bool IsStarving => Profile != null && Satiety <= Profile.criticalSatiety;
    private string Name => character != null ? character.DisplayName : name;

    private void Awake()
    {
        character = GetComponent<GameCharacter>();
        if (clock == null) clock = GameRefs.Clock;
        if (settings == null)
        {
            Debug.LogWarning($"{name}: не назначен NeedsSettings, использую стандартную политику.", this);
            settings = ScriptableObject.CreateInstance<NeedsSettings>();
        }
        Satiety = Mathf.Clamp(initialSatiety, 0f, 100f);
    }

    private void Start()
    {
        brain = character.Brain;
        SatietyChanged?.Invoke(Satiety);
    }

    private void Update()
    {
        if (clock == null || character == null) return;
        float dh = clock.DeltaHours;
        if (dh <= 0f) return;
        if (character.Stats.IsUnconscious && character.Stats.Activity != CharacterActivity.Treating) return;
        if (character.Motor.IsClimbing) return;

        UnitProfile p = Profile;
        if (p == null) return;

        CharacterActivity act = character.Stats.Activity;
        bool hasStock = canteen != null && canteen.HasFood;

        if (act == CharacterActivity.Treating)
        {
            float wanted = p.treatFoodPerHour * dh;
            float taken = canteen != null ? canteen.Consume(wanted) : 0f;
            Satiety = taken > 0f
                ? 100f
                : Mathf.Clamp(Satiety - p.satietySleepDrain * dh, 0f, 100f);
        }
        else if (act == CharacterActivity.Eating)
        {
            bool drinking = character.Brain != null &&
                            character.Brain.State == CharacterState.Drinking;

            if (drinking)
            {
                // Пьёт из чашки: сытость растёт, запас тратится.
                // Завершение — мозг: сначала вернуть чашку на прилавок.
                FeedFromStock(dh, p);
            }
            else if (!settings.eatRequiresCup)
            {
                FeedFromStock(dh, p);
                if (Satiety >= 99.99f || !hasStock) brain.FinishEating(Satiety >= 99.99f);
            }
        }
        else if (act == CharacterActivity.Cooking)
        {
            if (hasStock)
            {
                FeedFromStock(dh, p);
                cookStarveNotified = false;
            }
            else
            {
                if (!cookStarveNotified)
                {
                    cookStarveNotified = true;
                    GameToast.Show($"{Name}: у котла, но запас еды пуст — не кормится",
                        NotificationType.Warning);
                }
                Satiety = Mathf.Clamp(Satiety - p.satietyWorkDrain * dh, 0f, 100f);
            }
        }
        else
        {
            float drain = act switch
            {
                CharacterActivity.Working => p.satietyWorkDrain,
                CharacterActivity.Cooking => p.satietyWorkDrain,
                CharacterActivity.Sleeping => p.satietySleepDrain,
                _ => p.satietyAwakeDrain
            };
            bool was = IsStarving;
            Satiety = Mathf.Clamp(Satiety - drain * dh, 0f, 100f);
            if (!was && IsStarving)
                GameToast.Show($"{Name}: критический голод", NotificationType.Warning);
        }

        SatietyChanged?.Invoke(Satiety);

        eatCooldown = Mathf.Max(0f, eatCooldown - dh);
        sleepCooldown = Mathf.Max(0f, sleepCooldown - dh);

        if (brain == null) return;
        if (!settings.autoEat && !settings.autoSleep) return;

        bool emergency = (settings.autoEat && Satiety <= p.emergencySatiety) ||
                         (settings.autoSleep && character.Stats.Stamina <= p.emergencyStamina);

        if (emergency && settings.allowEmergencyOverride && !emergencyNotified)
        {
            emergencyNotified = true;
            GameToast.Show($"{Name}: аварийное состояние — прерывает приказ", NotificationType.Danger);
        }
        if (!emergency) emergencyNotified = false;

        bool blocked = settings.protectPlayerCommands && brain.IsPlayerCommand &&
                       !(settings.allowEmergencyOverride && emergency);
        if (blocked) return;

        TryAutoAct();
    }

    private void FeedFromStock(float dh, UnitProfile p)
    {
        float wanted = p.foodPerEatHour * dh;
        float taken = canteen != null ? canteen.Consume(wanted) : 0f;
        if (taken > 0f && wanted > 0f)
            Satiety = Mathf.Clamp(Satiety + p.eatRestorePerHour * dh * (taken / wanted), 0f, 100f);
    }

    public bool TryAutoAct()
    {
        if (brain == null || character.Stats.IsUnconscious) return false;
        if (brain.IsBusyWithOthers) return false;

        CharacterState s = brain.State;
        if (s == CharacterState.Eating || s == CharacterState.GoingToEat || s == CharacterState.WaitingFood ||
            s == CharacterState.TakingCup || s == CharacterState.Drinking || s == CharacterState.ReturningCup)
            return false;

        bool hungry = IsStarving;
        bool tired = character.Stats.Stamina <= character.Stats.CriticalStamina;

        bool canEat = settings.autoEat && hungry && eatCooldown <= 0f &&
                      canteen != null && canteen.CanServe && canteen.CanAssign(character);
        bool canSleep = settings.autoSleep && tired && sleepCooldown <= 0f &&
                        shelter != null && shelter.CanAssign(character);

        if (canEat && canSleep)
        {
            UnitProfile p = Profile;
            float hungerUrgency = 1f - Satiety / Mathf.Max(1f, p.criticalSatiety);
            float fatigueUrgency = 1f - character.Stats.Stamina / Mathf.Max(1f, character.Stats.CriticalStamina);
            return hungerUrgency >= fatigueUrgency ? DoEat() : DoSleep();
        }
        if (canEat) return DoEat();
        if (canSleep) return DoSleep();

        if (hungry && settings.autoEat && eatCooldown <= 0f)
        {
            string why = canteen == null || !canteen.HasFood
                ? $"{Name}: голоден, но в столовой нет еды"
                : !canteen.CanServe
                    ? $"{Name}: голоден, но кухня закрыта — нужен повар"
                    : $"{Name}: голоден, но в столовой нет мест";
            GameToast.Show(why, NotificationType.Warning);
            eatCooldown = settings.retryCooldownHours;
        }
        if (tired && settings.autoSleep && sleepCooldown <= 0f)
        {
            GameToast.Show($"{Name}: устал, но свободных кроватей нет", NotificationType.Warning);
            sleepCooldown = settings.retryCooldownHours;
        }
        return false;
    }

    private bool DoEat()
    {
        GameToast.Show($"{Name}: идёт есть", NotificationType.Info);
        brain.AssignEat(canteen, CommandSource.Auto);
        return brain.State == CharacterState.GoingToEat;
    }

    private bool DoSleep()
    {
        GameToast.Show($"{Name}: идёт спать", NotificationType.Info);
        brain.AssignSleep(shelter, CommandSource.Auto);
        return brain.State == CharacterState.GoingToSleep;
    }

    public void RestoreSatiety(float value)
    {
        Satiety = Mathf.Clamp(value, 0f, 100f);
        eatCooldown = 0f; sleepCooldown = 0f;
        emergencyNotified = false; cookStarveNotified = false;
        SatietyChanged?.Invoke(Satiety);
    }
}