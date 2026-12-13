using System;
using UnityEngine;
using UnityEngine.AI;

// Позы — данными. Главная поза от резолвера + независимые позы ношения по каналам рук.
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
        [Tooltip("Одноразовый жест: клип перезапускается при входе в позу.")]
        public bool oneShot = false;
        [Tooltip("Стартовать с конца клипа. ТОЛЬКО для обратного проигрывания (Speed = -1).")]
        public bool startAtEnd = false;
        [Tooltip("Имя состояния на слое. Пусто = берём текущее (годится лишь для слоя с одним состоянием).")]
        public string stateName = "";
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

    [Header("Отладка (смотреть в Play)")]
    [SerializeField] private string dbgPrimary = "";
    [SerializeField] private string dbgHolds = "";

    [Header("Отладка реверса (смотреть в Play)")]
    [SerializeField] private int dbgLayerCount;
    [SerializeField] private bool dbgPutLayerOk;
    [SerializeField] private float dbgPutTime;
    [SerializeField] private float dbgPutWeight;

    public float WorkLayerWeight => WeightOf(CharacterPose.Work);

    private Animator animator;
    private GameCharacter character;
    private CharacterHands hands;
    private CarryProp carryProp;
    private NavMeshAgent agent;
    private float[] weights;
    private float[] targets;
    private float[] prevTargets;
    private int speedHash, climbDirHash, climbStateHash;
    private bool wasClimbing;

    private static PoseLayer[] DefaultLayers() => new PoseLayer[]
    {
        new PoseLayer { pose = CharacterPose.Carry,   layerIndex = 1,  fadeSpeed = 6f, channel = PoseChannel.UpperBody },
        new PoseLayer { pose = CharacterPose.Work,    layerIndex = 2,  fadeSpeed = 5f, channel = PoseChannel.UpperBody },
        new PoseLayer { pose = CharacterPose.Sleep,   layerIndex = 3,  fadeSpeed = 5f, channel = PoseChannel.Body },
        new PoseLayer { pose = CharacterPose.Down,    layerIndex = 4,  fadeSpeed = 5f, channel = PoseChannel.Body },
        new PoseLayer { pose = CharacterPose.Water,   layerIndex = 5,  fadeSpeed = 6f, channel = PoseChannel.UpperBody },
        new PoseLayer { pose = CharacterPose.Climb,   layerIndex = 6,  fadeSpeed = 8f, channel = PoseChannel.Body },
        new PoseLayer { pose = CharacterPose.Cook,    layerIndex = 7,  fadeSpeed = 5f, channel = PoseChannel.RightArm },
        new PoseLayer { pose = CharacterPose.Serve,   layerIndex = 8,  fadeSpeed = 8f, channel = PoseChannel.LeftArm,  oneShot = true },
        new PoseLayer { pose = CharacterPose.HoldCup, layerIndex = 10, fadeSpeed = 6f, channel = PoseChannel.LeftArm },
        new PoseLayer { pose = CharacterPose.Ladle,   layerIndex = 11, fadeSpeed = 6f, channel = PoseChannel.RightArm, oneShot = true },
        new PoseLayer { pose = CharacterPose.PutCup,  layerIndex = 12, fadeSpeed = 8f, channel = PoseChannel.LeftArm,  oneShot = true, startAtEnd = true },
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
        weights = new float[poseLayers.Length];
        targets = new float[poseLayers.Length];
        prevTargets = new float[poseLayers.Length];

        if (animator == null)
        {
            Debug.LogWarning($"{name}: CharacterAnimation не нашёл Animator.", this);
            enabled = false;
            return;
        }
        animator.applyRootMotion = false;
    }

    // Нормализованное время клипа на слое позы. Для ожидания факта окончания жеста.
    public float PoseNormalizedTime(CharacterPose pose)
    {
        int i = IndexOf(pose);
        if (i < 0 || animator == null) return 0f;
        int layer = poseLayers[i].layerIndex;
        if (layer <= 0 || layer >= animator.layerCount) return 0f;
        return animator.GetCurrentAnimatorStateInfo(layer).normalizedTime;
    }

    private static bool Overlaps(PoseChannel a, PoseChannel b)
    {
        if (a == PoseChannel.Body || b == PoseChannel.Body) return true;
        if (a == PoseChannel.UpperBody || b == PoseChannel.UpperBody) return true;
        return a == b;
    }

    private static PoseChannel Merge(PoseChannel a, PoseChannel b)
    {
        if (a == PoseChannel.Body || b == PoseChannel.Body) return PoseChannel.Body;
        if (a == b) return a;
        return PoseChannel.UpperBody;
    }

    private int IndexOf(CharacterPose pose)
    {
        for (int i = 0; i < poseLayers.Length; i++)
            if (poseLayers[i].pose == pose) return i;
        return -1;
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

        bool cupInHand = hands != null && hands.HeldCup != null;
        bool climbing = want == CharacterPose.Climb;
        float climbW = climbing ? character.Motor.ClimbPoseWeight : 0f;

        for (int i = 0; i < poseLayers.Length; i++) targets[i] = 0f;

        dbgPrimary = want.ToString();
        dbgHolds = "";

        if (climbing)
        {
            int ci = IndexOf(CharacterPose.Climb);
            if (ci >= 0) targets[ci] = climbW;
        }
        else
        {
            int primary = IndexOf(want);
            bool anyClaim = false;
            PoseChannel claimed = PoseChannel.Body;

            if (primary >= 0)
            {
                targets[primary] = 1f;
                claimed = poseLayers[primary].channel;
                anyClaim = true;
            }

            if (cupInHand)
            {
                int h = IndexOf(CharacterPose.HoldCup);
                if (h >= 0 && h != primary)
                {
                    PoseChannel hc = poseLayers[h].channel;
                    if (!anyClaim || !Overlaps(hc, claimed))
                    {
                        targets[h] = 1f;
                        claimed = anyClaim ? Merge(claimed, hc) : hc;
                        anyClaim = true;
                        dbgHolds = "HoldCup";
                    }
                }
            }
        }

        // Перезапуск одноразовых клипов. Играем ИМЕННО НАЗВАННОЕ состояние, если оно задано.
        for (int i = 0; i < poseLayers.Length; i++)
        {
            PoseLayer pl = poseLayers[i];

            if (pl.oneShot && targets[i] > 0.5f && prevTargets[i] <= 0.5f)
            {
                int layer = pl.layerIndex;
                if (layer > 0 && layer < animator.layerCount)
                {
                    int hash = 0;

                    if (!string.IsNullOrEmpty(pl.stateName))
                    {
                        int named = Animator.StringToHash(pl.stateName);
                        if (animator.HasState(layer, named)) hash = named;
                        else Debug.LogWarning($"{name}: на слое {layer} ('{animator.GetLayerName(layer)}') " +
                                              $"нет состояния '{pl.stateName}'.", this);
                    }

                    if (hash == 0) hash = animator.GetCurrentAnimatorStateInfo(layer).shortNameHash;

                    if (hash != 0)
                        animator.Play(hash, layer, pl.startAtEnd ? 0.999f : 0f);
                }
            }

            prevTargets[i] = targets[i];
        }

        for (int i = 0; i < poseLayers.Length; i++)
        {
            PoseLayer pl = poseLayers[i];

            if (climbing && pl.pose != CharacterPose.Climb) weights[i] = 0f;
            else weights[i] = Mathf.MoveTowards(weights[i], targets[i],
                Time.unscaledDeltaTime * Mathf.Max(0.01f, pl.fadeSpeed));

            SetLayer(pl.layerIndex, weights[i]);
        }

        // Отладка реверса
        dbgLayerCount = animator.layerCount;
        int putIdx = IndexOf(CharacterPose.PutCup);
        if (putIdx >= 0)
        {
            int lay = poseLayers[putIdx].layerIndex;
            dbgPutLayerOk = lay > 0 && lay < animator.layerCount;
            dbgPutWeight = weights[putIdx];
            dbgPutTime = dbgPutLayerOk ? animator.GetCurrentAnimatorStateInfo(lay).normalizedTime : -1f;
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
        int i = IndexOf(pose);
        return i >= 0 ? poseLayers[i].layerIndex : -1;
    }

    private float WeightOf(CharacterPose pose)
    {
        int i = IndexOf(pose);
        return i >= 0 ? weights[i] : 0f;
    }

    private void SetLayer(int index, float weight)
    {
        if (index > 0 && index < animator.layerCount) animator.SetLayerWeight(index, weight);
    }

    [ContextMenu("Диагностика слоя PutCup")]
    private void DumpPutCup()
    {
        if (animator == null)
        {
            animator = GetComponent<Animator>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
        }
        if (animator == null) { Debug.LogWarning($"{name}: Animator не найден.", this); return; }

        int idx = IndexOf(CharacterPose.PutCup);
        if (idx < 0) { Debug.LogWarning($"{name}: нет строки PutCup в Pose Layers.", this); return; }

        PoseLayer pl = poseLayers[idx];
        int lay = pl.layerIndex;
        if (lay <= 0 || lay >= animator.layerCount)
        { Debug.LogWarning($"{name}: слой {lay} не существует.", this); return; }

        Debug.Log($"=== PutCup → слой {lay} '{animator.GetLayerName(lay)}' ===", this);
        Debug.Log($"weight={animator.GetLayerWeight(lay):0.00} | oneShot={pl.oneShot} | " +
                  $"startAtEnd={pl.startAtEnd} | stateName='{pl.stateName}' | канал={pl.channel}", this);
        Debug.Log($"avatar humanoid={(animator.avatar != null && animator.avatar.isHuman)}", this);

        AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(lay);
        for (int i = 0; i < clips.Length; i++)
        {
            AnimationClip c = clips[i].clip;
            if (c == null) continue;
            Debug.Log($"играет клип '{c.name}' | len={c.length:0.00} | humanMotion={c.humanMotion} | " +
                      $"loop={c.isLooping} | legacy={c.legacy}", this);
        }

        AnimatorStateInfo st = animator.GetCurrentAnimatorStateInfo(lay);
        Debug.Log($"normalizedTime={st.normalizedTime:0.000} | speedMultiplier={st.speedMultiplier:0.00} | loop={st.loop}", this);

#if UNITY_EDITOR
        UnityEditor.Animations.AnimatorController ctrl =
            animator.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
        if (ctrl == null)
        {
            AnimatorOverrideController ovr = animator.runtimeAnimatorController as AnimatorOverrideController;
            if (ovr != null)
                ctrl = ovr.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
        }

        if (ctrl == null) { Debug.Log("Контроллер не читается в редакторе.", this); return; }
        if (lay >= ctrl.layers.Length) { Debug.Log("Слой вне контроллера.", this); return; }

        UnityEditor.Animations.AnimatorControllerLayer L = ctrl.layers[lay];
        Debug.Log($"blending={L.blendingMode} | маска={(L.avatarMask != null ? L.avatarMask.name : "НЕТ МАСКИ")}", this);

        if (L.avatarMask != null)
        {
            AvatarMask m = L.avatarMask;
            Debug.Log($"маска: LeftArm={m.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftArm)} " +
                      $"LeftFingers={m.GetHumanoidBodyPartActive(AvatarMaskBodyPart.LeftFingers)} " +
                      $"RightArm={m.GetHumanoidBodyPartActive(AvatarMaskBodyPart.RightArm)} " +
                      $"Body={m.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Body)} " +
                      $"Head={m.GetHumanoidBodyPartActive(AvatarMaskBodyPart.Head)}", this);
        }

        UnityEditor.Animations.AnimatorState def = L.stateMachine.defaultState;
        foreach (UnityEditor.Animations.ChildAnimatorState cs in L.stateMachine.states)
        {
            UnityEditor.Animations.AnimatorState s = cs.state;
            AnimationClip c = s.motion as AnimationClip;
            Debug.Log($"состояние '{s.name}'{(s == def ? "   [DEFAULT]" : "")} | speed={s.speed} | " +
                      $"motion={(c != null ? c.name : "ПУСТО")} | humanMotion={(c != null && c.humanMotion)}", this);
        }
#endif
    }
}