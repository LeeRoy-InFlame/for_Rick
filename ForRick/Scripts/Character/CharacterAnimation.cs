using UnityEngine;
using UnityEngine.AI;

// Ходьба — от реальной скорости. Carry / Work / Water / Sleep / Down / Climb — от состояния.
public class CharacterAnimation : MonoBehaviour
{
    [SerializeField] private GameClock clock;
    [SerializeField] private string speedParameter = "Speed";

    [Header("Слои Animator")]
    [SerializeField] private int carryLayerIndex = 1;
    [SerializeField] private int workLayerIndex = 2;
    [SerializeField] private int sleepLayerIndex = 3;
    [SerializeField] private int downLayerIndex = 4;
    [SerializeField] private int waterLayerIndex = 5;
    [SerializeField] private int climbLayerIndex = 6;

    [Header("Ходьба")]
    [SerializeField] private float walkClipReferenceSpeed = 1.6f;
    [SerializeField] private float maxPlayback = 8f;

    [Tooltip("Подгони, чтобы руки попадали в ступеньки.")]
    [SerializeField] private float climbPlaybackScale = 1f;

    [Header("Направление лазания")]
    [SerializeField] private string climbDirectionParameter = "ClimbDir";
    [SerializeField] private string climbStateName = "ClimbingLadder";
    [Tooltip("Сбрасывать фазу анимации в начале каждого лазания — руки стартуют одинаково.")]
    [SerializeField] private bool resetClimbPhase = true;

    [Header("Плавность поз")]
    [SerializeField] private float carryFadeSpeed = 6f;
    [SerializeField] private float workFadeSpeed = 5f;
    [SerializeField] private float poseFadeSpeed = 5f;
    [SerializeField] private float waterFadeSpeed = 6f;
    [SerializeField] private float climbFadeSpeed = 8f;

    [Header("Работа и полив")]
    [SerializeField] private bool workAnimInGarden = true;
    [SerializeField] private bool waterAnimWhileWalking = false;

    [SerializeField] private float emptyThreshold = 0.05f;

    public float WorkLayerWeight => workWeight;

    private Animator animator;
    private GameCharacter character;
    private CarryProp carryProp;
    private NavMeshAgent agent;
    private float carryWeight, workWeight, sleepWeight, downWeight, waterWeight, climbWeight;
    private int speedHash;
    private int climbDirHash;
    private int climbStateHash;
    private bool wasClimbing;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        character = GetComponent<GameCharacter>();
        if (character == null) character = GetComponentInParent<GameCharacter>();
        carryProp = GetComponent<CarryProp>();
        if (carryProp == null) carryProp = GetComponentInParent<CarryProp>();
        agent = GetComponent<NavMeshAgent>();
        if (agent == null) agent = GetComponentInParent<NavMeshAgent>();
        if (clock == null) clock = FindFirstObjectByType<GameClock>();

        speedHash = Animator.StringToHash(speedParameter);
        climbDirHash = Animator.StringToHash(climbDirectionParameter);
        climbStateHash = Animator.StringToHash(climbStateName);

