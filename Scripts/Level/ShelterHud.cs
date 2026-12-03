using TMPro;
using UnityEngine;

public class ShelterHud : MonoBehaviour
{
    [SerializeField] private Shelter shelter;
    [SerializeField] private TMP_Text shelterText;

    private int lastOccupied = -1, lastReserved = -1, lastFree = -1, lastCapacity = -1;

    private void Awake()
    {
        if (shelter == null) shelter = GameRefs.Shelter;
    }

    private void Update()
    {
        if (shelter == null || shelterText == null) return;

        int o = shelter.OccupiedCount;
        int r = shelter.ReservedCount;
        int f = shelter.FreeCount;
        int c = shelter.Capacity;

        if (o == lastOccupied && r == lastReserved && f == lastFree && c == lastCapacity) return;

        lastOccupied = o; lastReserved = r; lastFree = f; lastCapacity = c;

        shelterText.text = $"Убежище: {o}/{c} занято   ·   Резерв: {r}   ·   Свободно: {f}";
    }
}