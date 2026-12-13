using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

// Размещение построек. Пятно может быть смещено.
// Проверка: реестр → конструкции → NavMesh-сетка → юниты. Диагностика называет виновника.
public class BuildPlacer : MonoBehaviour
{
    [Header("Каталог")]
    [SerializeField] private BuildCatalog catalog;

    [Header("Луч под курсором")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float rayDistance = 500f;

    [Header("Проверка пятна по NavMesh")]
    [SerializeField] private float sampleStep = 0.25f;
    [SerializeField] private float sampleRadius = 0.2f;
    [SerializeField] private float sampleDrift = 0.05f;
    [SerializeField] private float sampleHeight = 0.3f;
    [SerializeField] private int areaMask = NavMesh.AllAreas;
    [SerializeField] private float recheckInterval = 0.25f;

    [Header("Пересечение с конструкциями")]
    [SerializeField] private LayerMask structureMask = ~0;
    [SerializeField] private float obstacleHeight = 2f;
    [SerializeField] private float floorTolerance = 0.06f;

    [Header("Снап и зазоры")]
    [SerializeField] private float snap = 0.5f;
    [SerializeField] private float unitClearance = 0.3f;

    [Header("Материалы призрака")]
    [SerializeField] private Material ghostValid;
    [SerializeField] private Material ghostInvalid;

    [Header("Клавиши")]
    [SerializeField] private Key toggleKey = Key.B;
    [SerializeField] private Key cycleKey = Key.Tab;
    [SerializeField] private Key rotateKey = Key.R;
    [SerializeField] private Key cancelKey = Key.X;
    [SerializeField] private Key confirmKey = Key.Enter;
    [SerializeField] private bool clickToPlace = true;

    [Header("Гизмо")]
    [Tooltip("Рисовать пятна всех построек в режиме стройки, без выделения.")]
    [SerializeField] private bool drawFootprints = true;
    [SerializeField] private bool drawFailPoint = true;

    [Header("Отладка (смотреть в Play)")]
    [SerializeField] private bool dbgPoseFound;
    [SerializeField] private bool dbgGroundOk;
    [SerializeField] private bool dbgUnitsOk;
    [SerializeField] private int dbgSamples;
    [SerializeField] private Vector2 dbgFootprint;
    [SerializeField] private Vector2 dbgCenter;
    [SerializeField] private string dbgReason = "";
    [SerializeField] private string dbgBlocker = "";
    [SerializeField] private Vector3 dbgFailPoint;
    [SerializeField] private bool dbgHasFail;

    public bool IsPlacing { get; private set; }
    public static bool Placing { get; private set; }

    private int index;
    private float yaw;

    private Vector3 pose;
    private bool poseFound;
    private bool valid;
    private string reason = "";

    private bool groundOk;
    private string groundReason = "";
    private bool unitsOk;
    private string unitReason = "";

    private Vector3 cachedPose;
    private float cachedYaw = float.NaN;
    private bool dirty = true;
    private float recheckTimer;

    private GameObject ghost;
    private Renderer[] ghostRenderers;
    private int tinted = -1;
    private Vector2 currentFootprint = Vector2.one;
    private Vector2 currentCenter = Vector2.zero;
    private bool footprintReady;

    private readonly Collider[] overlapBuffer = new Collider[32];
    private Camera cam;

    private void Awake() { cam = Camera.main; }

    private void OnEnable() { PlaceableBuilding.RegistryChanged += OnRegistryChanged; }

    private void OnDisable()
    {
        PlaceableBuilding.RegistryChanged -= OnRegistryChanged;
        Exit();
    }

    private void OnRegistryChanged() => dirty = true;

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb[toggleKey].wasPressedThisFrame) { if (IsPlacing) Exit(); else Enter(); }
        if (!IsPlacing) return;

        if (kb[cycleKey].wasPressedThisFrame) Cycle();
        if (kb[rotateKey].wasPressedThisFrame) { yaw = Mathf.Repeat(yaw + 90f, 360f); dirty = true; }
        if (kb[cancelKey].wasPressedThisFrame) { Exit(); return; }

