using System.Collections;
using UnityEngine;

// Тело: лечь, встать, прицепиться к носителю, коллайдер лежащего.
// Корень всегда вертикальный — позу делает Animator.
public partial class CharacterMotor
{
    [SerializeField] private float bodyAnimDuration = 0.35f;

    [Header("Коллайдер лежащего")]
    [SerializeField] private bool adjustColliderWhenLying = true;
    [SerializeField] private float lyingColliderHeight = 0.6f;

    private CapsuleCollider capsule;
    private bool bodyDown;
    private float savedYaw;
    private float standColliderHeight = 2f;
    private Vector3 standColliderCenter = Vector3.zero;

    private void InitBody()
    {
        capsule = GetComponent<CapsuleCollider>();
        if (capsule != null)
        {
            standColliderHeight = capsule.height;
            standColliderCenter = capsule.center;
        }
    }

    // groundPosition — точка ОПОРЫ (пол или поверхность кровати), не центр тела.
    public void LieDown(Vector3 groundPosition, float yaw = 0f)
    {
        if (climbing) return;
        if (this == null || !isActiveAndEnabled) return;   // объект выключен или удаляется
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
        if (this == null || !isActiveAndEnabled) return;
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
}