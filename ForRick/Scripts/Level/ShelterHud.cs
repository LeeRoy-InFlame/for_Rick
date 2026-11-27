using TMPro;
using UnityEngine;

public class ShelterHud : MonoBehaviour
{
    [SerializeField] private Shelter shelter;
    [SerializeField] private TMP_Text shelterText;

    private void Awake()
    {
        if (shelter == null) shelter = FindFirstObjectByType<Shelter>();
    }

    private void Update()
    {
        if (shelter == null || shelterText == null) return;
        shelterText.text = $"Убежище: {shelter.OccupiedCount}/{shelter.Capacity} занято   ·   Резерв: {shelter.ReservedCount}   ·   Свободно: {shelter.FreeCount}";
    }
}