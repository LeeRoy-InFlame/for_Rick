using System;
using UnityEngine;

// Столовая: склад еды + места для приёма пищи с резервацией.
public class Canteen : MonoBehaviour
{
    [SerializeField] private Transform[] seats;
    [SerializeField] private Transform depositPoint;
    [SerializeField] private float initialFood = 8f;

    [Header("Пункты сдачи: по одному на персонажа, чтобы не толкались")]
    [SerializeField] private Transform[] deliverySlots;
    private GameCharacter[] deliveryOwner;

    public float FoodStock { get; private set; }
    public int Capacity => slots != null ? slots.Length : 0;
    public event Action Changed;

    public int EatersCount { get { int n = 0; foreach (Seat s in slots) if (s.arrived) n++; return n; } }
    public int ReservedCount { get { int n = 0; foreach (Seat s in slots) if (s.character != null && !s.arrived) n++; return n; } }
    public int FreeCount => Capacity - EatersCount - ReservedCount;
    public bool HasFreeSeat => FreeCount > 0;
    public bool HasFood => FoodStock > 0.01f;
    public Vector3 DepositPosition => depositPoint != null ? depositPoint.position : transform.position;

    private class Seat
    {
        public Vector3 position;
        public GameCharacter character;
        public bool arrived;
        public MeshRenderer renderer;
        public Color baseColor;
    }

    private Seat[] slots;

    private void Awake()
    {
        FoodStock = Mathf.Max(0f, initialFood);
        if (seats == null || seats.Length == 0) { slots = new Seat[0]; return; }

        slots = new Seat[seats.Length];
        for (int i = 0; i < seats.Length; i++)
        {
            MeshRenderer r = seats[i] != null ? seats[i].GetComponent<MeshRenderer>() : null;
            slots[i] = new Seat
            {
                position = seats[i] != null ? seats[i].position : transform.position,
                renderer = r,
                baseColor = r != null ? r.sharedMaterial.color : Color.white
            };
        }

        deliveryOwner = new GameCharacter[deliverySlots != null ? deliverySlots.Length : 0];
    }

    private void Update()
    {
        foreach (Seat s in slots)
        {
            if (s.renderer == null) continue;
            Color target = s.baseColor;
            if (s.character != null)
                target = s.arrived
                    ? Color.Lerp(s.baseColor, Color.white, 0.5f)
                    : Color.Lerp(s.baseColor, new Color(1f, 0.78f, 0.25f), 0.5f + 0.2f * Mathf.Sin(Time.unscaledTime * 5f));
            s.renderer.material.color = Color.Lerp(s.renderer.material.color, target, Time.unscaledDeltaTime * 5f);
        }
    }

    public void Deposit(float amount)
    {
        if (amount <= 0f) return;
        FoodStock += amount;
        Changed?.Invoke();
    }

    public float Consume(float wanted)
    {
        float taken = Mathf.Min(FoodStock, Mathf.Max(0f, wanted));
        if (taken <= 0f) return 0f;
        FoodStock -= taken;
        Changed?.Invoke();
        return taken;
    }

    public int TryReserve(GameCharacter character)
    {
        int existing = GetSeatIndex(character);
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
        int i = GetSeatIndex(character);
        if (i < 0) return;
        slots[i].character = null;
        slots[i].arrived = false;
        Changed?.Invoke();
    }

    public void MarkArrived(GameCharacter character)
    {
        int i = GetSeatIndex(character);
        if (i < 0) return;
        slots[i].arrived = true;
        Changed?.Invoke();
    }

    public int GetSeatIndex(GameCharacter character)
    {
        for (int i = 0; i < slots.Length; i++) if (slots[i].character == character) return i;
        return -1;
    }

    public bool CanAssign(GameCharacter character) => HasFreeSeat || GetSeatIndex(character) >= 0;
    public Vector3 GetSeatPosition(int index) => slots[index].position;

    // ---------- ПУНКТЫ СДАЧИ ----------

    public int DeliverySlotCount => deliveryOwner != null ? deliveryOwner.Length : 0;

    public bool HasFreeDeliverySlot
    {
        get
        {
            if (deliveryOwner == null) return false;
            foreach (GameCharacter c in deliveryOwner) if (c == null) return true;
            return false;
        }
    }

    public bool CanDeliver(GameCharacter c)
    {
        if (deliveryOwner == null || deliveryOwner.Length == 0) return true; // слотов нет — старое поведение
        for (int i = 0; i < deliveryOwner.Length; i++)
            if (deliveryOwner[i] == null || deliveryOwner[i] == c) return true;
        return false;
    }

    public bool TryReserveDelivery(GameCharacter c)
    {
        if (deliveryOwner == null || deliveryOwner.Length == 0) return true;
        for (int i = 0; i < deliveryOwner.Length; i++)
        {
            if (deliveryOwner[i] == c) return true;
            if (deliveryOwner[i] == null) { deliveryOwner[i] = c; return true; }
        }
        return false;
    }

    public void ReleaseDelivery(GameCharacter c)
    {
        if (deliveryOwner == null) return;
        for (int i = 0; i < deliveryOwner.Length; i++)
            if (deliveryOwner[i] == c) deliveryOwner[i] = null;
    }

    public Vector3 GetDepositPositionFor(GameCharacter c)
    {
        if (deliveryOwner != null && deliverySlots != null)
        {
            for (int i = 0; i < deliveryOwner.Length && i < deliverySlots.Length; i++)
                if (deliveryOwner[i] == c && deliverySlots[i] != null) return deliverySlots[i].position;
        }
        return DepositPosition;
    }
}