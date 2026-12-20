using System.Collections.Generic;
using UnityEngine;

// Точка взаимодействия. Вешается на любой объект: прилавок, котёл, рабочая точка,
// грядка, палатка, койка.
//
// Разделяет два места, которые вечно путают:
//   Stand — где стоит юнит;
//   Look  — на что он смотрит.
//
// Работает сама, без правок кода. Когда любая рутина просит мозг повернуться к точке,
// мотор ищет ближайший InteractionPoint, узнавший эту точку, и вместо разового
// доворота включает УДЕРЖАНИЕ взгляда на Look — пока юнит стоит.
//
// Узнавание: просьба попадает в сферу Match Radius вокруг самого объекта,
// вокруг Stand, или вокруг любой точки из Extra Match Points.
public class InteractionPoint : MonoBehaviour
{
    [Tooltip("Куда встать юниту. Пусто — сам объект.")]
    [SerializeField] private Transform stand;

    [Tooltip("На что смотреть. Пусто — сам объект.")]
    [SerializeField] private Transform look;

    [Tooltip("Радиус узнавания. Просьба повернуться к точке внутри сферы относится к нам.")]
    [SerializeField] private float matchRadius = 0.6f;

    [Tooltip("Дополнительные точки узнавания: слоты работы, места очереди, койки.")]
    [SerializeField] private Transform[] extraMatchPoints;

    public Transform Stand => stand != null ? stand : transform;
    public Transform Look => look != null ? look : transform;

    public Vector3 StandPosition => Stand.position;
    public Vector3 LookPosition => Look.position;
    public float MatchRadius => Mathf.Max(0.05f, matchRadius);

    private static readonly List<InteractionPoint> all = new List<InteractionPoint>();

    private void OnEnable() { if (!all.Contains(this)) all.Add(this); }
    private void OnDisable() { all.Remove(this); }

    // Ближайшая точка, узнавшая запрос. null — значит место не размечено,
    // мотор сделает обычный разовый доворот, как раньше.
    public static InteractionPoint Find(Vector3 requested)
    {
        InteractionPoint best = null;
        float bestSqr = float.MaxValue;

        for (int i = 0; i < all.Count; i++)
        {
            InteractionPoint p = all[i];
            if (p == null) continue;

            float r = p.MatchRadius;
            float sqr = ClosestSqr(p, requested);
            if (sqr > r * r || sqr >= bestSqr) continue;

            bestSqr = sqr;
            best = p;
        }

        return best;
    }

    private static float ClosestSqr(InteractionPoint p, Vector3 world)
    {
        float best = FlatSqr(p.transform.position, world);
        best = Mathf.Min(best, FlatSqr(p.StandPosition, world));

        if (p.extraMatchPoints == null) return best;

        for (int i = 0; i < p.extraMatchPoints.Length; i++)
        {
            Transform t = p.extraMatchPoints[i];
            if (t == null) continue;
            best = Mathf.Min(best, FlatSqr(t.position, world));
        }

        return best;
    }

    // Высота не важна: слоты проектируются на NavMesh и гуляют по Y.
    private static float FlatSqr(Vector3 a, Vector3 b)
    {
        a.y = 0f; b.y = 0f;
        return (a - b).sqrMagnitude;
    }

    public static Vector3 LookOf(Transform t)
    {
        if (t == null) return Vector3.zero;
        InteractionPoint p = t.GetComponent<InteractionPoint>();
        return p != null ? p.LookPosition : t.position;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 s = StandPosition;
        Vector3 l = LookPosition;
        float r = MatchRadius;

        // Зона узнавания — голубые сферы.
        Gizmos.color = new Color(0.25f, 0.75f, 1f, 0.9f);
        DrawFlatWire(s, r);
        if (stand != null) DrawFlatWire(transform.position, r);

        if (extraMatchPoints != null)
            for (int i = 0; i < extraMatchPoints.Length; i++)
                if (extraMatchPoints[i] != null) DrawFlatWire(extraMatchPoints[i].position, r);

        // Где стоим — зелёное. На что смотрим — оранжевое.
        Gizmos.color = new Color(0.2f, 0.95f, 0.4f);
        Gizmos.DrawWireSphere(s, 0.16f);

        Gizmos.color = new Color(1f, 0.7f, 0.1f);
        Gizmos.DrawWireSphere(l, 0.13f);
        Gizmos.DrawLine(s, l);

        Vector3 dir = l - s; dir.y = 0f;
        if (dir.sqrMagnitude > 0.0001f)
        {
            dir.Normalize();
            Vector3 tip = l - dir * 0.22f;
            Vector3 side = Vector3.Cross(Vector3.up, dir) * 0.1f;
            Gizmos.DrawLine(l, tip + side);
            Gizmos.DrawLine(l, tip - side);
        }
    }

    private static void DrawFlatWire(Vector3 center, float radius)
    {
        const int seg = 28;
        Vector3 prev = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            Vector3 next = center + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            Gizmos.DrawLine(prev, next);
            prev = next;
        }
    }
}