using System.Collections;
using UnityEngine;
using UnityEngine.AI;

// Лазание: подход к первой ступеньке, подъём/спуск вдоль полотна, сход на площадку.
// Очередь на лестницу берётся в ядре, здесь только движение тела.
public partial class CharacterMotor
{
    [SerializeField] private float defaultClimbSpeed = 1.1f;

    private bool climbing;
    private bool climbingUp = true;
    private bool stopAfterClimb;
    private bool waitingLadder;
    private float climbPoseWeight;
    private Ladder activeLadder;
    private Vector3? resumeAfterClimb;

    private float Step() => Time.deltaTime * (clock != null ? clock.SpeedMultiplier : 1f);

    private void ReleaseLadder()
    {
        if (activeLadder != null) { activeLadder.Release(this); activeLadder = null; }
        waitingLadder = false;
    }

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

        speed *= profile != null ? profile.climbSpeedMul : 1f;
        climbingUp = r.goingUp;
        agent.updatePosition = false;
        agent.updateRotation = false;

        float off = agent.baseOffset;
        // Позиция корня считается ОТ НАКЛОНЁННОЙ оси, иначе ноги уезжают со ступенек.
        Vector3 rootA = r.footStart + r.climbRotation * (Vector3.up * off);
        Vector3 rootB = r.footEnd + r.climbRotation * (Vector3.up * off);
        Vector3 rootExit = r.standEnd + Vector3.up * off;

        // 1) Подход: встаём на первую ступеньку, наклоняемся параллельно лестнице.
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

        // 2) Лазание строго между ступеньками. Поворот зафиксирован — лицом к полотну.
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

        // 3) Сход: короткий шаг на площадку, анимация лазания гаснет.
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
}