using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Ноги и тело: NavMesh, пауза/ускорение, лечь/встать, переноска, лазание, очередь и анти-пробка.
[RequireComponent(typeof(NavMeshAgent))]
public class CharacterMotor : MonoBehaviour
{
    [SerializeField] private GameClock clock;
    [SerializeField] private float baseSpeed = 2.0f;
    [SerializeField] private float bodyAnimDuration = 0.35f;
    [SerializeField, Range(0.3f, 1f)] private float carrySpeedMultiplier = 0.65f;
    [SerializeField] private float defaultClimbSpeed = 1.1f;
    [SerializeField] private float pathWaitLimit = 0.6f;

    [Header("Габариты и уклонение")]
    [Tooltip("Меньше — легче расходятся в узких местах. Ставь меньше радиуса запекания.")]
    [SerializeField] private float agentRadius = 0.35f;
    [SerializeField] private int priorityLoaded = 20;   // меньше число = важнее
    [SerializeField] private int priorityMoving = 45;
    [SerializeField] private int priorityIdle = 70;

    public enum CrowdMode
    {
        PassThrough,  // сквозь друг друга (RimWorld) — рекомендуется для колонии
        Avoid,        // честное уклонение, как было (для сравнения)
        Hybrid        // уклонение + проход сквозь при залипании
    }

    [Header("Толпа")]
    [SerializeField] private CrowdMode crowdMode = CrowdMode.PassThrough;
    [SerializeField] private float ghostDuration = 2.5f;
    [SerializeField] private float ghostCooldown = 4f;
    private float ghostTimer, ghostCooldownTimer;

    [Header("Сторож залипания")]
    [SerializeField] private float stuckCheckInterval = 1.2f;
    [SerializeField] private float stuckMinMove = 0.12f;
    [SerializeField] private float sidestepDuration = 0.7f;

    [Header("Коллайдер лежащего")]
    [SerializeField] private bool adjustColliderWhenLying = true;
    [SerializeField] private float lyingColliderHeight = 0.6f;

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
    private CapsuleCollider capsule;
    private bool warned, bodyDown, carrying, climbing, stopAfterClimb, climbingUp = true, waitingLadder;
    private float savedYaw, climbPoseWeight, noPathTimer;
    private Vector3? resumeAfterClimb;
    private float standColliderHeight = 2f;
    private Vector3 standColliderCenter = Vector3.zero;

    private int priorityJitter;
    private Ladder activeLadder;
    private Vector3 stuckAnchor;
    private float stuckTimer, sidestepTimer;
    private int unstuckAttempts;
    private Vector3 finalDestination;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (clock == null) clock = FindFirstObjectByType<GameClock>();
        agent.baseOffset = 1f;
        agent.radius = Mathf.Max(0.1f, agentRadius);
        agent.angularSpeed = 540f;
        agent.acceleration = 12f;
        agent.stoppingDistance = 0.25f;
        agent.autoBraking = true;
        agent.autoTraverseOffMeshLink = false;
        ApplyCrowdMode(false);

        // Разброс приоритетов, чтобы одинаковые агенты не вставали в симметричную пробку.
        priorityJitter = Mathf.Abs(GetInstanceID() % 5);

