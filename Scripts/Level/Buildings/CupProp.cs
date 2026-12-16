using UnityEngine;

// Чашка. Живёт на своей точке, цепляется к кости руки, знает — пустая или с супом.
public class CupProp : MonoBehaviour
{
    [Tooltip("Точка на прилавке. Если пусто — берётся текущий родитель на старте.")]
    [SerializeField] private Transform home;

    [Header("Как лежит в ладони")]
    [SerializeField] private Vector3 handLocalPos = Vector3.zero;
    [SerializeField] private Vector3 handLocalEuler = Vector3.zero;

    [Header("Содержимое")]
    [Tooltip("Меш супа внутри чашки. Включается, когда чашка полная.")]
    [SerializeField] private GameObject soupVisual;

    [SerializeField] private bool log = true;

    [Header("Отладка (смотреть в Play)")]
    [SerializeField] private string dbgHolder = "";
    [SerializeField] private string dbgParent = "";
    [SerializeField] private bool dbgFull;

    public Transform Holder { get; private set; }
    public bool IsFull { get; private set; }
    public bool IsHome => home != null && transform.parent == home;
    public bool IsHeld => Holder != null;

    private Vector3 homeLocalScale = Vector3.one;

    private void Awake()
    {
        if (home == null) home = transform.parent;
        homeLocalScale = transform.localScale;
        if (home == null)
            Debug.LogWarning($"{name}: CupProp без точки дома — чашке некуда возвращаться.", this);
        SetFull(false);
        Sync();
    }

    private void LateUpdate() => Sync();

    private void Sync()
    {
        dbgHolder = Holder != null ? Holder.name : "—";
        dbgParent = transform.parent != null ? transform.parent.name : "NULL";
        dbgFull = IsFull;
    }

    public void SetFull(bool full)
    {
        IsFull = full;
        if (soupVisual != null) soupVisual.SetActive(full);
        if (log) Debug.Log($"[Cup] {name}: {(full ? "ПОЛНАЯ" : "пустая")}", this);
    }

    public void AttachTo(Transform bone)
    {
        if (bone == null)
        {
            Debug.LogWarning($"{name}: AttachTo(null) — кость руки не назначена.", this);
            return;
        }

        Holder = bone;
        transform.SetParent(bone, true);
        transform.localPosition = handLocalPos;
        transform.localEulerAngles = handLocalEuler;
        Sync();
        if (log) Debug.Log($"[Cup] {name} прицеплена к '{bone.name}'", this);
    }

    public void ReturnHome()
    {
        Holder = null;
        if (home == null) return;
        transform.SetParent(home, true);
        transform.localPosition = Vector3.zero;
        transform.localEulerAngles = Vector3.zero;
        transform.localScale = homeLocalScale;
        Sync();
        if (log) Debug.Log($"[Cup] {name} вернулась на '{home.name}'", this);
    }
}