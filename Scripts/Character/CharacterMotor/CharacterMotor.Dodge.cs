using UnityEngine;
using UnityEngine.AI;

// Микро-маневр: заметил юнита впереди → чуть вправо, пара шагов, вернулся на свой курс.
// Никого не толкаем: меняем СВОЙ маршрут, чужие позиции не трогаем.
public partial class CharacterMotor
{
    [Header("Маневр расхождения")]
    [SerializeField] private bool dodgeEnabled = true;
    [Tooltip("На каком расстоянии замечаем юнита впереди.")]
    [SerializeField] private float dodgeEnterRadius = 0.9f;
    [Tooltip("Насколько шагаем вперёд и вправо. Отношение задаёт угол доворота.")]
    [SerializeField] private float dodgeForwardStep = 1.0f;
    [SerializeField] private float dodgeSideStep = 0.5f;
    [Tooltip("Пауза после маневра, чтобы не начать его заново сразу же.")]
    [SerializeField] private float dodgeCooldown = 1.2f;
    [SerializeField] private float dodgeTimeout = 2.0f;
    [SerializeField] private float dodgeMaxHeightDiff = 1.0f;
    [SerializeField] private float dodgeMinSpeed = 0.15f;

    private bool dodging;
    private float dodgeTimer;
    private float dodgeCooldownTimer;
    private GameCharacter dodgeSelf;

    private void CancelDodge()
    {
        dodging = false;
        dodgeTimer = 0f;
    }

    private void EndDodge()
    {
        dodging = false;
        dodgeCooldownTimer = dodgeCooldown;

        if (agent.enabled && agent.isOnNavMesh && IsMoving)
        {
            agent.ResetPath();
            agent.SetDestination(finalDestination);
        }
    }

    private void TickDodge(float mult)
    {
        if (dodgeCooldownTimer > 0f) dodgeCooldownTimer -= Time.deltaTime * mult;

        // Маневр идёт: держим курс до точки, потом возвращаемся. Решение не пересматриваем.
        if (dodging)
        {
            dodgeTimer -= Time.deltaTime * mult;
            bool reached = !agent.pathPending && agent.hasPath &&
                           agent.remainingDistance <= agent.stoppingDistance + 0.08f;
            if (reached || dodgeTimer <= 0f) EndDodge();
            return;
        }

        if (!dodgeEnabled || !IsMoving || dodgeCooldownTimer > 0f) return;
        if (agent.pathPending || !agent.hasPath) return;
        if (agent.velocity.sqrMagnitude < dodgeMinSpeed * dodgeMinSpeed) return;

        // Почти пришли — не выдумываем крюк у самой цели.
        if (agent.remainingDistance < dodgeForwardStep + 0.4f) return;

        if (FindBlockerAhead() == null) return;

        Vector3 fwd = transform.forward; fwd.y = 0f;
        Vector3 right = transform.right; right.y = 0f;
        if (fwd.sqrMagnitude < 0.0001f || right.sqrMagnitude < 0.0001f) return;
        fwd.Normalize(); right.Normalize();

        // Считаем от точки ОПОРЫ, а не от центра тела — иначе SamplePosition уедет на метр вниз.
        Vector3 foot = transform.position - Vector3.up * agent.baseOffset;
        Vector3 raw = foot + fwd * dodgeForwardStep + right * dodgeSideStep;

        if (!NavMesh.SamplePosition(raw, out NavMeshHit hit, 0.6f, NavMesh.AllAreas)) return;

        Vector3 drift = hit.position - raw; drift.y = 0f;
        if (drift.sqrMagnitude > 0.36f) return;   // точку отбросило к стене — лучше пройти прямо

        dodging = true;
        dodgeTimer = dodgeTimeout;
        agent.ResetPath();
        agent.SetDestination(hit.position);
    }

    // Только те, кто ВПЕРЕДИ. Сосед сбоку или сзади маневра не вызывает.
    private GameCharacter FindBlockerAhead()
    {
        if (dodgeSelf == null) dodgeSelf = GetComponent<GameCharacter>();
        if (dodgeSelf == null) return null;

        Vector3 self = transform.position;
        Vector3 fwd = transform.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.0001f) return null;
        fwd.Normalize();

        GameCharacter best = null;
        float bestSqr = dodgeEnterRadius * dodgeEnterRadius;

        for (int i = 0; i < GameCharacter.All.Count; i++)
        {
            GameCharacter other = GameCharacter.All[i];
            if (other == null || other == dodgeSelf) continue;

            Vector3 p = other.transform.position;
            if (Mathf.Abs(p.y - self.y) > dodgeMaxHeightDiff) continue;

            Vector3 to = p - self; to.y = 0f;
            float sqr = to.sqrMagnitude;
            if (sqr >= bestSqr || sqr < 0.0001f) continue;
            if (Vector3.Dot(to, fwd) <= 0f) continue;

            bestSqr = sqr;
            best = other;
        }
        return best;
    }
}