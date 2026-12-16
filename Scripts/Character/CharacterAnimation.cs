using System;
using UnityEngine;
using UnityEngine.AI;

// Позы — данными. Override-слои применяются последовательно, поэтому кроссфейд ведётся
// ПО ПОРЯДКУ СЛОЁВ: нижний держит вес 1, верхний несёт фейд. База не просвечивает.
public class CharacterAnimation : MonoBehaviour
{
    public enum PoseChannel { Body, UpperBody, LeftArm, RightArm }

    [Serializable]
    public class PoseLayer
    {
        public CharacterPose pose;
        public int layerIndex = 1;
        public float fadeSpeed = 6f;
        [Tooltip("Какие кости занимает поза. Пересекающиеся каналы не играют вместе.")]
        public PoseChannel channel = PoseChannel.UpperBody;
        [Tooltip("Имя состояния на слое. Пусто = берём текущее.")]
        public string stateName = "";
    }

    [SerializeField] private GameClock clock;
    [SerializeField] private string speedParameter = "Speed";

    [Header("Таблица поз: поза → слой Animator")]
    [SerializeField] private PoseLayer[] poseLayers = DefaultLayers();

    [Header("Ходьба")]
    [SerializeField] private float walkClipReferenceSpeed = 1.6f;
    [SerializeField] private float maxPlayback = 8f;
    [SerializeField] private float baseBlendTime = 0.08f;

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
    private CharacterHands hands;
    private CarryProp carryProp;
    private NavMeshAgent agent;

    private float[] fade01, weights, targets, prevTargets, layerWeight;
    private bool[] finished, managed, rowLoops;
    private int[] restartFrame, stateHash;

    private int speedHash, climbDirHash, climbStateHash;
    private bool wasClimbing, validated;

    private static PoseLayer[] DefaultLayers() => new PoseLayer[]
    {
        new PoseLayer { pose = CharacterPose.Carry,   layerIndex = 1, channel = PoseChannel.UpperBody },
        new PoseLayer { pose = CharacterPose.Work,    layerIndex = 2, fadeSpeed = 5f, channel = PoseChannel.UpperBody },
        new PoseLayer { pose = CharacterPose.Sleep,   layerIndex = 3, fadeSpeed = 5f, channel = PoseChannel.Body },
        new PoseLayer { pose = CharacterPose.Down,    layerIndex = 4, fadeSpeed = 5f, channel = PoseChannel.Body },
        new PoseLayer { pose = CharacterPose.Water,   layerIndex = 5, channel = PoseChannel.UpperBody },
        new PoseLayer { pose = CharacterPose.Climb,   layerIndex = 6, fadeSpeed = 8f, channel = PoseChannel.Body },
        new PoseLayer { pose = CharacterPose.Cook,    layerIndex = 7, fadeSpeed = 5f, channel = PoseChannel.RightArm },
        new PoseLayer { pose = CharacterPose.HoldCup, layerIndex = 9, fadeSpeed = 5f, channel = PoseChannel.UpperBody, stateName = "HoldCup" },
        new PoseLayer { pose = CharacterPose.Ladle,   layerIndex = 10, fadeSpeed = 5f, channel = PoseChannel.UpperBody, stateName = "Serving" },
        new PoseLayer { pose = CharacterPose.TakeCup, layerIndex = 11, fadeSpeed = 6f, channel = PoseChannel.UpperBody, stateName = "TakeCup" },
        new PoseLayer { pose = CharacterPose.Drink,   layerIndex = 12, fadeSpeed = 5f, channel = PoseChannel.UpperBody, stateName = "DrinkLoop" },
        new PoseLayer { pose = CharacterPose.PutCup,  layerIndex = 13, fadeSpeed = 6f, channel = PoseChannel.UpperBody, stateName = "PutCup" },
    };

    private void Awake()
    {
        animator = GetComponent<Animator>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        character = GetComponent<GameCharacter>();
        if (character == null) character = GetComponentInParent<GameCharacter>();

        hands = GetComponent<CharacterHands>();
        if (hands == null) hands = GetComponentInParent<CharacterHands>();
        if (hands == null) hands = GetComponentInChildren<CharacterHands>(true);

        carryProp = GetComponent<CarryProp>();
        if (carryProp == null) carryProp = GetComponentInParent<CarryProp>();

        agent = GetComponent<NavMeshAgent>();
        if (agent == null) agent = GetComponentInParent<NavMeshAgent>();

        if (clock == null) clock = GameRefs.Clock;

        speedHash = Animator.StringToHash(speedParameter);
        climbDirHash = Animator.StringToHash(climbDirectionParameter);
        climbStateHash = Animator.StringToHash(climbStateName);

        if (poseLayers == null || poseLayers.Length == 0) poseLayers = DefaultLayers();
        int n = poseLayers.Length;
        fade01 = new float[n];
        weights = new float[n];
        targets = new float[n];
        prevTargets = new float[n];
        finished = new bool[n];
        restartFrame = new int[n];
        stateHash = new int[n];
        rowLoops = new bool[n];

        if (animator == null)
        {
            Debug.LogWarning($"{name}: CharacterAnimation не нашёл Animator.", this);
            enabled = false;
            return;
        }
        animator.applyRootMotion = false;

        managed = new bool[animator.layerCount];
        layerWeight = new float[animator.layerCount];
        for (int i = 0; i < n; i++)
        {
            int lay = poseLayers[i].layerIndex;
            if (lay > 0 && lay < managed.Length) managed[lay] = true;
        }
    }

