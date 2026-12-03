using System;
using UnityEngine;
using UnityEngine.AI;

// Ядро: агент, приказ идти/стоп, пауза и ускорение, обработка пути.
// Тело — в CharacterMotor.Body.cs, лазание — в .Climb.cs, толпа и сторож — в .Crowd.cs.
[RequireComponent(typeof(NavMeshAgent))]
public partial class CharacterMotor : MonoBehaviour
{
    [SerializeField] private GameClock clock;
    [SerializeField] private float pathWaitLimit = 0.6f;

    [Tooltip("Меньше — легче расходятся в узких местах. Ставь меньше радиуса запекания.")]
    [SerializeField] private float agentRadius = 0.35f;

    public event Action Arrived;
    public event Action BodyReady;
    public event Action MoveFailed;

    public bool IsMoving { get; private set; }
    public bool IsBodyDown => bodyDown;
    public bool IsClimbing => climbing;
    public float ClimbPoseWeight => climbPoseWeight;
    public bool IsClimbingUp => climbingUp;
    public bool IsWaitingLadder => waitingLadder;

    private NavMeshAgent agent;
    private bool warned;
    private bool carrying;
    private float noPathTimer;
    private Vector3 finalDestination;

    private GameCharacter identity;
    private UnitProfile fallbackProfile;

    // Читаем каждый раз: SetProfile может сменить профиль в рантайме.
    private UnitProfile profile => identity != null ? identity.Profile : fallbackProfile;

    private void Awake()
    {
        identity = GetComponent<GameCharacter>();
        fallbackProfile = identity != null ? null : ScriptableObject.CreateInstance<UnitProfile>();

        agent = GetComponent<NavMeshAgent>();
        if (clock == null) clock = GameRefs.Clock;

        agent.baseOffset = 1f;
        agent.radius = Mathf.Max(0.1f, agentRadius);
        agent.angularSpeed = 540f;
        agent.acceleration = 12f;
        agent.stoppingDistance = 0.25f;
        agent.autoBraking = true;
        agent.autoTraverseOffMeshLink = false;

        InitBody();
        InitCrowd();
    }

    private void OnDisable() { ReleaseLadder(); }
    private void OnDestroy() { ReleaseLadder(); }

    public void SetCarrying(bool value) => carrying = value;

    public void MoveTo(Vector3 point)
    {
        if (bodyDown || climbing || !agent.enabled) return;
        if (!agent.isOnNavMesh) { WarnOnce(); return; }

        resumeAfterClimb = null;
        noPathTimer = 0f;
        sidestepTimer = 0f;
        unstuckAttempts = 0;
        stuckTimer = 0f;
        stuckAnchor = transform.position;
        CancelDodge();
        finalDestination = point;

        agent.isStopped = clock != null && clock.SpeedMultiplier <= 0f;
        agent.SetDestination(point);
        IsMoving = true;
    }

    public void Stop()
    {
        // Лазание не прерываем — иначе персонаж зависнет между этажами.
        if (climbing) { stopAfterClimb = true; IsMoving = false; return; }

        resumeAfterClimb = null;
        noPathTimer = 0f;
        sidestepTimer = 0f;
        unstuckAttempts = 0;
        waitingLadder = false;
        CancelDodge();
        IsMoving = false;

        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
    }

