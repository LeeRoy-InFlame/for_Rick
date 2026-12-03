using UnityEngine;
using UnityEngine.AI;

// Толпа: режимы уклонения и «призрачный» проход.
// Сторож залипания: перепрокладка, обход в сторону, честный отказ.
public partial class CharacterMotor
{
    public enum CrowdMode
    {
        PassThrough,  // сквозь друг друга (RimWorld) — рекомендуется для колонии
        Avoid,        // честное уклонение
        Hybrid        // уклонение + проход сквозь при залипании
    }

    [Header("Габариты и уклонение")]
    [SerializeField] private int priorityLoaded = 20;   // меньше число = важнее
    [SerializeField] private int priorityMoving = 45;
    [SerializeField] private int priorityIdle = 70;

    [Header("Толпа")]
    [SerializeField] private CrowdMode crowdMode = CrowdMode.PassThrough;
    [SerializeField] private float ghostDuration = 2.5f;
    [SerializeField] private float ghostCooldown = 4f;

    [Header("Сторож залипания")]
    [SerializeField] private float stuckCheckInterval = 1.2f;
    [SerializeField] private float stuckMinMove = 0.12f;
    [SerializeField] private float sidestepDuration = 0.7f;

    private int priorityJitter;
    private float ghostTimer, ghostCooldownTimer;
    private Vector3 stuckAnchor;
    private float stuckTimer, sidestepTimer;
    private int unstuckAttempts;

    private void InitCrowd()
    {
        ApplyCrowdMode(false);
        // Разброс приоритетов, чтобы одинаковые агенты не вставали в симметричную пробку.
        priorityJitter = Mathf.Abs(GetInstanceID() % 5);
        stuckAnchor = transform.position;
    }

    // Уклонение влияет только на ДРУГИХ агентов. Стены и геометрия — всегда через NavMesh.
    private void ApplyCrowdMode(bool ghost)
    {
        if (agent == null) return;
        bool avoid = crowdMode == CrowdMode.Avoid ||
                     (crowdMode == CrowdMode.Hybrid && !ghost);
        agent.obstacleAvoidanceType = avoid
            ? ObstacleAvoidanceType.GoodQualityObstacleAvoidance
            : ObstacleAvoidanceType.NoObstacleAvoidance;
    }

    private void TickCrowdTimers(float mult)
    {
        if (ghostCooldownTimer > 0f) ghostCooldownTimer -= Time.deltaTime * mult;
        if (ghostTimer > 0f)
        {
            ghostTimer -= Time.deltaTime * mult;
            if (ghostTimer <= 0f) ApplyCrowdMode(false);
        }
    }

    private void Repath(Vector3 destination)
    {
        agent.ResetPath();
        agent.SetDestination(destination);
    }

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
            Repath(sidestepTimer > 0f ? finalDestination : agent.destination);
            return;
        }

        if (unstuckAttempts <= 2)
        {
            // Попытки 1–2: просто перепрокладываем путь, пробка могла рассосаться.
            Repath(sidestepTimer > 0f ? finalDestination : agent.destination);
        }
        else if (unstuckAttempts <= 4)
        {
            // Попытки 3–4: отходим в сторону, даём разъехаться.
            if (sidestepTimer <= 0f) finalDestination = agent.destination;

            Vector2 rnd = Random.insideUnitCircle;
            if (rnd.sqrMagnitude < 0.01f) rnd = Vector2.right;
            rnd = rnd.normalized * 1.4f;

            Vector3 probe = transform.position + new Vector3(rnd.x, 0f, rnd.y);
            if (NavMesh.SamplePosition(probe, out NavMeshHit hit, 2f, NavMesh.AllAreas))
            {
                Repath(hit.position);
                sidestepTimer = sidestepDuration;
            }
            else
            {
                Repath(finalDestination);
            }
        }
        else
        {
            // Попытка 5: сдаёмся честно, освобождаем места, сообщаем игроку.
            unstuckAttempts = 0;
            sidestepTimer = 0f;
            IsMoving = false;
            agent.isStopped = true;
            Debug.LogWarning($"{name}: застрял по дороге к {agent.destination}", this);
            MoveFailed?.Invoke();
        }
    }
}