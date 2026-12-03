using System;
using UnityEngine;
using UnityEngine.AI;

// Позы — данными. Решение принимает CharacterPoseResolver,
// здесь только плавное сведение весов и скорость проигрывания.
public class CharacterAnimation : MonoBehaviour
{
    [Serializable]
    public class PoseLayer
    {
        public CharacterPose pose;
        public int layerIndex = 1;
        public float fadeSpeed = 6f;
    }

    [SerializeField] private GameClock clock;
    [SerializeField] private string speedParameter = "Speed";

    [Header("Таблица поз: поза → слой Animator")]
    [SerializeField] private PoseLayer[] poseLayers = DefaultLayers();

    [Header("Ходьба")]
    [SerializeField] private float walkClipReferenceSpeed = 1.6f;
    [SerializeField] private float maxPlayback = 8f;

    [Header("Лазание")]
    [SerializeField] private float climbPlaybackScale = 1f;
    [SerializeField] private string climbDirectionParameter = "ClimbDir";
    [SerializeField] private string climbStateName = "ClimbingLadder";
    [SerializeField] private bool resetClimbPhase = true;

    [Header("Что считать работой")]
    [SerializeField] private bool workAnimInGarden = true;
    [SerializeField] private bool waterAnimWhileWalking = false;

    [SerializeField] private float emptyThreshold = 0.05f;

    public float WorkLayerWeight => WeightOf(CharacterPose.Work);

    private Animator animator;
    private GameCharacter character;
    private CarryProp carryProp;
    private NavMeshAgent agent;
    private float[] weights;
    private int speedHash, climbDirHash, climbStateHash;
    private bool wasClimbing;

    private static PoseLayer[] DefaultLayers() => new PoseLayer[]
    {
        new PoseLayer { pose = CharacterPose.Carry, layerIndex = 1, fadeSpeed = 6f },
        new PoseLayer { pose = CharacterPose.Work,  layerIndex = 2, fadeSpeed = 5f },
        new PoseLayer { pose = CharacterPose.Sleep, layerIndex = 3, fadeSpeed = 5f },
        new PoseLayer { pose = CharacterPose.Down,  layerIndex = 4, fadeSpeed = 5f },
        new PoseLayer { pose = CharacterPose.Water, layerIndex = 5, fadeSpeed = 6f },
        new PoseLayer { pose = CharacterPose.Climb, layerIndex = 6, fadeSpeed = 8f },
        new PoseLayer { pose = CharacterPose.Cook,  layerIndex = 7, fadeSpeed = 5f },
    };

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

        if (clock == null) clock = GameRefs.Clock;

        speedHash = Animator.StringToHash(speedParameter);
        climbDirHash = Animator.StringToHash(climbDirectionParameter);
        climbStateHash = Animator.StringToHash(climbStateName);

        if (poseLayers == null || poseLayers.Length == 0) poseLayers = DefaultLayers();
        weights = new float[poseLayers.Length];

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

        bool boxInHands = carryProp != null
            ? carryProp.IsBoxVisible
            : character.Brain != null && character.Brain.CarriedFood > emptyThreshold
              && !character.Motor.IsBodyDown && !character.Stats.IsUnconscious;

        CharacterPose want = CharacterPoseResolver.Resolve(
            character, boxInHands, workAnimInGarden, waterAnimWhileWalking);

        bool climbing = want == CharacterPose.Climb;
        float climbW = climbing ? character.Motor.ClimbPoseWeight : 0f;

        for (int i = 0; i < poseLayers.Length; i++)
        {
            PoseLayer pl = poseLayers[i];

            if (climbing && pl.pose != CharacterPose.Climb)
            {
                weights[i] = 0f;   // лазание перекрывает всё мгновенно
            }
            else
            {
                float target = pl.pose == CharacterPose.Climb
                    ? climbW
                    : (!climbing && pl.pose == want ? 1f : 0f);
                weights[i] = Mathf.MoveTowards(weights[i], target,
                    Time.unscaledDeltaTime * Mathf.Max(0.01f, pl.fadeSpeed));
            }

            SetLayer(pl.layerIndex, weights[i]);
        }

        if (climbing)
        {
            animator.SetFloat(climbDirHash, character.Motor.IsClimbingUp ? 1f : -1f);

            int climbLayer = LayerOf(CharacterPose.Climb);
            if (!wasClimbing && resetClimbPhase && climbLayer > 0)
                animator.Play(climbStateHash, climbLayer, 0f);
            wasClimbing = true;

            animator.SetFloat(speedHash, (1f - climbW) * 0.7f);
            animator.speed = Mathf.Clamp(
                mult * Mathf.Lerp(1f, Mathf.Max(0.05f, climbPlaybackScale), climbW), 0f, maxPlayback);
            return;
        }

        wasClimbing = false;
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
    }

    private int LayerOf(CharacterPose pose)
    {
        for (int i = 0; i < poseLayers.Length; i++)
            if (poseLayers[i].pose == pose) return poseLayers[i].layerIndex;
        return -1;
    }

    private float WeightOf(CharacterPose pose)
    {
        for (int i = 0; i < poseLayers.Length; i++)
            if (poseLayers[i].pose == pose) return weights[i];
        return 0f;
    }

    private void SetLayer(int index, float weight)
    {
        if (index > 0 && index < animator.layerCount) animator.SetLayerWeight(index, weight);
    }
}