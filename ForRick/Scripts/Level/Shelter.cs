using System;
using UnityEngine;

// Убежище: кровати с резервацией. Изголовье = локальный +Z кровати.
public class Shelter : MonoBehaviour
{
    [SerializeField] private Transform[] beds;
    [SerializeField] private float approachDistance = 1.5f;

    [Header("Ориентация спящего (подгон под клип)")]
    [Tooltip("Разворот тела относительно изголовья. 0 или 180 — если ноги у подушки, переключи.")]
    [SerializeField] private float sleepYawOffset = 180f;
    [Tooltip("Сдвиг тела вдоль кровати в её локальных осях. Минус Z — ближе к ногам.")]
    [SerializeField] private Vector3 sleepLocalOffset = new Vector3(0f, 0f, -0.15f);

    public int Capacity => slots != null ? slots.Length : 0;
    public event Action Changed;

    public int OccupiedCount { get { int n = 0; foreach (Bed b in slots) if (b.arrived) n++; return n; } }
    public int ReservedCount { get { int n = 0; foreach (Bed b in slots) if (b.character != null && !b.arrived) n++; return n; } }
    public int FreeCount => Capacity - OccupiedCount - ReservedCount;
    public bool HasFreeBed => FreeCount > 0;

    private class Bed
    {
        public Vector3 standPoint;
        public Vector3 sleepPosition;
        public float sleepYaw;
        public GameCharacter character;
        public bool arrived;
        public MeshRenderer renderer;
        public Color baseColor;
    }

    private Bed[] slots;

    private void Awake()
    {
        if (beds == null || beds.Length == 0)
        {
            Debug.LogWarning($"{name}: не назначены кровати (Beds).", this);
            slots = new Bed[0];
            return;
        }

        slots = new Bed[beds.Length];
        for (int i = 0; i < beds.Length; i++)
        {
            Transform t = beds[i];
            float halfH = t.localScale.y * 0.5f;
            float floorY = t.position.y - halfH;
            float topY = t.position.y + halfH;

            // Подходим с противоположной от изголовья стороны.
            Vector3 stand = t.position - t.forward * approachDistance;
            Vector3 shift = t.TransformDirection(sleepLocalOffset);

            MeshRenderer r = t.GetComponent<MeshRenderer>();
            slots[i] = new Bed
            {
                standPoint = new Vector3(stand.x, floorY, stand.z),
                sleepPosition = new Vector3(t.position.x + shift.x, topY, t.position.z + shift.z),
                sleepYaw = t.eulerAngles.y + sleepYawOffset,
                renderer = r,
                baseColor = r != null ? r.sharedMaterial.color : Color.white
            };
        }
    }

    private void Update()
    {
        foreach (Bed b in slots)
        {
            if (b.renderer == null) continue;
            Color target = b.baseColor;
            if (b.character != null)
            {
                target = b.arrived
                    ? Color.Lerp(b.baseColor, Color.white, 0.45f)
                    : Color.Lerp(b.baseColor, new Color(1f, 0.78f, 0.25f),
                                 0.5f + 0.2f * Mathf.Sin(Time.unscaledTime * 5f));
            }
            b.renderer.material.color = Color.Lerp(b.renderer.material.color, target, Time.unscaledDeltaTime * 5f);
        }
    }

    public int TryReserve(GameCharacter character)
    {
        int existing = GetBedIndex(character);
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
        int i = GetBedIndex(character);
        if (i < 0) return;
        slots[i].character = null;
        slots[i].arrived = false;
        Changed?.Invoke();
    }

    public void MarkArrived(GameCharacter character)
    {
        int i = GetBedIndex(character);
        if (i < 0) return;
        slots[i].arrived = true;
        Changed?.Invoke();
    }

    public int GetBedIndex(GameCharacter character)
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i].character == character) return i;
        return -1;
    }

    public bool CanAssign(GameCharacter character) => HasFreeBed || GetBedIndex(character) >= 0;
    public Vector3 GetStandPoint(int index) => slots[index].standPoint;

    public Vector3 GetStandPointFor(GameCharacter character)
    {
        int i = GetBedIndex(character);
        return i >= 0 ? slots[i].standPoint : character.transform.position - Vector3.up;
    }

    public Vector3 GetSleepPositionFor(GameCharacter character)
    {
        int i = GetBedIndex(character);
        return i >= 0 ? slots[i].sleepPosition : character.transform.position - Vector3.up;
    }

    public float GetSleepYawFor(GameCharacter character)
    {
        int i = GetBedIndex(character);
        return i >= 0 ? slots[i].sleepYaw : character.transform.eulerAngles.y;
    }
}