        capsule = GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            standColliderHeight = capsule.height;
            standColliderCenter = capsule.center;
        }
        stuckAnchor = transform.position;
    }

    // Уклонение affects только ДРУГИХ агентов. Стены и геометрия — всегда через NavMesh.
    private void ApplyCrowdMode(bool ghost)
    {
        if (agent == null) return;
        bool avoid = crowdMode == CrowdMode.Avoid ||
                     (crowdMode == CrowdMode.Hybrid && !ghost);
        agent.obstacleAvoidanceType = avoid
            ? ObstacleAvoidanceType.GoodQualityObstacleAvoidance
            : ObstacleAvoidanceType.NoObstacleAvoidance;
    }

    private void OnDisable() { ReleaseLadder(); }
    private void OnDestroy() { ReleaseLadder(); }

    private void ReleaseLadder()
    {
        if (activeLadder != null) { activeLadder.Release(this); activeLadder = null; }
        waitingLadder = false;
    }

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
        finalDestination = point;
        agent.isStopped = clock != null && clock.SpeedMultiplier <= 0f;
        agent.SetDestination(point);
        IsMoving = true;
    }

    public void Stop()
    {
        if (climbing) { stopAfterClimb = true; IsMoving = false; return; }
        resumeAfterClimb = null;
        noPathTimer = 0f;
        sidestepTimer = 0f;
        unstuckAttempts = 0;
        waitingLadder = false;
        IsMoving = false;
        if (agent.enabled && agent.isOnNavMesh)
        {
            agent.ResetPath();
            agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }
    }

    public void LieDown(Vector3 groundPosition, float yaw = 0f)
    {
        if (climbing) return;
        Stop();
        StopAllCoroutines();
        bodyDown = true;
        savedYaw = yaw;
        agent.enabled = false;
        SetLyingCollider(true);
        StartCoroutine(BodyRoutine(groundPosition + Vector3.up * 1f,
                                   Quaternion.Euler(0f, yaw, 0f), false, Vector3.zero));
    }

    public void GetUp(Vector3 standPoint)
    {
        if (climbing) return;
        StopAllCoroutines();
        SetLyingCollider(false);
        StartCoroutine(BodyRoutine(standPoint + Vector3.up * 1f,
                                   Quaternion.Euler(0f, savedYaw, 0f), true, standPoint));
    }

    public void SetKnockedOut(bool value)
    {
        if (climbing) return;
        Vector3 ground = transform.position - Vector3.up * 1f;
        if (value) LieDown(ground, transform.eulerAngles.y);
        else GetUp(ground);
    }

    public void AttachTo(Transform parent, Vector3 localPos, Quaternion localRot)
    {
        if (climbing) return;
        StopAllCoroutines();
        IsMoving = false;
        bodyDown = true;
        if (agent.enabled) agent.enabled = false;
        SetLyingCollider(true);
        transform.SetParent(parent);
        transform.localPosition = localPos;
        transform.localRotation = localRot;
        transform.localScale = Vector3.one;
    }

    public void Detach()
    {
        StopAllCoroutines();
        transform.SetParent(null);
    }

    private void SetLyingCollider(bool lying)
    {
        if (!adjustColliderWhenLying || capsule == null) return;
        if (lying)
        {
            capsule.height = lyingColliderHeight;
            capsule.center = new Vector3(0f, -1f + lyingColliderHeight * 0.5f, 0f);
        }
        else
        {
            capsule.height = standColliderHeight;
            capsule.center = standColliderCenter;
        }
    }

    private IEnumerator BodyRoutine(Vector3 targetPos, Quaternion targetRot, bool enableAgentAfter, Vector3 warpPoint)
    {
        Vector3 startPos = transform.position;
        Quaternion startRot = transform.rotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, bodyAnimDuration);
            float e = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
            transform.position = Vector3.Lerp(startPos, targetPos, e);
            transform.rotation = Quaternion.Slerp(startRot, targetRot, e);
            yield return null;
        }
        transform.position = targetPos;
        transform.rotation = targetRot;

        if (enableAgentAfter)
        {
            agent.enabled = true;
            agent.Warp(warpPoint);
            agent.isStopped = true;
            bodyDown = false;
            stuckAnchor = transform.position;
            BodyReady?.Invoke();
        }
    }

    // ---------- ЛАЗАНИЕ ----------

    private float Step() => Time.deltaTime * (clock != null ? clock.SpeedMultiplier : 1f);

    private IEnumerator ClimbRoutine()
    {
        bool hadOrder = IsMoving;
        Vector3 resumeDestination = agent.destination;

        climbing = true;
        stopAfterClimb = false;
        IsMoving = false;
        climbPoseWeight = 0f;

        OffMeshLinkData data = agent.currentOffMeshLinkData;
        Vector3 linkStart = data.startPos;
        Vector3 linkEnd = data.endPos;
        Vector3 from = transform.position - Vector3.up * agent.baseOffset;

        Ladder ladder = activeLadder != null ? activeLadder : Ladder.Find(linkStart, linkEnd);
        Ladder.ClimbRoute r;
        float speed = defaultClimbSpeed, align = 0.22f, dismount = 0.30f;

        if (ladder != null && ladder.TryBuildRoute(from, linkStart, linkEnd, out r))
        {
            speed = ladder.ClimbSpeed;
            align = ladder.AlignDuration;
            dismount = ladder.DismountDuration;
        }
        else
        {
            r = Ladder.Fallback(from, linkStart, linkEnd, transform.forward);
        }

        climbingUp = r.goingUp;
        agent.updatePosition = false;
        agent.updateRotation = false;

        float off = agent.baseOffset;
        Vector3 rootA = r.footStart + r.climbRotation * (Vector3.up * off);
        Vector3 rootB = r.footEnd + r.climbRotation * (Vector3.up * off);
        Vector3 rootExit = r.standEnd + Vector3.up * off;

        Vector3 p0 = transform.position;
        Quaternion q0 = transform.rotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Step() / align;
            float e = Mathf.Clamp01(t);
            transform.position = Vector3.Lerp(p0, rootA, e);
            transform.rotation = Quaternion.Slerp(q0, r.climbRotation, e);
            climbPoseWeight = e;
            yield return null;
        }
        transform.position = rootA;
        transform.rotation = r.climbRotation;
        climbPoseWeight = 1f;

        float len = Mathf.Max(0.05f, Vector3.Distance(rootA, rootB));
        float u = 0f;
        while (u < 1f)
        {
            u += Step() * speed / len;
            transform.position = Vector3.Lerp(rootA, rootB, Mathf.Clamp01(u));
            transform.rotation = r.climbRotation;
            yield return null;
        }
        transform.position = rootB;

        t = 0f;
        while (t < 1f)
        {
            t += Step() / dismount;
            float e = Mathf.Clamp01(t);
            transform.position = Vector3.Lerp(rootB, rootExit, e);
            transform.rotation = Quaternion.Slerp(r.climbRotation, r.exitRotation, e);
            climbPoseWeight = 1f - e;
            yield return null;
        }
        transform.position = rootExit;
        transform.rotation = r.exitRotation;
        climbPoseWeight = 0f;

        agent.CompleteOffMeshLink();
        agent.updatePosition = true;
        agent.updateRotation = true;

        bool warped = agent.Warp(r.standEnd);
        if (!warped && NavMesh.SamplePosition(r.standEnd, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            warped = agent.Warp(hit.position);

        climbing = false;
        noPathTimer = 0f;
        stuckTimer = 0f;
        unstuckAttempts = 0;
        stuckAnchor = transform.position;
        ReleaseLadder();

        if (!warped)
        {
            IsMoving = false;
            Debug.LogWarning($"{name}: не удалось встать на NavMesh после лестницы.", this);
            MoveFailed?.Invoke();
        }
        else if (stopAfterClimb) { stopAfterClimb = false; Stop(); }
        else if (hadOrder) { resumeAfterClimb = resumeDestination; IsMoving = true; }

        BodyReady?.Invoke();
    }

    // ---------- АНТИ-ПРОБКА ----------

    private void TryUnstuck(float mult)
    {
        stuckTimer += Time.deltaTime * mult;
        if (stuckTimer < stuckCheckInterval) return;

        float moved = Vector3.Distance(transform.position, stuckAnchor);
        stuckAnchor = transform.position;
        stuckTimer = 0f;

        bool farFromGoal = !agent.hasPath || agent.remainingDistance > agent.stoppingDistance + 0.35f;
        if (moved >= stuckMinMove || !farFromGoal) { unstuckAttempts = 0; return; }

        unstuckAttempts++;

        // Hybrid: пробка лечится мгновенно — на пару секунд проходим сквозь.
        if (crowdMode == CrowdMode.Hybrid && ghostCooldownTimer <= 0f)
        {
            ghostTimer = ghostDuration;
            ghostCooldownTimer = ghostCooldown;
            ApplyCrowdMode(true);
            Vector3 gd = sidestepTimer > 0f ? finalDestination : agent.destination;
            agent.ResetPath();
            agent.SetDestination(gd);
            return;
        }

        if (unstuckAttempts <= 2)

            if (unstuckAttempts <= 2)
        {
            // Просто перепрокладываем путь — часто пробка уже рассосалась.
            Vector3 d = sidestepTimer > 0f ? finalDestination : agent.destination;
            agent.ResetPath();
            agent.SetDestination(d);
        }
        else if (unstuckAttempts <= 4)
        {
            // Отходим в сторону, чтобы дать разъехаться.
            if (sidestepTimer <= 0f) finalDestination = agent.destination;
            Vector2 rnd = UnityEngine.Random.insideUnitCircle.normalized * 1.4f;
            Vector3 probe = transform.position + new Vector3(rnd.x, 0f, rnd.y);
            if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                agent.ResetPath();
                agent.SetDestination(hit.position);
                sidestepTimer = sidestepDuration;
            }
        }
        else
        {
            unstuckAttempts = 0;
            sidestepTimer = 0f;
            IsMoving = false;
            agent.isStopped = true;
            Debug.LogWarning($"{name}: застрял по дороге к {agent.destination}", this);
            MoveFailed?.Invoke();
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

        agent.speed = baseSpeed * mult * (carrying ? carrySpeedMultiplier : 1f);

        // Таймеры «призрачного» прохода сквозь толпу.
        if (ghostCooldownTimer > 0f) ghostCooldownTimer -= Time.deltaTime * mult;
        if (ghostTimer > 0f)
        {
            ghostTimer -= Time.deltaTime * mult;
            if (ghostTimer <= 0f) ApplyCrowdMode(false);
        }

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
                agent.ResetPath();
                agent.SetDestination(finalDestination);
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
}