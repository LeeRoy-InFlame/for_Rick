using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Изометрический риг. Управление: ПКМ (панорама), Shift+ПКМ (орбита), колесо (зум).
// Двойной клик ПКМ: по персонажу — центрировать и следить, по пустому месту — сброс.
// Работает на unscaledDeltaTime — камера слушается даже на паузе игры.
public class CameraRig : MonoBehaviour
{
    public enum RightDragMode { Pan, Orbit }

    [Header("Ссылки (можно оставить пустыми)")]
    [SerializeField] private Camera cam;
    [SerializeField] private SelectionManager selection;
    [SerializeField] private GameQuitUI quitUI;
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private LayerMask characterMask;
    [SerializeField] private TMP_Text dragHint;

    [Header("Стартовый вид")]
    [SerializeField] private Vector3 startFocus = Vector3.zero;
    [SerializeField] private float startYaw = 45f;
    [SerializeField] private float startPitch = 45f;
    [SerializeField] private float startZoom = 11f;

    [Header("Мышь")]
    [SerializeField] private RightDragMode rightDragMode = RightDragMode.Pan;
    [SerializeField] private bool shiftSwapsMode = true;
    [SerializeField] private bool doubleClickActions = true;
    [SerializeField] private float doubleClickTime = 0.32f;
    [SerializeField] private float doubleClickMaxMove = 8f;
    [SerializeField] private bool showDragHint = true;

    [Header("Проекция")]
    [SerializeField] private bool orthographic = true;
    [SerializeField] private float perspectiveFov = 35f;
    [SerializeField] private float orthoMin = 4f;
    [SerializeField] private float orthoMax = 26f;
    [SerializeField] private float distanceMin = 6f;
    [SerializeField] private float distanceMax = 45f;
    [SerializeField] private float orthoDistance = 30f;

    [Header("Ограничения")]
    [SerializeField] private float pitchMin = 20f;
    [SerializeField] private float pitchMax = 80f;
    [SerializeField] private bool clampFocus = true;
    [SerializeField] private Vector2 focusMin = new Vector2(-14f, -14f);
    [SerializeField] private Vector2 focusMax = new Vector2(14f, 14f);
    [SerializeField] private bool followGroundHeight = true;

    [Header("Скорости")]
    [SerializeField] private float orbitDegreesPerPixel = 0.25f;
    [SerializeField] private float zoomStep = 1.12f;
    [SerializeField, Range(0f, 1f)] private float zoomToCursor = 0.6f;
    [SerializeField] private float keyPanSpeed = 14f;
    [SerializeField] private float keyOrbitSpeed = 90f;

    [Header("Сглаживание (сек)")]
    [SerializeField] private float posSmooth = 0.10f;
    [SerializeField] private float rotSmooth = 0.09f;
    [SerializeField] private float zoomSmooth = 0.11f;
    [SerializeField] private float followSmooth = 0.25f;

    [Header("Опционально")]
    [SerializeField] private bool allowKeyboard = false;
    [SerializeField] private bool touchGestures = true;
    [SerializeField] private bool followSelected = false;
    [SerializeField] private bool invertOrbitY = false;

    public bool FollowSelected => followSelected;
    public float Yaw => currentYaw;
    public float Pitch => currentPitch;
    public float Zoom => currentZoom;

    private Vector3 targetFocus, currentFocus, focusVel;
    private float targetYaw, currentYaw, yawVel;
    private float targetPitch, currentPitch, pitchVel;
    private float targetZoom, currentZoom, zoomVel;

    private bool dragging, dragIsOrbit;
    private Vector2 lastPointer, pressPos;
    private float lastClickTime = -999f;
    private Vector2 lastClickPos;
    private float hintAlpha;

