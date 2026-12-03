using UnityEngine;
using UnityEngine.AI;

// Визуальный уворот: юниты проходят сквозь друг друга, но картинка чуть смещается и доворачивается.
// ВАЖНО: трогаем только модель-ребёнок. Корнем владеет NavMeshAgent — его не трогаем никогда.
public class CrowdDodge : MonoBehaviour
{
    [Header("Радиусы: вход МЕНЬШЕ выхода — это защита от дребезга")]
    [SerializeField] private float enterRadius = 0.85f;
    [SerializeField] private float exitRadius = 1.15f;
    [Tooltip("Юниты на разных этажах друг друга не замечают.")]
    [SerializeField] private float maxHeightDiff = 1.0f;

    [Header("Амплитуда")]
    [Tooltip("Больше 0.3 — начнёт заметно скользить стопа.")]
    [SerializeField] private float maxOffset = 0.22f;
    [SerializeField] private float maxYaw = 18f;
    [SerializeField] private float maxLean = 5f;

    [Header("Плавность")]
    [SerializeField] private float rampSpeed = 6f;
    [Tooltip("Ниже этой скорости юнит считается стоящим и не уворачивается.")]
    [SerializeField] private float minSpeed = 0.15f;

    private GameCharacter character;
    private NavMeshAgent agent;
    private GameClock clock;
    private Transform visual;
    private Vector3 basePos;
    private Quaternion baseRot = Quaternion.identity;

    private GameCharacter latchTarget;
    private float side = 1f;
    private float weight;
    private bool applied;

    private void Awake()
    {
        character = GetComponent<GameCharacter>();
        agent = GetComponent<NavMeshAgent>();
        clock = GameRefs.Clock;

        Animator anim = GetComponentInChildren<Animator>();
        if (anim != null) visual = anim.transform;

        if (visual == null || visual == transform)
        {
            Debug.LogWarning($"{name}: CrowdDodge не нашёл отдельную модель-ребёнок. " +
                             "Уворот отключён — корень персонажа трогать нельзя.", this);
            enabled = false;
            return;
        }

        basePos = visual.localPosition;
        baseRot = visual.localRotation;
    }

    private void Update()
    {
        if (visual == null || character == null) return;

        float mult = clock != null ? clock.SpeedMultiplier : 1f;
        if (mult <= 0f) return;   // пауза морозит и уворот

        bool canDodge = CanDodge();

        if (canDodge) UpdateLatch();
        else latchTarget = null;

        float target = canDodge && latchTarget != null ? 1f : 0f;
        weight = Mathf.MoveTowards(weight, target, Time.deltaTime * mult * Mathf.Max(0.01f, rampSpeed));

        Apply();
    }

    // Уворачивается только тот, кто реально идёт. Мебель стоит как вкопанная.
    private bool CanDodge()
    {
        CharacterMotor m = character.Motor;
        CharacterStats s = character.Stats;
        CharacterBrain b = character.Brain;

        if (m == null || s == null) return false;
        if (m.IsBodyDown || m.IsClimbing || m.IsWaitingLadder) return false;
        if (s.IsUnconscious) return false;
        if (b != null && b.IsBusyWithOthers) return false;
        if (agent == null || !agent.enabled || !agent.isOnNavMesh) return false;

        return agent.velocity.sqrMagnitude > minSpeed * minSpeed;
    }

    private void UpdateLatch()
    {
        Vector3 self = transform.position;

        // Уже уворачиваемся — держим сторону, пока сосед не отойдёт за порог ВЫХОДА.
        if (latchTarget != null)
        {
            if (IsNear(latchTarget.transform.position, self, exitRadius)) return;
            latchTarget = null;
        }

        // Ищем ближайшего в радиусе ВХОДА.
        float bestSqr = enterRadius * enterRadius;
        GameCharacter best = null;

        for (int i = 0; i < GameCharacter.All.Count; i++)
        {
            GameCharacter other = GameCharacter.All[i];
            if (other == null || other == character) continue;

            Vector3 p = other.transform.position;
            if (Mathf.Abs(p.y - self.y) > maxHeightDiff) continue;

            float dx = p.x - self.x;
            float dz = p.z - self.z;
            float sqr = dx * dx + dz * dz;
            if (sqr >= bestSqr) continue;

            bestSqr = sqr;
            best = other;
        }

        if (best == null) return;

        latchTarget = best;

        Vector3 to = best.transform.position - self;
        to.y = 0f;
        float dot = Vector3.Dot(to, transform.right);

        // Сосед справа — уходим влево, иначе вправо.
        // При лобовой встрече оба уходят в свою правую сторону и расходятся.
        side = dot > 0.001f ? -1f : 1f;
    }

    private bool IsNear(Vector3 p, Vector3 self, float radius)
    {
        if (Mathf.Abs(p.y - self.y) > maxHeightDiff) return false;
        float dx = p.x - self.x;
        float dz = p.z - self.z;
        return dx * dx + dz * dz < radius * radius;
    }

    private void Apply()
    {
        if (weight <= 0.0001f)
        {
            if (applied)
            {
                visual.localPosition = basePos;
                visual.localRotation = baseRot;
                applied = false;
            }
            return;
        }

        // Смещение и поворот ПОВЕРХ базы, а не накапливая.
        visual.localPosition = basePos + new Vector3(side * maxOffset * weight, 0f, 0f);
        visual.localRotation = baseRot * Quaternion.Euler(
            0f,
            side * maxYaw * weight,
            -side * maxLean * weight);
        applied = true;
    }
}