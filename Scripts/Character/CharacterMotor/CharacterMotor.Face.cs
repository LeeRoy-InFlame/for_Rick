using UnityEngine;

// Плавный доворот на месте. Владеет поворотом ТОЛЬКО когда агент стоит.
// Как только юнит пошёл — просьба снимается, рулит агент.
public partial class CharacterMotor
{
    [Header("Доворот на месте")]
    [SerializeField] private float faceTurnSpeed = 360f;
    [SerializeField] private float faceTolerance = 2f;

    private Quaternion? faceWant;

    public bool IsTurning => faceWant.HasValue;

    public void FaceTowards(Vector3 worldPoint)
    {
        Vector3 dir = worldPoint - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.0001f) return;
        faceWant = Quaternion.LookRotation(dir);
    }

    public void CancelFacing() => faceWant = null;

    private void TickFacing(float mult)
    {
        if (IsMoving) { faceWant = null; return; }
        if (!faceWant.HasValue) return;

        Quaternion want = faceWant.Value;
        transform.rotation = Quaternion.RotateTowards(
            transform.rotation, want,
            Mathf.Max(1f, faceTurnSpeed) * mult * Time.deltaTime);

        if (Quaternion.Angle(transform.rotation, want) <= faceTolerance)
        {
            transform.rotation = want;
            faceWant = null;
        }
    }
}