    private void ValidateTable()
    {
        int n = poseLayers.Length;

#if UNITY_EDITOR
        UnityEditor.Animations.AnimatorController ctrl =
            animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
        if (ctrl == null)
        {
            AnimatorOverrideController ovr = animator.runtimeAnimatorController as AnimatorOverrideController;
            if (ovr != null)
                ctrl = ovr.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
        }
#endif

        Debug.Log($"[{name}] слоёв: {animator.layerCount}. Сверка поз:", this);

        for (int i = 0; i < n; i++)
        {
            PoseLayer pl = poseLayers[i];
            int lay = pl.layerIndex;

            if (lay <= 0 || lay >= animator.layerCount)
            {
                Debug.LogWarning($"  {pl.pose} → слой {lay} НЕ СУЩЕСТВУЕТ", this);
                continue;
            }

            if (!string.IsNullOrEmpty(pl.stateName))
            {
                int hash = Animator.StringToHash(pl.stateName);
                if (animator.HasState(lay, hash)) stateHash[i] = hash;
                else
                {
                    stateHash[i] = 0;
                    Debug.LogWarning($"  {pl.pose}: на слое '{animator.GetLayerName(lay)}' " +
                                     $"нет состояния '{pl.stateName}' — беру текущее.", this);
                }
            }

            bool loopKnown = false;

#if UNITY_EDITOR
            if (ctrl != null && lay < ctrl.layers.Length)
            {
                UnityEditor.Animations.AnimatorControllerLayer L = ctrl.layers[lay];
                UnityEditor.Animations.AnimatorState st = null;
                foreach (UnityEditor.Animations.ChildAnimatorState cs in L.stateMachine.states)
                    if (cs.state.name == pl.stateName) { st = cs.state; break; }
                if (st == null) st = L.stateMachine.defaultState;

                AnimationClip clip = st != null ? st.motion as AnimationClip : null;
                if (clip != null) { rowLoops[i] = clip.isLooping; loopKnown = true; }
            }
#endif

            if (!loopKnown)
            {
                AnimatorClipInfo[] info = animator.GetCurrentAnimatorClipInfo(lay);
                rowLoops[i] = info != null && info.Length > 0 && info[0].clip != null && info[0].clip.isLooping;
            }

            Debug.Log($"  {pl.pose} → слой {lay} '{animator.GetLayerName(lay)}' | " +
                      $"канал {pl.channel} | loop={rowLoops[i]}", this);
        }
    }

    public bool PoseFinished(CharacterPose pose)
    {
        int i = IndexOf(pose);
        return i >= 0 && finished[i];
    }

    public float PoseNormalizedTime(CharacterPose pose)
    {
        int i = IndexOf(pose);
        if (i < 0 || animator == null) return 0f;
        int lay = poseLayers[i].layerIndex;
        if (lay <= 0 || lay >= animator.layerCount) return 0f;
        return animator.GetCurrentAnimatorStateInfo(lay).normalizedTime;
    }

    private int IndexOf(CharacterPose pose)
    {
        for (int i = 0; i < poseLayers.Length; i++)
            if (poseLayers[i].pose == pose) return i;
        return -1;
    }

    private static bool Overlaps(PoseChannel a, PoseChannel b)
    {
        if (a == PoseChannel.Body || b == PoseChannel.Body) return true;
        if (a == PoseChannel.UpperBody || b == PoseChannel.UpperBody) return true;
        return a == b;
    }