    private void Awake()
    {
        if (cam == null) cam = Camera.main;
        if (selection == null) selection = FindFirstObjectByType<SelectionManager>();
        if (quitUI == null) quitUI = FindFirstObjectByType<GameQuitUI>();

        if (cam == null) { Debug.LogError("CameraRig: камера не найдена.", this); enabled = false; return; }
        if (cam.transform == transform)
        { Debug.LogError("CameraRig: скрипт должен висеть на ПУСТОМ родителе, а не на камере.", this); enabled = false; return; }

        if (cam.transform.parent != transform) cam.transform.SetParent(transform, false);

        targetFocus = currentFocus = startFocus;
        targetYaw = currentYaw = startYaw;
        targetPitch = currentPitch = Mathf.Clamp(startPitch, pitchMin, pitchMax);
        targetZoom = currentZoom = startZoom;

        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = Mathf.Max(200f, distanceMax * 4f);

        if (dragHint != null) { dragHint.raycastTarget = false; dragHint.alpha = 0f; }
        ApplyTransform();
    }

    private void LateUpdate()
    {
        float dt = Time.unscaledDeltaTime;
        bool blocked = quitUI != null && quitUI.IsOpen;
        if (blocked) dragging = false;

        if (!blocked)
        {
            ReadMouse();
            if (allowKeyboard) ReadKeyboard(dt);
            ReadTouch();
        }

        if (followSelected && selection != null && selection.Selected != null)
        {
            Vector3 p = selection.Selected.transform.position;
            float k = 1f - Mathf.Exp(-dt / Mathf.Max(0.01f, followSmooth));
            targetFocus = Vector3.Lerp(targetFocus, new Vector3(p.x, targetFocus.y, p.z), k);
        }

        if (followGroundHeight)
        {
            Ray down = new Ray(new Vector3(targetFocus.x, 60f, targetFocus.z), Vector3.down);
            if (Physics.Raycast(down, out RaycastHit hit, 200f, groundMask)) targetFocus.y = hit.point.y;
        }

        if (clampFocus)
        {
            targetFocus.x = Mathf.Clamp(targetFocus.x, focusMin.x, focusMax.x);
            targetFocus.z = Mathf.Clamp(targetFocus.z, focusMin.y, focusMax.y);
        }
        targetPitch = Mathf.Clamp(targetPitch, pitchMin, pitchMax);
        targetZoom = Mathf.Clamp(targetZoom, ZoomMin(), ZoomMax());

        currentFocus = Vector3.SmoothDamp(currentFocus, targetFocus, ref focusVel, posSmooth, Mathf.Infinity, dt);
        currentYaw = Mathf.SmoothDampAngle(currentYaw, targetYaw, ref yawVel, rotSmooth, Mathf.Infinity, dt);
        currentPitch = Mathf.SmoothDamp(currentPitch, targetPitch, ref pitchVel, rotSmooth, Mathf.Infinity, dt);
        currentZoom = Mathf.SmoothDamp(currentZoom, targetZoom, ref zoomVel, zoomSmooth, Mathf.Infinity, dt);

        ApplyTransform();
        UpdateHint(dt);
    }

    private void ApplyTransform()
    {
        transform.position = currentFocus;
        transform.rotation = Quaternion.Euler(currentPitch, currentYaw, 0f);

        cam.orthographic = orthographic;
        if (orthographic) cam.orthographicSize = currentZoom;
        else cam.fieldOfView = perspectiveFov;

        float dist = orthographic ? orthoDistance : currentZoom;
        cam.transform.localPosition = new Vector3(0f, 0f, -dist);
        cam.transform.localRotation = Quaternion.identity;
    }

    // ---------- МЫШЬ ----------