        UpdatePose();

        dbgHasFail = false;
        dbgBlocker = "";

        if (poseFound)
        {
            recheckTimer -= Time.unscaledDeltaTime;
            if (dirty || recheckTimer <= 0f)
            {
                ValidateGround();
                recheckTimer = Mathf.Max(0.05f, recheckInterval);
                dirty = false;
            }
            unitsOk = CheckUnits(out unitReason);
        }
        else
        {
            groundOk = false; unitsOk = false;
            groundReason = "Нет площадки под курсором";
        }

        valid = poseFound && groundOk && unitsOk;
        reason = !poseFound ? "Нет площадки под курсором" : !groundOk ? groundReason : unitReason;

        dbgPoseFound = poseFound; dbgGroundOk = groundOk; dbgUnitsOk = unitsOk;
        dbgFootprint = currentFootprint; dbgCenter = currentCenter; dbgReason = reason;

        UpdateGhost();

        bool confirm = kb[confirmKey].wasPressedThisFrame;
        Mouse m = Mouse.current;
        if (clickToPlace && m != null && m.leftButton.wasPressedThisFrame) confirm = true;
        if (confirm) TryPlace();
    }

    private BuildCatalog.Entry Current =>
        catalog != null && catalog.entries != null && catalog.entries.Count > 0
            ? catalog.entries[Mathf.Clamp(index, 0, catalog.entries.Count - 1)]
            : null;

    private void Enter()
    {
        if (catalog == null || catalog.entries == null || catalog.entries.Count == 0)
        { GameToast.Show("Каталог построек пуст", NotificationType.Warning); return; }
        if (cam == null) cam = Camera.main;

        index = Mathf.Clamp(index, 0, catalog.entries.Count - 1);
        IsPlacing = true; Placing = true; yaw = 0f;
        BuildGhost();
        GameToast.Show($"Строительство: {Current.displayName} · ЛКМ/Enter поставить · R повернуть · X отмена",
            NotificationType.Info);
    }

    private void Exit() { IsPlacing = false; Placing = false; KillGhost(); }

    private void Cycle()
    {
        index = (index + 1) % catalog.entries.Count;
        BuildGhost(); dirty = true;
        GameToast.Show($"Строительство: {Current.displayName}", NotificationType.Info);
    }

    private void KillGhost()
    {
        if (ghost != null) Destroy(ghost);
        ghost = null; ghostRenderers = null; tinted = -1; footprintReady = false;
    }

    private void BuildGhost()
    {
        KillGhost();
        BuildCatalog.Entry e = Current;
        if (e == null || e.prefab == null) return;

        ghost = Instantiate(e.prefab);
        ghost.name = "BuildGhost";

        PlaceableBuilding passport = ghost.GetComponent<PlaceableBuilding>();
        if (passport != null)
        {
            currentFootprint = passport.Footprint;
            currentCenter = passport.FootprintCenter;
            footprintReady = true;
        }

        Behaviour[] behaviours = ghost.GetComponentsInChildren<Behaviour>(true);
        for (int i = 0; i < behaviours.Length; i++)
            if (behaviours[i] != null) behaviours[i].enabled = false;

        Collider[] cols = ghost.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < cols.Length; i++)
            if (cols[i] != null) cols[i].enabled = false;

        ghostRenderers = ghost.GetComponentsInChildren<Renderer>(true);
        tinted = -1; dirty = true;
    }

    private void UpdatePose()
    {
        Mouse m = Mouse.current;
        if (m == null || cam == null) { poseFound = false; return; }

        Ray ray = cam.ScreenPointToRay(m.position.ReadValue());
        if (!Physics.Raycast(ray, out RaycastHit hit, rayDistance, groundMask, QueryTriggerInteraction.Ignore))
        { poseFound = false; return; }

        float s = Mathf.Max(0.01f, snap);
        Vector3 p = hit.point;
        Vector3 snapped = new Vector3(Mathf.Round(p.x / s) * s, p.y, Mathf.Round(p.z / s) * s);

        if (!poseFound || (snapped - cachedPose).sqrMagnitude > 0.0001f) { cachedPose = snapped; dirty = true; }
        if (!Mathf.Approximately(yaw, cachedYaw)) { cachedYaw = yaw; dirty = true; }

        pose = snapped; poseFound = true;
    }

    private Bounds CurrentBounds() => PlaceableBuilding.MakeBounds(pose, yaw, currentFootprint, currentCenter);

    private void UpdateGhost()
    {
        if (ghost == null) return;
        ghost.SetActive(poseFound);
        if (!poseFound) return;

        ghost.transform.SetPositionAndRotation(pose, Quaternion.Euler(0f, yaw, 0f));

        int want = valid ? 1 : 0;
        if (tinted == want) return;
        tinted = want;

        Material mat = valid ? ghostValid : ghostInvalid;
        if (mat == null || ghostRenderers == null) return;
        for (int i = 0; i < ghostRenderers.Length; i++)
            if (ghostRenderers[i] != null) ghostRenderers[i].sharedMaterial = mat;
    }

    private void ValidateGround()
    {
        groundOk = false; groundReason = ""; dbgSamples = 0;

        BuildCatalog.Entry e = Current;
        if (e == null || e.prefab == null) { groundReason = "Нет префаба в каталоге"; return; }
        if (!footprintReady) { groundReason = "На префабе нет PlaceableBuilding"; return; }

        if (e.singleInstance && PlaceableBuilding.CountOfType(e.typeId) > 0)
        { groundReason = $"{e.displayName} уже построена"; dbgBlocker = e.typeId; return; }

        Bounds b = CurrentBounds();
        for (int i = 0; i < PlaceableBuilding.All.Count; i++)
        {
            PlaceableBuilding other = PlaceableBuilding.All[i];
            if (other == null) continue;
            Bounds ob = other.WorldBounds();
            ob.Expand(-0.02f);
            if (b.Intersects(ob))
            {
                groundReason = $"Пятно пересекает: {other.name} ({ob.size.x:0.0}×{ob.size.z:0.0})";
                dbgBlocker = other.name;
                return;
            }
        }

        if (HitsStructure(b, out string what))
        { groundReason = $"Конструкция: {what}"; dbgBlocker = what; return; }

        if (!SampleFootprint(b, out string why)) { groundReason = why; return; }

        groundOk = true;
    }

    private bool HitsStructure(Bounds b, out string what)
    {
        what = "";
        if (structureMask.value == 0) return false;

        float h = Mathf.Max(0.2f, obstacleHeight);
        Vector3 center = new Vector3(b.center.x, pose.y + floorTolerance + h * 0.5f, b.center.z);
        Vector3 half = new Vector3(b.size.x * 0.5f, h * 0.5f, b.size.z * 0.5f);

        int n = Physics.OverlapBoxNonAlloc(center, half, overlapBuffer, Quaternion.identity,
            structureMask, QueryTriggerInteraction.Ignore);

        float floorLine = pose.y + floorTolerance;
        for (int i = 0; i < n; i++)
        {
            Collider c = overlapBuffer[i];
            if (c == null || c.isTrigger) continue;
            if (c.bounds.max.y <= floorLine) continue;
            if (c.GetComponentInParent<GameCharacter>() != null) continue;
            if (c.GetComponentInParent<PlaceableBuilding>() != null) continue;
            what = c.name;
            return true;
        }
        return false;
    }

    private bool SampleFootprint(Bounds b, out string why)
    {
        why = "";
        float step = Mathf.Max(0.05f, sampleStep);
        float w = b.size.x, d = b.size.z;

        int nx = Mathf.Clamp(Mathf.CeilToInt(w / step) + 1, 2, 40);
        int nz = Mathf.Clamp(Mathf.CeilToInt(d / step) + 1, 2, 40);
        float dx = w / (nx - 1), dz = d / (nz - 1);
        float driftSqr = sampleDrift * sampleDrift;
        dbgSamples = nx * nz;

        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                Vector3 p = new Vector3(b.min.x + dx * ix, pose.y, b.min.z + dz * iz);

                if (!NavMesh.SamplePosition(p, out NavMeshHit hit, sampleRadius, areaMask))
                {
                    why = "Нет NavMesh под пятном (дырка от obstacle или пустота)";
                    dbgFailPoint = p; dbgHasFail = true;
                    return false;
                }
                if (Mathf.Abs(hit.position.y - p.y) > sampleHeight)
                {
                    why = "NavMesh на другом уровне";
                    dbgFailPoint = p; dbgHasFail = true;
                    return false;
                }

                float ddx = hit.position.x - p.x, ddz = hit.position.z - p.z;
                if (ddx * ddx + ddz * ddz > driftSqr)
                {
                    why = $"Край или узкая дырка: точка уехала на {Mathf.Sqrt(ddx * ddx + ddz * ddz):0.00} м";
                    dbgFailPoint = p; dbgHasFail = true;
                    return false;
                }
            }
        }
        return true;
    }

    private bool CheckUnits(out string why)
    {
        why = "";
        if (!footprintReady) return false;

        Bounds b = CurrentBounds();
        for (int i = 0; i < GameCharacter.All.Count; i++)
        {
            GameCharacter c = GameCharacter.All[i];
            if (c == null) continue;
            Vector3 p = c.transform.position;
            if (p.y < b.min.y - 1f || p.y > b.max.y + 1f) continue;
            if (p.x > b.min.x - unitClearance && p.x < b.max.x + unitClearance &&
                p.z > b.min.z - unitClearance && p.z < b.max.z + unitClearance)
            {
                why = $"Мешает юнит: {c.DisplayName}";
                dbgBlocker = c.DisplayName;
                return false;
            }
        }
        return true;
    }

    private void TryPlace()
    {
        if (!poseFound) { GameToast.Show("Нет площадки под курсором", NotificationType.Warning); return; }

        ValidateGround();
        unitsOk = CheckUnits(out unitReason);
        if (!groundOk) { GameToast.Show(groundReason, NotificationType.Warning); return; }
        if (!unitsOk) { GameToast.Show(unitReason, NotificationType.Warning); return; }

        BuildCatalog.Entry e = Current;
        GameObject real = Instantiate(e.prefab, pose, Quaternion.Euler(0f, yaw, 0f));
        real.name = e.prefab.name;

        PlaceableBuilding pb = real.GetComponent<PlaceableBuilding>();
        if (pb != null) pb.SetType(e.typeId);

        GameToast.Show($"{e.displayName} построена", NotificationType.Success);
        if (e.singleInstance) Exit(); else dirty = true;
    }

    // Гизмо рисуются ВСЕГДА в режиме стройки — выделять объект не нужно.
    private void OnDrawGizmos()
    {
        if (!IsPlacing) return;

        if (drawFootprints)
        {
            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.55f);
            for (int i = 0; i < PlaceableBuilding.All.Count; i++)
            {
                PlaceableBuilding pb = PlaceableBuilding.All[i];
                if (pb == null) continue;
                Bounds ob = pb.WorldBounds();
                Gizmos.DrawWireCube(ob.center, ob.size);
            }
        }

        if (!poseFound) return;

        Bounds b = CurrentBounds();
        Gizmos.color = valid ? new Color(0.2f, 1f, 0.4f, 0.8f) : new Color(1f, 0.3f, 0.2f, 0.8f);
        Gizmos.DrawWireCube(b.center, b.size);

        if (drawFailPoint && dbgHasFail)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawSphere(dbgFailPoint, 0.12f);
            Gizmos.DrawLine(dbgFailPoint, dbgFailPoint + Vector3.up * 1.5f);
        }
    }
}