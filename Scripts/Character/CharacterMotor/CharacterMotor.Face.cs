using UnityEngine;

// Поворот на месте. Владеет поворотом ТОЛЬКО когда агент стоит.
//
// FaceTowards — просьба повернуться. Если место размечено InteractionPoint,
//               включается УДЕРЖАНИЕ взгляда на его Look. Иначе — разовый доворот.
// HoldFace    — удержание напрямую.
// Как только юнит пошёл — удержание снимается, рулит агент.
public partial class CharacterMotor
{
    [Header("Доворот на месте")]
    [SerializeField] private float faceTurnSpeed = 360f;
    [SerializeField] private float faceTolerance = 2f;

    [Tooltip("Ближе этого расстояния доворот бессмыслен — цель слишком близко к телу.")]
    [SerializeField] private float faceMinDistance = 0.05f;

    private Quaternion? faceWant;

    private bool holdingFace;
    private Transform faceAnchor;
    private Vector3 faceAnchorPoint;
    private bool anchorIsPoint;

    public bool IsTurning => faceWant.HasValue &&
                             Quaternion.Angle(transform.rotation, faceWant.Value) > faceTolerance;

    // ---------- ПРОСЬБА ПОВЕРНУТЬСЯ ----------

    public void FaceTowards(Vector3 worldPoint)
    {
        // Место размечено — смотрим туда, куда велено смотреть, и не отпускаем.
        if (TryResolveLook(worldPoint, out Transform resolved)) { HoldFace(resolved); return; }

        Vector3 dir = worldPoint - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < faceMinDistance * faceMinDistance) return;
        faceWant = Quaternion.LookRotation(dir);
    }

    // Размеченное место даёт нормальную цель взгляда, а не точку под ногами.
    private bool TryResolveLook(Vector3 requested, out Transform look)
    {
        look = null;

        InteractionPoint ip = InteractionPoint.Find(requested);
        if (ip == null) return false;

        Transform t = ip.Look;
        if (t == null) return false;

        Vector3 dir = t.position - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < faceMinDistance * faceMinDistance) return false;

        look = t;
        return true;
    }

    // ---------- УДЕРЖАНИЕ ----------

    public void HoldFace(Transform anchor)
    {
        if (anchor == null) return;

        InteractionPoint ip = anchor.GetComponent<InteractionPoint>();
        faceAnchor = ip != null ? ip.Look : anchor;

        anchorIsPoint = false;
        holdingFace = true;
        faceWant = null;
    }

    public void HoldFace(Vector3 point)
    {
        if (TryResolveLook(point, out Transform resolved)) { HoldFace(resolved); return; }

        faceAnchor = null;
        faceAnchorPoint = point;
        anchorIsPoint = true;
        holdingFace = true;
        faceWant = null;
    }

    public void ClearFace()
    {
        holdingFace = false;
        faceAnchor = null;
        faceWant = null;
        RestoreAgentRotation();
    }

    public void CancelFacing() => ClearFace();

    // ---------- КАЖДЫЙ КАДР ----------

    private void TickFacing(float mult)
    {
        // Пошёл — забываем цель, дальше тело ведёт агент.
        if (IsMoving)
        {
            holdingFace = false;
            faceAnchor = null;
            faceWant = null;
            RestoreAgentRotation();
            return;
        }

        if (holdingFace)
        {
            if (!anchorIsPoint && faceAnchor == null) { ClearFace(); return; }

            Vector3 p = anchorIsPoint ? faceAnchorPoint : faceAnchor.position;
            Vector3 dir = p - transform.position;
            dir.y = 0f;

            if (dir.sqrMagnitude >= faceMinDistance * faceMinDistance)
                faceWant = Quaternion.LookRotation(dir);
        }

        if (!faceWant.HasValue) { RestoreAgentRotation(); return; }

        // Пока мы крутим тело сами, агент не имеет права его доворачивать.
        if (agent != null && agent.enabled) agent.updateRotation = false;

        Quaternion want = faceWant.Value;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, want,
            Mathf.Max(1f, faceTurnSpeed) * mult * Time.deltaTime);

        if (Quaternion.Angle(transform.rotation, want) <= faceTolerance)
        {
            transform.rotation = want;
            if (!holdingFace) { faceWant = null; RestoreAgentRotation(); }
        }
    }

    private void RestoreAgentRotation()
    {
        if (agent != null && agent.enabled) agent.updateRotation = true;
    }
}