    private void Update()
    {
        if (bodyDown || climbing || !agent.enabled) return;
        if (!agent.isOnNavMesh) { WarnOnce(); return; }

        // Приоритет: гружёный важнее, идущий важнее стоящего.
        agent.avoidancePriority = Mathf.Clamp(
            (carrying ? priorityLoaded : (IsMoving ? priorityMoving : priorityIdle)) + priorityJitter, 0, 99);

        if (agent.isOnOffMeshLink)
        {
            CancelDodge();
            OffMeshLinkData d = agent.currentOffMeshLinkData;
            Ladder l = Ladder.Find(d.startPos, d.endPos);
            if (l != null && !l.TryAcquire(this))
            {
                // Лестница занята — ждём очереди, сторож не срабатывает.
                waitingLadder = true;
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
                return;
            }
            waitingLadder = false;
            activeLadder = l;
            StartCoroutine(ClimbRoutine());
            return;
        }
        waitingLadder = false;

        float mult = clock != null ? clock.SpeedMultiplier : 1f;
        if (mult <= 0f) { agent.isStopped = true; agent.velocity = Vector3.zero; return; }

        agent.speed = Mathf.Max(0.1f, profile.moveSpeed) * mult * (carrying ? profile.loadedSpeedMul : 1f);

        TickCrowdTimers(mult);

        // Возобновление приказа после лестницы: путь считается кадр-два.
        if (resumeAfterClimb.HasValue)
        {
            Vector3 d = resumeAfterClimb.Value;
            resumeAfterClimb = null;
            finalDestination = d;
            agent.isStopped = false;
            agent.SetDestination(d);
            IsMoving = true;
            noPathTimer = 0f;
            return;
        }

        if (!IsMoving) { agent.isStopped = true; return; }

        agent.isStopped = false;

        TickDodge(mult);
        if (dodging) return;   // во время маневра не считаем прибытие и не дёргаем сторож

        if (agent.pathPending) { noPathTimer = 0f; return; }

        if (!agent.hasPath || agent.pathStatus == NavMeshPathStatus.PathInvalid)
        {
            noPathTimer += Time.deltaTime * mult;
            if (noPathTimer > pathWaitLimit)
            {
                noPathTimer = 0f;
                IsMoving = false;
                agent.isStopped = true;
                Debug.LogWarning($"{name}: путь не построен ({agent.pathStatus}).", this);
                MoveFailed?.Invoke();
            }
            return;
        }
        noPathTimer = 0f;

        if (agent.pathStatus == NavMeshPathStatus.PathPartial &&
            agent.remainingDistance <= agent.stoppingDistance + 0.05f)
        {
            IsMoving = false;
            agent.isStopped = true;
            Debug.LogWarning($"{name}: цель недостижима (частичный путь).", this);
            MoveFailed?.Invoke();
            return;
        }

        // Обходной маневр: промежуточную точку прибытием НЕ считаем.
        if (sidestepTimer > 0f)
        {
            sidestepTimer -= Time.deltaTime * mult;
            if (sidestepTimer <= 0f)
            {
                sidestepTimer = 0f;
                Repath(finalDestination);
            }
            TryUnstuck(mult);
            return;
        }

        if (agent.remainingDistance <= agent.stoppingDistance + 0.05f)
        {
            IsMoving = false;
            agent.isStopped = true;
            Arrived?.Invoke();
            return;
        }

        TryUnstuck(mult);
    }

    private void WarnOnce()
    {
        if (warned) return;
        warned = true;
        Debug.LogWarning($"{name}: агент не на NavMesh. Выдели Level и нажми Bake.", this);
    }

    public Vector3 Destination => finalDestination;

    public void Teleport(Vector3 position, float yaw)
    {
        StopAllCoroutines();
        CancelDodge();
        ReleaseLadder();
        resumeAfterClimb = null;
        noPathTimer = 0f;
        sidestepTimer = 0f;
        unstuckAttempts = 0;
        stuckTimer = 0f;
        IsMoving = false;
        waitingLadder = false;

        // Оборванная корутина могла оставить тело «лежащим» — приводим в стоячее принудительно.
        bodyDown = false;
        SetLyingCollider(false);
        if (agent != null) agent.enabled = true;

        transform.rotation = Quaternion.Euler(0f, yaw, 0f);

        if (agent != null && agent.enabled)
        {
            if (!agent.Warp(position - Vector3.up * agent.baseOffset)) transform.position = position;
            agent.ResetPath();
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
        else transform.position = position;

        stuckAnchor = transform.position;
    }
}