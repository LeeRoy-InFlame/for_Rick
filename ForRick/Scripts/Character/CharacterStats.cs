using System;
using UnityEngine;
using UnityEngine.TextCore.Text;

public enum CharacterActivity { Awake, Working, Sleeping, Eating }

[RequireComponent(typeof(CharacterMotor))]
public class CharacterStats : MonoBehaviour
{
    [SerializeField] private GameClock clock;
    [SerializeField] private StaminaSettings settings;
    [SerializeField, Range(0f, 100f)] private float initialStamina = 100f;

    public float Stamina { get; private set; }
    public bool IsUnconscious { get; private set; }
    public CharacterActivity Activity { get; private set; } = CharacterActivity.Awake;
    public float CriticalStamina => settings.criticalThreshold;

    public event Action<float> StaminaChanged;
    public event Action PassedOut;
    public event Action Recovered;

    private CharacterMotor motor;
    private GameCharacter identity;
    private bool wasCritical;

    private string Name => identity != null ? identity.DisplayName : name;

    public float Efficiency
    {
        get
        {
            if (IsUnconscious || Stamina <= 0f) return 0f;
            if (Stamina > settings.highThreshold) return 1f;
            if (Stamina > settings.lowThreshold) return settings.midEfficiency;
            return settings.lowEfficiency;
        }
    }

    private void Awake()
    {
        motor = GetComponent<CharacterMotor>();
        identity = GetComponent<GameCharacter>();
        if (clock == null) clock = FindFirstObjectByType<GameClock>();
        if (settings == null)
        {
            Debug.LogWarning($"{name}: не назначен StaminaSettings, использую стандартные цифры.", this);
            settings = ScriptableObject.CreateInstance<StaminaSettings>();
        }
        Stamina = Mathf.Clamp(initialStamina, 0f, 100f);
    }

    private void Start()
    {
        StaminaChanged?.Invoke(Stamina);
        if (Stamina <= 0f) PassOut();
    }

    public void SetActivity(CharacterActivity a)
    {
        if (IsUnconscious && a != CharacterActivity.Sleeping) return;
        Activity = a;
    }

    private void Update()
    {
        if (clock == null) return;
        float dh = clock.DeltaHours;
        if (dh <= 0f) return;
        if (IsUnconscious && Activity != CharacterActivity.Sleeping) return;
        if (motor.IsClimbing) return;
        if (dh <= 0f) return;

        float perHour = Activity switch
        {
            CharacterActivity.Working => -settings.workDrainPerHour,
            CharacterActivity.Sleeping => settings.sleepRecoverPerHour,
            _ => -settings.awakeDrainPerHour
        };

        Stamina = Mathf.Clamp(Stamina + perHour * dh, 0f, 100f);
        StaminaChanged?.Invoke(Stamina);

        bool critical = !IsUnconscious && Stamina > 0f && Stamina <= settings.criticalThreshold;
        if (critical && !wasCritical)
            GameToast.Show($"{Name}: критическая усталость ({Mathf.CeilToInt(Stamina)})", NotificationType.Warning);
        wasCritical = critical;

        if (Stamina <= 0f && !IsUnconscious) PassOut();
    }

    private void PassOut()
    {
        IsUnconscious = true;
        Activity = CharacterActivity.Awake;
        wasCritical = false;
        PassedOut?.Invoke();
        GameToast.Show($"{Name} потерял сознание", NotificationType.Danger);
        motor.SetKnockedOut(true);
    }

    public void WakeUp()
    {
        if (!IsUnconscious) return;
        IsUnconscious = false;
        Activity = CharacterActivity.Awake;
        wasCritical = false;
        Recovered?.Invoke();
        GameToast.Show($"{Name} пришёл в себя", NotificationType.Success);
    }
}