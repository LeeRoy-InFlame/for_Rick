using System;
using UnityEngine;

// Голод (сытость 100→0) + автоматические решения с явным приоритетом.
[RequireComponent(typeof(GameCharacter))]
public class CharacterNeeds : MonoBehaviour
{
    [SerializeField] private NeedsSettings settings;
    [SerializeField] private GameClock clock;
    [SerializeField, Range(0f, 100f)] private float initialSatiety = 100f;

    public float Satiety { get; private set; }
    public bool IsStarving => settings != null && Satiety <= settings.criticalSatiety;
    public NeedsSettings Settings => settings;
    public event Action<float> SatietyChanged;

    private GameCharacter character;
    private CharacterBrain brain;
    private Canteen canteen;
    private Shelter shelter;
    private float eatCooldown, sleepCooldown;
    private bool emergencyNotified;

    private string Name => character != null ? character.DisplayName : name;

    private void Awake()
    {
        character = GetComponent<GameCharacter>();
        if (clock == null) clock = FindFirstObjectByType<GameClock>();
        if (canteen == null) canteen = FindFirstObjectByType<Canteen>();
        if (shelter == null) shelter = FindFirstObjectByType<Shelter>();
        if (settings == null)
        {
            Debug.LogWarning($"{name}: не назначен NeedsSettings, использую стандартные цифры.", this);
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
        if (character.Stats.IsUnconscious) return;
        if (character.Motor.IsClimbing) return;

        CharacterActivity act = character.Stats.Activity;

        if (act == CharacterActivity.Eating)
        {
            float wanted = settings.foodPerEatHour * dh;
            float taken = canteen != null ? canteen.Consume(wanted) : 0f;
            if (taken > 0f && wanted > 0f)
                Satiety = Mathf.Clamp(Satiety + settings.eatRestorePerHour * dh * (taken / wanted), 0f, 100f);

            if (Satiety >= 99.99f || canteen == null || !canteen.HasFood)
                brain.FinishEating(Satiety >= 99.99f);
        }
        else
        {
            float drain = act switch
            {
                CharacterActivity.Working => settings.satietyDrainWorking,
                CharacterActivity.Sleeping => settings.satietyDrainSleeping,
                _ => settings.satietyDrainAwake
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

        // Приказ игрока защищён. Кроме аварии.
        bool emergency = (settings.autoEat && Satiety <= settings.emergencySatiety) ||
                         (settings.autoSleep && character.Stats.Stamina <= settings.emergencyStamina);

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

    // Явное разрешение приоритета. Возвращает true, если персонаж куда-то отправлен.
    public bool TryAutoAct()
    {
        if (brain == null || character.Stats.IsUnconscious) return false;
        if (brain.IsBusyWithOthers) return false;

        CharacterState s = brain.State;
        if (s == CharacterState.Eating || s == CharacterState.GoingToEat ||
            s == CharacterState.Sleeping || s == CharacterState.GoingToSleep) return false;

        bool hungry = IsStarving;
        bool tired = character.Stats.Stamina <= character.Stats.CriticalStamina;

        bool canEat = settings.autoEat && hungry && eatCooldown <= 0f &&
                      canteen != null && canteen.HasFood && canteen.CanAssign(character);
        bool canSleep = settings.autoSleep && tired && sleepCooldown <= 0f &&
                        shelter != null && shelter.CanAssign(character);

        // Оба критичны и оба доступны — идёт тот, кто ближе к нулю.
        if (canEat && canSleep)
        {
            float hungerUrgency = 1f - Satiety / Mathf.Max(1f, settings.criticalSatiety);
            float fatigueUrgency = 1f - character.Stats.Stamina / Mathf.Max(1f, character.Stats.CriticalStamina);
            return hungerUrgency >= fatigueUrgency ? DoEat() : DoSleep();
        }
        if (canEat) return DoEat();
        if (canSleep) return DoSleep();

        // Хочу, но некуда — объясняем один раз и ждём.
        if (hungry && settings.autoEat && eatCooldown <= 0f)
        {
            GameToast.Show(canteen == null || !canteen.HasFood
                ? $"{Name}: голоден, но в столовой нет еды"
                : $"{Name}: голоден, но в столовой нет мест", NotificationType.Warning);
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
}