    private void ReadMouse()
    {
        Mouse m = Mouse.current;
        if (m == null) return;

        Vector2 pos = m.position.ReadValue();
        Vector2 delta = pos - lastPointer;
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        if (m.rightButton.wasPressedThisFrame && !overUI)
        {
            bool isDouble = doubleClickActions &&
                            Time.unscaledTime - lastClickTime <= doubleClickTime &&
                            Vector2.Distance(pos, lastClickPos) <= doubleClickMaxMove;

            if (isDouble)
            {
                HandleDoubleClick(pos);
                lastClickTime = -999f;
                dragging = false;
            }
            else
            {
                lastClickTime = Time.unscaledTime;
                lastClickPos = pos;
                pressPos = pos;
                dragging = true;
                delta = Vector2.zero;
            }
        }

        if (!m.rightButton.isPressed) dragging = false;

        if (dragging)
        {
            bool shift = false;
            Keyboard kb = Keyboard.current;
            if (kb != null) shift = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

            dragIsOrbit = rightDragMode == RightDragMode.Orbit;
            if (shiftSwapsMode && shift) dragIsOrbit = !dragIsOrbit;

            // Микро-дрожание в первые пиксели не двигаем камеру.
            if (Vector2.Distance(pos, pressPos) > 2f)
            {
                if (dragIsOrbit)
                {
                    targetYaw += delta.x * orbitDegreesPerPixel;
                    targetPitch += (invertOrbitY ? -delta.y : delta.y) * orbitDegreesPerPixel;
                }
                else
                {
                    targetFocus += PanFromPixels(delta);
                    BreakFollow();
                }
            }
        }

        float scroll = m.scroll.ReadValue().y;
        if (Mathf.Abs(scroll) > 0.01f && !overUI)
        {
            // Windows отдаёт ±120 за щелчок, другие платформы ±1.
            float notch = Mathf.Abs(scroll) >= 20f ? scroll / 120f : scroll;
            ApplyZoom(Mathf.Clamp(notch, -3f, 3f), pos);
        }

        lastPointer = pos;
    }

    private void HandleDoubleClick(Vector2 screenPos)
    {
        if (cam != null && characterMask.value != 0)
        {
            Ray ray = cam.ScreenPointToRay(screenPos);
            if (Physics.Raycast(ray, out RaycastHit hit, 500f, characterMask))
            {
                GameCharacter c = hit.collider.GetComponentInParent<GameCharacter>();
                if (c != null)
                {
                    if (selection != null) selection.Select(c);
                    Vector3 p = c.transform.position;
                    targetFocus = new Vector3(p.x, targetFocus.y, p.z);
                    followSelected = true;
                    GameToast.Show($"Камера следит за {c.DisplayName}");
                    return;
                }
            }
        }
        ResetView();
        GameToast.Show("Вид сброшен");
    }

    private void UpdateHint(float dt)
    {
        if (dragHint == null) return;
        float target = showDragHint && dragging ? 1f : 0f;
        hintAlpha = Mathf.MoveTowards(hintAlpha, target, dt * 7f);
        dragHint.alpha = hintAlpha;
        if (hintAlpha <= 0.01f) return;

        dragHint.text = dragIsOrbit
            ? $"Поворот {Mathf.RoundToInt(Mathf.Repeat(currentYaw, 360f))}°  ·  наклон {Mathf.RoundToInt(currentPitch)}°  ·  отпусти Shift — панорама"
            : "Панорама  ·  Shift + ПКМ — поворот и наклон  ·  колесо — зум";
    }

    // ---------- КЛАВИАТУРА (по умолчанию выключена) ----------

    private void ReadKeyboard(float dt)
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        Vector2 move = Vector2.zero;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
        if (move.sqrMagnitude > 0.01f)
        {
            float scale = currentZoom / Mathf.Max(0.01f, startZoom);
            targetFocus += (FlatRight() * move.x + FlatForward() * move.y).normalized * keyPanSpeed * scale * dt;
            BreakFollow();
        }

