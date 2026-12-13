using System;
using System.Collections.Generic;
using UnityEngine;

// Паспорт постройки: Id, тип, пятно застройки (размер + смещение).
// Пятно = объединение заявленного прямоугольника и тесных боксов реальных мешей.
public class PlaceableBuilding : MonoBehaviour
{
    [Tooltip("Ключ типа. Должен совпадать с typeId в каталоге.")]
    [SerializeField] private string typeId = "workpoint";

    [Tooltip("МИНИМАЛЬНОЕ пятно: корпус + пятак подхода. Реальные меши учтутся сами.")]
    [SerializeField] private Vector2 footprint = new Vector2(3f, 3f);

    [Tooltip("Смещение пятна в локальных X/Z.")]
    [SerializeField] private Vector2 footprintOffset = Vector2.zero;

    [SerializeField] private string id;

    [Header("Измерение мешей")]
    [Tooltip("Учитывать реальные меши детей при расчёте пятна.")]
    [SerializeField] private bool autoMeasure = true;
    [Tooltip("Эти объекты и ВСЕ их дети не участвуют в измерении. Сюда — маркеры и точки подхода.")]
    [SerializeField] private Transform[] ignoreRoots;

    [Header("Отладка (можно нажать «Пересчитать пятно» прямо в редакторе)")]
    [SerializeField] private Vector2 dbgEffectiveSize;
    [SerializeField] private Vector2 dbgEffectiveCenter;
    [SerializeField] private string[] dbgContributors = new string[0];

    public string TypeId => typeId;
    public string Id => id;
    public Vector2 Footprint => measured ? effSize : footprint;
    public Vector2 FootprintCenter => measured ? effCenter : footprintOffset;

    private Vector2 effSize;
    private Vector2 effCenter;
    private bool measured;

    public static readonly List<PlaceableBuilding> All = new List<PlaceableBuilding>();
    public static event Action RegistryChanged;
    public static int RegistryVersion { get; private set; }

    private void Awake()
    {
        if (string.IsNullOrEmpty(id)) id = Guid.NewGuid().ToString("N");
        Measure();
        dbgEffectiveSize = effSize;
        dbgEffectiveCenter = effCenter;
    }

    [ContextMenu("Пересчитать пятно (диагностика)")]
    private void MeasureNow()
    {
        Measure();
        dbgEffectiveSize = effSize;
        dbgEffectiveCenter = effCenter;

        Debug.Log($"[{name}] пятно {effSize.x:0.00} × {effSize.y:0.00}, центр ({effCenter.x:0.00}; {effCenter.y:0.00})", this);
        for (int i = 0; i < dbgContributors.Length; i++)
            Debug.Log("   " + dbgContributors[i], this);
    }

    private void Measure()
    {
        Vector2 size = new Vector2(Mathf.Max(0.1f, footprint.x), Mathf.Max(0.1f, footprint.y));
        Vector2 min = footprintOffset - size * 0.5f;
        Vector2 max = footprintOffset + size * 0.5f;

        List<string> report = new List<string>();

        if (autoMeasure)
        {
            Renderer[] rs = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < rs.Length; i++)
            {
                Renderer r = rs[i];
                if (r == null) continue;

                if (IsIgnored(r.transform))
                {
                    report.Add($"{r.name} — ИГНОР (в списке исключений)");
                    continue;
                }

                // Тесный бокс в СОБСТВЕННЫХ осях меша, а не раздутый мировой AABB.
                Bounds lb = r.localBounds;
                Vector3 c = lb.center, e = lb.extents;

                Vector2 rmin = new Vector2(float.MaxValue, float.MaxValue);
                Vector2 rmax = new Vector2(float.MinValue, float.MinValue);

                for (int k = 0; k < 8; k++)
                {
                    Vector3 corner = c + new Vector3(
                        (k & 1) == 0 ? -e.x : e.x,
                        (k & 2) == 0 ? -e.y : e.y,
                        (k & 4) == 0 ? -e.z : e.z);

                    Vector3 world = r.transform.TransformPoint(corner);
                    Vector3 lp = transform.InverseTransformPoint(world);
                    rmin = Vector2.Min(rmin, new Vector2(lp.x, lp.z));
                    rmax = Vector2.Max(rmax, new Vector2(lp.x, lp.z));
                }

                min = Vector2.Min(min, rmin);
                max = Vector2.Max(max, rmax);

                report.Add($"{r.name}  x[{rmin.x:0.00}; {rmax.x:0.00}]  z[{rmin.y:0.00}; {rmax.y:0.00}]");
            }
        }
        else
        {
            report.Add("autoMeasure выключен — пятно только заявленное");
        }

        effSize = max - min;
        effCenter = (min + max) * 0.5f;
        measured = true;
        dbgContributors = report.ToArray();
    }

    private bool IsIgnored(Transform t)
    {
        if (ignoreRoots == null || ignoreRoots.Length == 0) return false;

        for (int i = 0; i < ignoreRoots.Length; i++)
        {
            Transform root = ignoreRoots[i];
            if (root == null) continue;

            Transform p = t;
            while (p != null)
            {
                if (p == root) return true;
                if (p == transform) break;
                p = p.parent;
            }
        }
        return false;
    }

    private void OnEnable()
    {
        if (!All.Contains(this)) All.Add(this);
        RegistryVersion++;
        RegistryChanged?.Invoke();
    }

    private void OnDisable()
    {
        All.Remove(this);
        RegistryVersion++;
        RegistryChanged?.Invoke();
    }

    public void SetType(string t) => typeId = t;

    private static Vector2 Rotate90(Vector2 v, int q)
    {
        switch (q)
        {
            case 1: return new Vector2(v.y, -v.x);
            case 2: return new Vector2(-v.x, -v.y);
            case 3: return new Vector2(-v.y, v.x);
            default: return v;
        }
    }

    public static Bounds MakeBounds(Vector3 pos, float yaw, Vector2 size, Vector2 center)
    {
        int q = Mathf.RoundToInt(yaw / 90f) & 3;
        Vector2 s = (q & 1) == 1 ? new Vector2(size.y, size.x) : size;
        Vector2 c = Rotate90(center, q);
        return new Bounds(
            new Vector3(pos.x + c.x, pos.y + 1f, pos.z + c.y),
            new Vector3(s.x, 2f, s.y));
    }

    public Bounds WorldBounds() =>
        MakeBounds(transform.position, transform.eulerAngles.y, Footprint, FootprintCenter);

    public static int CountOfType(string t)
    {
        int n = 0;
        for (int i = 0; i < All.Count; i++)
            if (All[i] != null && All[i].TypeId == t) n++;
        return n;
    }

    private void OnDrawGizmosSelected()
    {
        Bounds b = MakeBounds(transform.position, transform.eulerAngles.y, Footprint, FootprintCenter);
        Gizmos.color = new Color(0.2f, 0.9f, 0.4f, 0.6f);
        Gizmos.DrawWireCube(b.center, b.size);
    }
}