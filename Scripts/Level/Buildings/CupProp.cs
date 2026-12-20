using UnityEngine;

// Чашка. Живёт на своей точке, цепляется к кости руки или к сокету хвата.
// Домашняя поза (позиция, поворот, масштаб) запоминается на старте ровно такой,
// какой она выставлена в сцене. Возврат восстанавливает её, а не обнуляет.
public class CupProp : MonoBehaviour
{
    [Tooltip("Точка на прилавке. Если пусто — берётся текущий родитель на старте.")]
    [SerializeField] private Transform home;

    [Header("Как лежит в ладони (только запасной путь, без сокета)")]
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

    // Как чашка стояла на прилавке в момент старта сцены.
    private Vector3 homePos;
    private Quaternion homeRot = Quaternion.identity;
    private Vector3 homeScale = Vector3.one;

    private void Awake()
    {
        if (home == null) home = transform.parent;

        if (home == null)
            Debug.LogWarning($"{name}: CupProp без точки дома — чашке некуда возвращаться.", this);
        else if (transform.parent != home)
            transform.SetParent(home, true);

        homePos = transform.localPosition;
        homeRot = transform.localRotation;
        homeScale = transform.localScale;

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

    // Сокет: положение целиком задаёт пустышка. Предмет садится в ноль.
    public void AttachToSocket(Transform socket)
    {
        if (socket == null)
        {
            Debug.LogWarning($"{name}: AttachToSocket(null) — сокет хвата не назначен.", this);
            return;
        }

        Holder = socket;
        transform.SetParent(socket, true);   // мир сохраняем — размер чашки не плывёт
        transform.localPosition = Vector3.zero;
        transform.localRotation = Quaternion.identity;
        Sync();
        if (log) Debug.Log($"[Cup] {name} села в сокет '{socket.name}'", this);
    }

    // Запасной путь: прямо к кости, со смещением из инспектора.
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

        transform.SetParent(home, false);
        transform.localPosition = homePos;
        transform.localRotation = homeRot;
        transform.localScale = homeScale;
        Sync();
        if (log) Debug.Log($"[Cup] {name} вернулась на '{home.name}'", this);
    }
}