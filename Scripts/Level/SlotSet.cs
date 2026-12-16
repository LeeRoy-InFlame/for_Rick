using System;
using UnityEngine;

// ќдин набор мест с резервацией: свободно / зарезервировано / зан€то.
// «амен€ет копипасту в WorkPoint, Shelter, Canteen и во всех будущих здани€х.
public class SlotSet
{
    public int Capacity { get; private set; }
    public event Action Changed;

    private readonly GameCharacter[] owner;
    private readonly bool[] arrived;
    private readonly Vector3[] position;
    private readonly Renderer[] rend;
    private readonly Color[] baseColor;

    public SlotSet(int capacity)
    {
        Capacity = Mathf.Max(0, capacity);
        owner = new GameCharacter[Capacity];
        arrived = new bool[Capacity];
        position = new Vector3[Capacity];
        rend = new Renderer[Capacity];
        baseColor = new Color[Capacity];
    }

    public void SetSlot(int index, Vector3 worldPosition, Renderer renderer = null)
    {
        if (index < 0 || index >= Capacity) return;
        position[index] = worldPosition;
        rend[index] = renderer;
        baseColor[index] = renderer != null && renderer.sharedMaterial != null
            ? renderer.sharedMaterial.color : Color.white;
    }

    // ћеста по кругу Ч как у рабочей точки.
    public static SlotSet Circle(int capacity, Vector3 center, float radius, float yOffset)
    {
        SlotSet s = new SlotSet(capacity);
        for (int i = 0; i < s.Capacity; i++)
        {
            float a = i * Mathf.PI * 2f / Mathf.Max(1, s.Capacity);
            Vector3 offset = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
            s.SetSlot(i, center + offset + Vector3.up * yOffset);
        }
        return s;
    }

    // ћеста из объектов сцены Ч кровати, стуль€, пункты сдачи.
    public static SlotSet FromTransforms(Transform[] transforms, Vector3 fallback)
    {
        SlotSet s = new SlotSet(transforms != null ? transforms.Length : 0);
        for (int i = 0; i < s.Capacity; i++)
        {
            Transform t = transforms[i];
            s.SetSlot(i, t != null ? t.position : fallback, t != null ? t.GetComponent<Renderer>() : null);
        }
        return s;
    }

    public int OccupiedCount
    {
        get { int n = 0; for (int i = 0; i < Capacity; i++) if (owner[i] != null && arrived[i]) n++; return n; }
    }
    public int ReservedCount
    {
        get { int n = 0; for (int i = 0; i < Capacity; i++) if (owner[i] != null && !arrived[i]) n++; return n; }
    }
    public int FreeCount => Capacity - OccupiedCount - ReservedCount;
    public bool HasFree => FreeCount > 0;

    public GameCharacter OwnerAt(int i) => i >= 0 && i < Capacity ? owner[i] : null;
    public bool ArrivedAt(int i) => i >= 0 && i < Capacity && arrived[i];

    public int Index(GameCharacter c)
    {
        if (c == null) return -1;
        for (int i = 0; i < Capacity; i++) if (owner[i] == c) return i;
        return -1;
    }

    public bool CanAssign(GameCharacter c) => HasFree || Index(c) >= 0;

    public int TryReserve(GameCharacter c)
    {
        if (c == null) return -1;
        int existing = Index(c);
        if (existing >= 0) return existing;

        for (int i = 0; i < Capacity; i++)
        {
            if (owner[i] != null) continue;
            owner[i] = c;
            arrived[i] = false;
            Changed?.Invoke();
            return i;
        }
        return -1;
    }

    public void Release(GameCharacter c)
    {
        int i = Index(c);
        if (i < 0) return;
        owner[i] = null;
        arrived[i] = false;
        Changed?.Invoke();
    }

    public void MarkArrived(GameCharacter c)
    {
        int i = Index(c);
        if (i < 0 || arrived[i]) return;
        arrived[i] = true;
        Changed?.Invoke();
    }

    // ”шЄл, но место за ним закреплено (пошЄл сдавать мешок).
    public void MarkAway(GameCharacter c)
    {
        int i = Index(c);
        if (i < 0 || !arrived[i]) return;
        arrived[i] = false;
        Changed?.Invoke();
    }

    public Vector3 PositionAt(int i) => i >= 0 && i < Capacity ? position[i] : Vector3.zero;

    public Vector3 PositionFor(GameCharacter c, Vector3 fallback)
    {
        int i = Index(c);
        return i >= 0 ? position[i] : fallback;
    }

    // ѕокраска: свободно Ч базовый цвет, зарезервировано Ч €нтарна€ пульсаци€, зан€то Ч светлеет.
    public void TickVisuals(float deltaTime, float occupiedLighten = 0.45f)
    {
        for (int i = 0; i < Capacity; i++)
        {
            if (rend[i] == null) continue;

            Color target = baseColor[i];
            if (owner[i] != null)
            {
                target = arrived[i]
                    ? Color.Lerp(baseColor[i], Color.white, occupiedLighten)
                    : Color.Lerp(baseColor[i], new Color(1f, 0.78f, 0.25f),
                                 0.5f + 0.2f * Mathf.Sin(Time.unscaledTime * 5f));
            }
            rend[i].material.color = Color.Lerp(rend[i].material.color, target, deltaTime * 5f);
        }
    }

    // –езерв конкретного места. ≈сли индекс неверный или место зан€то Ч берЄм первое свободное.
    public int TryReserveAt(int index, GameCharacter c)
    {
        if (c == null) return -1;
        int existing = Index(c);
        if (existing >= 0) return existing;
        if (index < 0 || index >= Capacity || owner[index] != null) return TryReserve(c);
        owner[index] = c;
        arrived[index] = false;
        Changed?.Invoke();
        return index;
    }
}