        if (kb.qKey.isPressed) targetYaw -= keyOrbitSpeed * dt;
        if (kb.eKey.isPressed) targetYaw += keyOrbitSpeed * dt;
        if (kb.zKey.isPressed) ApplyZoom(1.5f * dt, null);
        if (kb.xKey.isPressed) ApplyZoom(-1.5f * dt, null);
        if (kb.cKey.wasPressedThisFrame) CenterOnSelected();
        if (kb.gKey.wasPressedThisFrame) ToggleFollow();
        if (kb.homeKey.wasPressedThisFrame) ResetView();
    }

    // ---------- ТАЧ (для будущей мобильной версии) ----------

    private void ReadTouch()
    {
        if (!touchGestures) return;
        Touchscreen ts = Touchscreen.current;
        if (ts == null || ts.touches.Count < 2) return;

        var a = ts.touches[0];
        var b = ts.touches[1];
        if (!a.press.isPressed || !b.press.isPressed) return;

        Vector2 p0 = a.position.ReadValue(), p1 = b.position.ReadValue();
        Vector2 q0 = p0 - a.delta.ReadValue(), q1 = p1 - b.delta.ReadValue();

        float dist = Vector2.Distance(p0, p1);
        float prev = Vector2.Distance(q0, q1);
        if (prev > 8f && dist > 8f) targetZoom = Mathf.Clamp(targetZoom * (prev / dist), ZoomMin(), ZoomMax());

        float ang = Mathf.Atan2(p1.y - p0.y, p1.x - p0.x) * Mathf.Rad2Deg;
        float prevAng = Mathf.Atan2(q1.y - q0.y, q1.x - q0.x) * Mathf.Rad2Deg;
        targetYaw -= Mathf.DeltaAngle(prevAng, ang);

        Vector2 dm = (p0 + p1) * 0.5f - (q0 + q1) * 0.5f;
        if (dm.sqrMagnitude > 0.01f) { targetFocus += PanFromPixels(dm); BreakFollow(); }
    }

    // ---------- МАТЕМАТИКА ----------

    private float ZoomMin() => orthographic ? orthoMin : distanceMin;
    private float ZoomMax() => orthographic ? orthoMax : distanceMax;
    private Vector3 FlatForward() => Quaternion.Euler(0f, currentYaw, 0f) * Vector3.forward;
    private Vector3 FlatRight() => Quaternion.Euler(0f, currentYaw, 0f) * Vector3.right;

    private float WorldPerPixel()
    {
        float h = orthographic
            ? 2f * currentZoom
            : 2f * currentZoom * Mathf.Tan(perspectiveFov * 0.5f * Mathf.Deg2Rad);
        return h / Mathf.Max(1, Screen.height);
    }

    private Vector3 PanFromPixels(Vector2 pixelDelta)
    {
        float pitchFactor = Mathf.Max(0.25f, Mathf.Sin(currentPitch * Mathf.Deg2Rad));
        Vector3 world = FlatRight() * pixelDelta.x + FlatForward() * (pixelDelta.y / pitchFactor);
        return -world * WorldPerPixel();
    }

    private void ApplyZoom(float steps, Vector2? screenPos)
    {
        float old = targetZoom;
        float next = Mathf.Clamp(old * Mathf.Pow(zoomStep, -steps), ZoomMin(), ZoomMax());

        if (screenPos.HasValue && zoomToCursor > 0f && TryGroundPoint(screenPos.Value, out Vector3 gp))
        {
            float t = (1f - next / Mathf.Max(0.01f, old)) * zoomToCursor;
            targetFocus += new Vector3(gp.x - targetFocus.x, 0f, gp.z - targetFocus.z) * t;
        }
        targetZoom = next;
    }

    private bool TryGroundPoint(Vector2 screen, out Vector3 point)
    {
        point = Vector3.zero;
        if (cam == null) return false;
        Ray ray = cam.ScreenPointToRay(screen);
        if (Physics.Raycast(ray, out RaycastHit hit, 500f, groundMask)) { point = hit.point; return true; }
        Plane plane = new Plane(Vector3.up, new Vector3(0f, targetFocus.y, 0f));
        if (plane.Raycast(ray, out float d)) { point = ray.GetPoint(d); return true; }
        return false;
    }

    private void BreakFollow() { if (followSelected) followSelected = false; }

    // ---------- ПУБЛИЧНОЕ API ----------

    public void RotateBy(float degrees) => targetYaw += degrees;
    public void ZoomIn() => ApplyZoom(1f, null);
    public void ZoomOut() => ApplyZoom(-1f, null);

    public void CenterOnSelected()
    {
        if (selection == null || selection.Selected == null) { GameToast.Show("Никто не выбран"); return; }
        Vector3 p = selection.Selected.transform.position;
        targetFocus = new Vector3(p.x, targetFocus.y, p.z);
    }

    public void ResetView()
    {
        targetFocus = startFocus;
        targetYaw = startYaw;
        targetPitch = Mathf.Clamp(startPitch, pitchMin, pitchMax);
        targetZoom = startZoom;
        followSelected = false;
    }

    public void SetFollow(bool value)
    {
        followSelected = value;
        if (value) CenterOnSelected();
    }

    public void ToggleFollow() => SetFollow(!followSelected);
}