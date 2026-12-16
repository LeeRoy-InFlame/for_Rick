using System.Collections.Generic;
using UnityEngine;

// Лестница: точки стояния на NavMesh + точки ног на ступеньках.
// Наклон тела считается от оси лестницы, лицо всегда к полотну.
public class Ladder : MonoBehaviour
{
    [Header("Точки стояния (концы NavMeshLink, на NavMesh)")]
    [SerializeField] private Transform bottomStand;
    [SerializeField] private Transform topStand;

    [Header("Точки ног на лестнице (первая и последняя ступенька)")]
    [SerializeField] private Transform climbFirst;
    [SerializeField] private Transform climbLast;

    [Header("Лазание")]
    [SerializeField] private float climbSpeed = 1.1f;
    [SerializeField] private float alignDuration = 0.22f;
    [SerializeField] private float dismountDuration = 0.30f;
    [Tooltip("1 = тело строго параллельно лестнице. Меньше — если клип выглядит перекрученным.")]
    [Range(0f, 1.5f)][SerializeField] private float tiltMultiplier = 1f;
    [SerializeField] private float maxTilt = 40f;
    [Tooltip("Отступ тела от полотна лестницы (назад от лица).")]
    [SerializeField] private float standOff = 0f;
    [SerializeField] private float matchRadius = 2.5f;

    public Transform BottomStand => bottomStand;
    public Transform TopStand => topStand;
    public float ClimbSpeed => Mathf.Max(0.1f, climbSpeed);
    public float AlignDuration => Mathf.Max(0.01f, alignDuration);
    public float DismountDuration => Mathf.Max(0.01f, dismountDuration);

    public struct ClimbRoute
    {
        public Vector3 footStart;
        public Vector3 footEnd;
        public Vector3 standEnd;
        public Quaternion climbRotation;
        public Quaternion exitRotation;
        public bool goingUp;
    }

    private static readonly List<Ladder> all = new List<Ladder>();
    private void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    private void OnDisable() { all.Remove(this); }

    public static Ladder Find(Vector3 a, Vector3 b)
    {
        Ladder best = null;
        float bestScore = float.MaxValue;
        foreach (Ladder l in all)
        {
            Vector3 lo = l.bottomStand != null ? l.bottomStand.position : l.transform.position;
            Vector3 hi = l.topStand != null ? l.topStand.position : l.transform.position;
            float score = Mathf.Min(
                Vector3.Distance(a, lo) + Vector3.Distance(b, hi),
                Vector3.Distance(a, hi) + Vector3.Distance(b, lo));
            if (score < bestScore && score <= l.matchRadius * 2f) { bestScore = score; best = l; }
        }
        return best;
    }

    public bool TryBuildRoute(Vector3 from, Vector3 linkStart, Vector3 linkEnd, out ClimbRoute route)
    {
        Vector3 bs = bottomStand != null ? bottomStand.position : linkStart;
        Vector3 ts = topStand != null ? topStand.position : linkEnd;
        Vector3 cf = climbFirst != null ? climbFirst.position : bs;
        Vector3 cl = climbLast != null ? climbLast.position : ts;

        route = Build(from, bs, ts, cf, cl, tiltMultiplier, maxTilt, standOff, transform.forward);
        return true;
    }

    // Если компонента Ladder нет — работаем прямо по концам линка.
    public static ClimbRoute Fallback(Vector3 from, Vector3 linkStart, Vector3 linkEnd, Vector3 forward)
    {
        bool up = Vector3.Distance(from, linkStart) <= Vector3.Distance(from, linkEnd);
        Vector3 lo = up ? linkStart : linkEnd;
        Vector3 hi = up ? linkEnd : linkStart;
        return Build(from, lo, hi, lo, hi, 1f, 40f, 0f, forward);
    }

    private static ClimbRoute Build(Vector3 from, Vector3 bottomStand, Vector3 topStand,
                                    Vector3 first, Vector3 last,
                                    float tiltMul, float tiltMax, float off, Vector3 fallbackForward)
    {
        ClimbRoute r = new ClimbRoute();

        Vector3 axis = last - first;
        if (axis.sqrMagnitude < 0.000001f) axis = Vector3.up;

        Vector3 flat = axis; flat.y = 0f;
        Vector3 facing = flat.sqrMagnitude > 0.0001f ? flat.normalized : fallbackForward;

        // Угол между лестницей и вертикалью = насколько наклонить тело.
        float tilt = Mathf.Clamp(Vector3.Angle(Vector3.up, axis.normalized) * tiltMul, 0f, tiltMax);

        r.goingUp = Vector3.Distance(from, first) <= Vector3.Distance(from, last);
        r.climbRotation = Quaternion.LookRotation(facing) * Quaternion.Euler(tilt, 0f, 0f);

        Vector3 shift = facing * off;
        r.footStart = (r.goingUp ? first : last) - shift;
        r.footEnd = (r.goingUp ? last : first) - shift;
        r.standEnd = r.goingUp ? topStand : bottomStand;

        Vector3 exit = r.standEnd - r.footEnd; exit.y = 0f;
        r.exitRotation = exit.sqrMagnitude > 0.0001f
            ? Quaternion.LookRotation(exit.normalized)
            : Quaternion.LookRotation(r.goingUp ? facing : -facing);

        return r;
    }

    private void OnDrawGizmos()
    {
        Vector3 bs = bottomStand != null ? bottomStand.position : transform.position;
        Vector3 ts = topStand != null ? topStand.position : transform.position;
        Vector3 cf = climbFirst != null ? climbFirst.position : bs;
        Vector3 cl = climbLast != null ? climbLast.position : ts;

        Gizmos.color = Color.green;                 // зелёное — стояние на NavMesh
        Gizmos.DrawSphere(bs, 0.11f);
        Gizmos.DrawSphere(ts, 0.11f);

        Gizmos.color = Color.yellow;                // жёлтое — ноги на ступеньках
        Gizmos.DrawSphere(cf, 0.09f);
        Gizmos.DrawSphere(cl, 0.09f);
        Gizmos.DrawLine(cf, cl);

        Gizmos.color = Color.cyan;                  // голубое — подход и сход
        Gizmos.DrawLine(bs, cf);
        Gizmos.DrawLine(cl, ts);
    }

    // ---------- ОЧЕРЕДЬ: на лестнице один ----------

    private CharacterMotor occupant;

    public bool IsBusy => occupant != null && occupant.isActiveAndEnabled;

    public bool TryAcquire(CharacterMotor m)
    {
        if (m == null) return false;
        if (occupant == m) return true;
        if (IsBusy) return false;
        occupant = m;
        return true;
    }

    public void Release(CharacterMotor m)
    {
        if (occupant == m) occupant = null;
    }
}