    private static float Smooth01(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    private void Update()
    {
        if (animator == null || character == null) return;

        if (!validated) { validated = true; ValidateTable(); }

        float mult = clock != null ? clock.SpeedMultiplier : 1f;
        if (mult <= 0f) { animator.speed = 0f; return; }

        float fadeDt = Time.deltaTime * mult;
        int n = poseLayers.Length;

        bool boxInHands = carryProp != null
            ? carryProp.IsBoxVisible
            : character.Brain != null && character.Brain.CarriedFood > emptyThreshold
              && !character.Motor.IsBodyDown && !character.Stats.IsUnconscious;

        CharacterPose want = CharacterPoseResolver.Resolve(
            character, boxInHands, workAnimInGarden, waterAnimWhileWalking);

        bool climbing = want == CharacterPose.Climb;
        float climbW = climbing ? character.Motor.ClimbPoseWeight : 0f;

        for (int i = 0; i < n; i++) targets[i] = 0f;

        if (climbing)
        {
            int ci = IndexOf(CharacterPose.Climb);
            if (ci >= 0) targets[ci] = climbW;
        }
        else
        {
            int primary = IndexOf(want);
            if (primary >= 0) targets[primary] = 1f;

            if (hands != null && hands.HeldCup != null)
            {
                int h = IndexOf(CharacterPose.HoldCup);
                if (h >= 0 && h != primary)
                {
                    bool free = primary < 0 ||
                                !Overlaps(poseLayers[h].channel, poseLayers[primary].channel);
                    if (free) targets[h] = 1f;
                }
            }
        }

        // Перезапуск только жестов. Циклы не трогаем.
        for (int i = 0; i < n; i++)
        {
            bool now = targets[i] > 0.5f;
            bool was = prevTargets[i] > 0.5f;

            if (now && !was && !rowLoops[i])
            {
                int lay = poseLayers[i].layerIndex;
                if (lay > 0 && lay < animator.layerCount)
                {
                    int hash = stateHash[i];
                    if (hash == 0) hash = animator.GetCurrentAnimatorStateInfo(lay).shortNameHash;
                    if (hash != 0)
                    {
                        animator.Play(hash, lay, 0f);
                        restartFrame[i] = Time.frameCount;
                    }
                }
            }

            prevTargets[i] = targets[i];
        }

        if (climbing)
        {
            for (int i = 0; i < n; i++)
            {
                fade01[i] = targets[i];
                weights[i] = targets[i];
            }
        }
        else
        {
            for (int i = 0; i < n; i++)
            {
                PoseLayer pl = poseLayers[i];
                int li = pl.layerIndex;
                float step = fadeDt * Mathf.Max(0.01f, pl.fadeSpeed);

                if (targets[i] > 0.5f)
                {
                    // Нижний слой подкладываем СРАЗУ, если сверху гаснет старый:
                    // иначе между ними просветит базовая поза.
                    bool snap = false;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i) continue;
                        if (targets[j] > 0.5f) continue;
                        if (fade01[j] <= 0.001f) continue;
                        if (poseLayers[j].layerIndex > li) { snap = true; break; }
                    }

                    fade01[i] = snap ? 1f : Mathf.MoveTowards(fade01[i], 1f, step);
                }
                else
                {
                    // Держим вес, пока верхний новый слой не накрыл полностью.
                    bool hold = false;
                    for (int j = 0; j < n; j++)
                    {
                        if (j == i) continue;
                        if (targets[j] <= 0.5f) continue;
                        if (poseLayers[j].layerIndex <= li) continue;
                        if (fade01[j] < 0.999f) { hold = true; break; }
                    }

                    if (!hold) fade01[i] = Mathf.MoveTowards(fade01[i], 0f, step);
                }

                weights[i] = Smooth01(fade01[i]);
            }
        }

        for (int lay = 0; lay < animator.layerCount; lay++) layerWeight[lay] = 0f;
        for (int i = 0; i < n; i++)
        {
            int lay = poseLayers[i].layerIndex;
            if (lay > 0 && lay < layerWeight.Length)
                layerWeight[lay] = Mathf.Max(layerWeight[lay], weights[i]);
        }
        for (int lay = 1; lay < animator.layerCount; lay++)
            animator.SetLayerWeight(lay, managed[lay] ? layerWeight[lay] : 0f);

        for (int i = 0; i < n; i++)
        {
            if (targets[i] <= 0.5f) { finished[i] = false; continue; }
            if (Time.frameCount <= restartFrame[i] + 1) continue;

            int lay = poseLayers[i].layerIndex;
            if (lay <= 0 || lay >= animator.layerCount) continue;
            if (animator.GetCurrentAnimatorStateInfo(lay).normalizedTime >= 0.98f) finished[i] = true;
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
        animator.SetFloat(speedHash, move01, baseBlendTime / Mathf.Max(0.01f, mult), Time.deltaTime);

        float walkPlayback = velocity / Mathf.Max(0.05f, walkClipReferenceSpeed);
        animator.speed = Mathf.Clamp(Mathf.Lerp(mult, walkPlayback, move01), 0f, maxPlayback);
    }

    private int LayerOf(CharacterPose pose)
    {
        int i = IndexOf(pose);
        return i >= 0 ? poseLayers[i].layerIndex : -1;
    }

    private float WeightOf(CharacterPose pose)
    {
        int i = IndexOf(pose);
        return i >= 0 ? weights[i] : 0f;
    }
}