using System;
using UnityEngine;

public enum CharacterActivity { Awake, Working, Sleeping, Eating, Cooking, Treating }

[RequireComponent(typeof(CharacterMotor))]
public class CharacterStats : MonoBehaviour
{
    [SerializeField] private GameClock clock;
    [SerializeField, Range(0f, 100f)] private float initialStamina = 100f;

    public float Stamina { get; private set; }
    public bool IsUnconscious { get; private set; }
    public CharacterActivity Activity { get; private set; } = CharacterActivity.Awake;
    public float CriticalStamina => Profile != null ? Profile.criticalStamina : 20f;

    public event Action<float> StaminaChanged;
    public event Action PassedOut;
    public event Action Recovered;

    private CharacterMotor motor;
    private GameCharacter identity;
    private bool wasCritical;

    private UnitProfile Profile => identity != null ? identity.Profile : null;
    private string Name => identity != null ? identity.DisplayName : name;

    public float Efficiency
    {
        get
        {
            if (IsUnconscious || Stamina <= 0f) return 0f;
            UnitProfile p = Profile;
            if (p == null) return 1f;
            if (Stamina > p.highThreshold) return p.highEfficiency;
            if (Stamina > p.lowThreshold) return p.midEfficiency;
            return p.lowEfficiency;
        }
    }

    private void Awake()
    {
        motor = GetComponent<CharacterMotor>();
        identity = GetComponent<GameCharacter>();
        if (clock == null) clock = GameRefs.Clock;
        Stamina = Mathf.Clamp(initialStamina, 0f, 100f);
    }

    private void Start()
    {
        StaminaChanged?.Invoke(Stamina);
        if (Stamina <= 0f) PassOut();
    }

    public void SetActivity(CharacterActivity a)
    {
        if (IsUnconscious && a != CharacterActivity.Sleeping && a != CharacterActivity.Treating) return;
        Activity = a;
    }

    private void Update()
    {
        if (clock == null) return;
        float dh = clock.DeltaHours;
        if (dh <= 0f) return;
        if (IsUnconscious && Activity != CharacterActivity.Sleeping) return;
        if (motor.IsClimbing) return;

        UnitProfile p = Profile;
        if (p == null) return;

        float perHour = Activity switch
        {
            CharacterActivity.Working => -p.workDrain,
            CharacterActivity.Cooking => -p.workDrain,
            CharacterActivity.Sleeping => p.sleepRecovery,
            _ => -p.awakeDrain
        };

        Stamina = Mathf.Clamp(Stamina + perHour * dh, 0f, 100f);
        StaminaChanged?.Invoke(Stamina);

        bool critical = !IsUnconscious && Stamina > 0f && Stamina <= p.criticalStamina;
        if (critical && !wasCritical)
            GameToast.Show($"{Name}: критическа€ усталость ({Mathf.CeilToInt(Stamina)})", NotificationType.Warning);
        wasCritical = critical;

        if (Stamina <= 0f && !IsUnconscious) PassOut();
    }

    private void PassOut()
    {
        IsUnconscious = true;
        Activity = CharacterActivity.Awake;
        wasCritical = false;
        PassedOut?.Invoke();
        GameToast.Show($"{Name} потер€л сознание", NotificationType.Danger);
        motor.SetKnockedOut(true);
    }

    public void WakeUp()
    {
        if (!IsUnconscious) return;
        IsUnconscious = false;
        Activity = CharacterActivity.Awake;
        wasCritical = false;
        Recovered?.Invoke();
        GameToast.Show($"{Name} пришЄл в себ€", NotificationType.Success);
    }

    // Ћечение начисл€ет палатка, а не сам юнит Ч скорость зависит от наличи€ врача.
    public void AddStamina(float amount)
    {
        if (amount <= 0f) return;
        Stamina = Mathf.Clamp(Stamina + amount, 0f, 100f);
        StaminaChanged?.Invoke(Stamina);
    }

    public void RestoreValues(float stamina, bool unconscious)
    {
        Stamina = Mathf.Clamp(stamina, 0f, 100f);
        IsUnconscious = unconscious;
        Activity = CharacterActivity.Awake;
        wasCritical = false;
        StaminaChanged?.Invoke(Stamina);
    }
}