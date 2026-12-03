using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Висит на Canvas. Каждый кадр читает GameClock и обновляет текст и кнопки.
public class TimeHud : MonoBehaviour
{
    [SerializeField] private GameClock clock;
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button speedButton;
    [SerializeField] private TMP_Text pauseButtonLabel;
    [SerializeField] private TMP_Text speedButtonLabel;

    private long lastSignature = long.MinValue;

    private void Start()
    {
        // Подписываем кнопки на методы часов прямо в коде.
        pauseButton.onClick.AddListener(clock.TogglePause);
        speedButton.onClick.AddListener(clock.ToggleSpeed);
    }

    private void Update()
    {
        if (clock == null) return;

        long sig = (long)Mathf.FloorToInt(clock.TotalHours * 60f) * 4L
                   + (clock.IsPaused ? 1L : 0L) + (clock.IsFast ? 2L : 0L);
        if (sig == lastSignature) return;
        lastSignature = sig;
        string phase = clock.IsDay ? "ДЕНЬ" : "НОЧЬ";
        string pauseMark = clock.IsPaused ? "   ·   ПАУЗА" : "";
        timeText.text = $"День {clock.Day}   {clock.GetTimeString()}   ·   {phase}{pauseMark}";

        pauseButtonLabel.text = clock.IsPaused ? "Пуск" : "Пауза";
        speedButtonLabel.text = clock.IsFast ? $"×{clock.FastMultiplier:0.#}" : "×1";
    }
}