using UnityEngine;

// Инструмент станции. Живёт на своей точке, прыгает в руку, когда нужен.
public class ToolProp : MonoBehaviour
{
    [Tooltip("Точка хранения. Если пусто — берётся текущий родитель на старте.")]
    [SerializeField] private Transform home;

    [Header("Как лежит в руке")]
    [SerializeField] private Vector3 handLocalPos = Vector3.zero;
    [SerializeField] private Vector3 handLocalEuler = Vector3.zero;

    [Header("Отладка (смотреть в Play)")]
    [SerializeField] private string dbgHolder = "";

    public Transform Holder { get; private set; }
    public bool IsHome => home != null && transform.parent == home;

    private Vector3 homeLocalScale = Vector3.one;

    private void Awake()
    {
        if (home == null) home = transform.parent;
        homeLocalScale = transform.localScale;
        Sync();
    }

    private void LateUpdate() => Sync();

    private void Sync()
    {
        dbgHolder = Holder != null ? Holder.name : "—";
    }

    public void AttachTo(Transform bone)
    {
        if (bone == null) return;
        Holder = bone;
        transform.SetParent(bone, true);
        transform.localPosition = handLocalPos;
        transform.localEulerAngles = handLocalEuler;
    }

    public void ReturnHome()
    {
        Holder = null;
        if (home == null) return;
        transform.SetParent(home, true);
        transform.localPosition = Vector3.zero;
        transform.localEulerAngles = Vector3.zero;
        transform.localScale = homeLocalScale;
    }
}