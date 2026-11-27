using System;
using UnityEngine;

public class WorkPoint : MonoBehaviour
{
    [SerializeField] private WorkSettings settings;
    [SerializeField] private GameClock clock;

    public float TotalProduced { get; private set; }
    public int Capacity => settings != null ? settings.capacity : 4;
    public float CarryCapacity => settings != null ? settings.carryCapacity : 5f;
    public event Action Changed;

    public int WorkersCount { get { int n = 0; foreach (Slot s in slots) if (s.arrived) n++; return n; } }
    public int ReservedCount { get { int n = 0; foreach (Slot s in slots) if (s.character != null && !s.arrived) n++; return n; } }
    public int FreeCount => Capacity - WorkersCount - ReservedCount;
    public bool HasFreeSlot => FreeCount > 0;

    private class Slot
    {
        public Vector3 position;
        public GameCharacter character;
        public bool arrived;
    }

    private Slot[] slots;
    private MeshRenderer rend;
    private Color baseColor;
    private Vector3 baseScale;

    private void Awake()
    {
        if (clock == null) clock = FindFirstObjectByType<GameClock>();
        if (settings == null)
        {
            Debug.LogWarning($"{name}: не назначен WorkSettings, использую стандартные цифры.", this);
            settings = ScriptableObject.CreateInstance<WorkSettings>();
        }

        slots = new Slot[Capacity];
        for (int i = 0; i < Capacity; i++)
        {
            float angle = i * Mathf.PI * 2f / Capacity;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * settings.slotRadius;
            slots[i] = new Slot { position = transform.position + offset + Vector3.up * 0.1f };
        }

        rend = GetComponent<MeshRenderer>();
        if (rend != null) baseColor = rend.sharedMaterial.color;
        baseScale = transform.localScale;
    }

    private void Update()
    {
        float dh = clock != null ? clock.DeltaHours : 0f;
        float efficiencySum = 0f;

        foreach (Slot s in slots)
        {
            if (!s.arrived || s.character == null || s.character.Stats.IsUnconscious) continue;
            float eff = s.character.Stats.Efficiency;
            efficiencySum += eff;
            if (dh > 0f && s.character.Brain != null)
                s.character.Brain.AddCarried(eff * settings.productionPerWorkerPerHour * dh);
        }

        if (dh > 0f && efficiencySum > 0f)
            TotalProduced += efficiencySum * settings.productionPerWorkerPerHour * dh;

        if (rend != null)
        {
            bool active = WorkersCount > 0;
            Color target = active ? Color.Lerp(baseColor, Color.white, 0.4f) : baseColor;
            rend.material.color = Color.Lerp(rend.material.color, target, Time.unscaledDeltaTime * 5f);
            float pulse = active ? 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;
            transform.localScale = new Vector3(baseScale.x * pulse, baseScale.y, baseScale.z * pulse);
        }
    }

    public int TryReserve(GameCharacter character)
    {
        int existing = GetSlotIndex(character);
        if (existing >= 0) return existing;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].character == null)
            {
                slots[i].character = character;
                slots[i].arrived = false;
                Changed?.Invoke();
                return i;
            }
        }
        return -1;
    }

    public void Release(GameCharacter character)
    {
        int i = GetSlotIndex(character);
        if (i < 0) return;
        slots[i].character = null;
        slots[i].arrived = false;
        Changed?.Invoke();
    }

    public void MarkArrived(GameCharacter character)
    {
        int i = GetSlotIndex(character);
        if (i < 0) return;
        slots[i].arrived = true;
        Changed?.Invoke();
    }

    // ”шЄл нести мешок: место остаЄтс€ его, производство на паузе.
    public void MarkAway(GameCharacter character)
    {
        int i = GetSlotIndex(character);
        if (i < 0) return;
        slots[i].arrived = false;
        Changed?.Invoke();
    }

    public int GetSlotIndex(GameCharacter character)
    {
        for (int i = 0; i < slots.Length; i++) if (slots[i].character == character) return i;
        return -1;
    }

    public Vector3 GetSlotPosition(int index) => slots[index].position;

    public Vector3 GetSlotPositionFor(GameCharacter character)
    {
        int i = GetSlotIndex(character);
        return i >= 0 ? slots[i].position : character.transform.position;
    }

    public bool CanAssign(GameCharacter character) => HasFreeSlot || GetSlotIndex(character) >= 0;
}