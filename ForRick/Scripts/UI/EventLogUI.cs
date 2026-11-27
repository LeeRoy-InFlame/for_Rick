using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Журнал: последние события с меткой игрового времени и цветным маркером типа.
public class EventLogUI : MonoBehaviour
{
    public static EventLogUI Instance { get; private set; }

    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text logText;
    [SerializeField] private Button toggleButton;
    [SerializeField] private int maxEntries = 6;

    private readonly List<string> entries = new();
    private GameClock clock;
    private TMP_Text toggleLabel;
    private bool visible = true;

    private void Awake()
    {
        Instance = this;
        clock = FindFirstObjectByType<GameClock>();
        if (toggleButton != null)
        {
            toggleLabel = toggleButton.GetComponentInChildren<TMP_Text>();
            toggleButton.onClick.AddListener(Toggle);
        }
        Apply();
        Render();
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    public static void Add(string message, NotificationType type)
    {
        if (Instance != null) Instance.AddInternal(message, type);
    }

    private void AddInternal(string message, NotificationType type)
    {
        string stamp = clock != null ? $"Д{clock.Day} {clock.GetTimeString()}" : "--:--";
        string color = type switch
        {
            NotificationType.Success => "2ECC71",
            NotificationType.Warning => "F1C40F",
            NotificationType.Danger => "E74C3C",
            _ => "7FB2E5"
        };
        entries.Add($"<color=#{color}>●</color> <color=#8A94A6>{stamp}</color>  {message}");
        while (entries.Count > 40) entries.RemoveAt(0);
        Render();
    }

    private void Render()
    {
        if (logText == null) return;
        if (entries.Count == 0)
        {
            logText.text = "<color=#8A94A6>Событий пока нет</color>";
            return;
        }
        int from = Mathf.Max(0, entries.Count - Mathf.Max(1, maxEntries));
        StringBuilder sb = new StringBuilder();
        for (int i = entries.Count - 1; i >= from; i--) sb.AppendLine(entries[i]);
        logText.text = sb.ToString();
    }

    private void Toggle()
    {
        visible = !visible;
        Apply();
    }

    private void Apply()
    {
        if (panel != null) panel.SetActive(visible);
        if (toggleLabel != null) toggleLabel.text = visible ? "Скрыть" : "Журнал";
    }
}