        if (animator == null)
        {
            Debug.LogWarning($"{name}: CharacterAnimation не нашёл Animator.", this);
            enabled = false;
            return;
        }
        animator.applyRootMotion = false;
    }

    private void Update()
    {
        if (animator == null || character == null) return;

        float mult = clock != null ? clock.SpeedMultiplier : 1f;
        if (mult <= 0f) { animator.speed = 0f; return; }

        CharacterBrain b = character.Brain;
        bool unconscious = character.Stats.IsUnconscious;
        bool climbing = character.Motor.IsClimbing;
        bool bodyUsable = !character.Motor.IsBodyDown && !unconscious && !climbing;

        // ---------- ЛАЗАНИЕ: вес позы даёт мотор, направление — тоже ----------
        if (climbing)
        {
            float w = character.Motor.ClimbPoseWeight;
            climbWeight = w;
            SetLayer(climbLayerIndex, w);

            // Вверх — клип вперёд, вниз — клип назад.
            animator.SetFloat(climbDirHash, character.Motor.IsClimbingUp ? 1f : -1f);

            // Начало лазания: сбрасываем фазу, чтобы руки не хватали воздух вразнобой.
            if (!wasClimbing && resetClimbPhase)
                animator.Play(climbStateHash, climbLayerIndex, 0f);
            wasClimbing = true;

            // На сходе подмешиваем ходьбу, чтобы не карабкался по воздуху.
            animator.SetFloat(speedHash, (1f - w) * 0.7f);
            animator.speed = Mathf.Clamp(mult * Mathf.Lerp(1f, Mathf.Max(0.05f, climbPlaybackScale), w), 0f, maxPlayback);

            SetLayer(sleepLayerIndex, 0f); SetLayer(downLayerIndex, 0f);
            SetLayer(workLayerIndex, 0f); SetLayer(waterLayerIndex, 0f); SetLayer(carryLayerIndex, 0f);
            sleepWeight = downWeight = workWeight = waterWeight = carryWeight = 0f;
            return;
        }

        wasClimbing = false;
        climbWeight = 0f;
        SetLayer(climbLayerIndex, 0f);
        animator.SetFloat(climbDirHash, 1f);

        float velocity = 0f, commanded = 1f;
        if (agent != null && agent.enabled && agent.isOnNavMesh)
        {
            velocity = agent.velocity.magnitude;
            commanded = Mathf.Max(0.01f, agent.speed);
        }

        float move01 = Mathf.Clamp01(velocity / commanded);
        animator.SetFloat(speedHash, move01, 0.08f, Time.deltaTime);
        float walkPlayback = velocity / Mathf.Max(0.05f, walkClipReferenceSpeed);
        animator.speed = Mathf.Clamp(Mathf.Lerp(mult, walkPlayback, move01), 0f, maxPlayback);

        // ---------- СОН / ОБМОРОК ----------
        bool inBed = b != null && b.State == CharacterState.Sleeping;
        bool onGround = unconscious && !inBed;
        sleepWeight = Mathf.MoveTowards(sleepWeight, inBed ? 1f : 0f, Time.unscaledDeltaTime * poseFadeSpeed);
        downWeight = Mathf.MoveTowards(downWeight, onGround ? 1f : 0f, Time.unscaledDeltaTime * poseFadeSpeed);
        SetLayer(sleepLayerIndex, sleepWeight);
        SetLayer(downLayerIndex, downWeight);
        bool lying = sleepWeight > 0.5f || downWeight > 0.5f;

        // ---------- ПОЛИВ ----------
        bool waterTask = b != null && b.CurrentGardenTask == GardenTask.Water;
        bool wateringNow = waterTask && b.State == CharacterState.GardenWorking;
        bool wateringWalk = waterAnimWhileWalking && waterTask && b.State == CharacterState.GoingToGarden;
        bool watering = bodyUsable && !lying && (wateringNow || wateringWalk);
        waterWeight = Mathf.MoveTowards(waterWeight, watering ? 1f : 0f, Time.unscaledDeltaTime * waterFadeSpeed);
        SetLayer(waterLayerIndex, waterWeight);

        // ---------- РАБОТА ----------
        bool gardenWork = workAnimInGarden && b != null &&
                          b.State == CharacterState.GardenWorking &&
                          b.CurrentGardenTask != GardenTask.Water;
        bool working = bodyUsable && !lying && waterWeight <= 0.5f && b != null &&
                       (b.State == CharacterState.Working || gardenWork);
        workWeight = Mathf.MoveTowards(workWeight, working ? 1f : 0f, Time.unscaledDeltaTime * workFadeSpeed);
        SetLayer(workLayerIndex, workWeight);

        // ---------- ПЕРЕНОСКА ----------
        bool boxInHands = carryProp != null
            ? carryProp.IsBoxVisible
            : b != null && b.CarriedFood > emptyThreshold && bodyUsable;
        if (workWeight > 0.5f || waterWeight > 0.5f || lying) boxInHands = false;
        carryWeight = Mathf.MoveTowards(carryWeight, boxInHands ? 1f : 0f, Time.unscaledDeltaTime * carryFadeSpeed);
        SetLayer(carryLayerIndex, carryWeight);
    }

    private void SetLayer(int index, float weight)
    {
        if (index > 0 && index < animator.layerCount) animator.SetLayerWeight(index, weight);
    }
}