using TMPro;
using UnityEngine;

public class GardenHud : MonoBehaviour
{
    [SerializeField] private GardenPlot garden;
    [SerializeField] private TMP_Text gardenText;

    private void Awake()
    {
        if (garden == null) garden = FindFirstObjectByType<GardenPlot>();
    }

    private void Update()
    {
        if (garden == null || gardenText == null) return;

        string who = garden.IsOccupied && garden.Worker != null
            ? $" · работает {garden.Worker.DisplayName}"
            : garden.IsReserved ? " · идёт работник" : " · свободен";

        gardenText.text = $"Огород: {garden.StatusText}{who}";
    }
}