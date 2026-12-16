using TMPro;
using UnityEngine;

public class GardenHud : MonoBehaviour
{
    [SerializeField] private GardenPlot garden;
    [SerializeField] private TMP_Text gardenText;

    private int lastGrowth = -1, lastMoisture = -1, lastStage = -1, lastWho = -1;
    private string lastWorker = "";

    private void Awake()
    {
        if (garden == null) garden = GameRefs.Garden;
    }

    private void Update()
    {
        if (garden == null || gardenText == null) return;

        int g = Mathf.RoundToInt(garden.Growth01 * 100f);
        int m = Mathf.RoundToInt(garden.Moisture);
        int st = (int)garden.Stage;
        int who = garden.IsOccupied ? 2 : (garden.IsReserved ? 1 : 0);
        string wn = garden.Worker != null ? garden.Worker.DisplayName : "";

        if (g == lastGrowth && m == lastMoisture && st == lastStage &&
            who == lastWho && wn == lastWorker) return;

        lastGrowth = g; lastMoisture = m; lastStage = st; lastWho = who; lastWorker = wn;

        string whoText = who == 2 ? $" · работает {wn}"
                       : who == 1 ? " · идёт работник"
                       : " · свободен";

        gardenText.text = $"Огород: {garden.StatusText}{whoText}";
    }
}