using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum NotificationType { Info, Success, Warning, Danger }

// Единая точка уведомлений: GameToast.Show("текст", тип).
// Тост показывается по очереди, в журнал пишутся все события сразу.
[RequireComponent(typeof(CanvasGroup))]
public class GameToast : MonoBehaviour
{
    public static GameToast Instance { get; private set; }

    [SerializeField] private TMP_Text label;
    [SerializeField] private Image background;
    [SerializeField] private float duration = 2.4f;

    private CanvasGroup group;
    private readonly Queue<KeyValuePair<string, NotificationType>> queue = new();
    private float timer;
    private bool showing;

    private static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }
    private static readonly Color InfoBg = Hex("1B2434");
    private static readonly Color SuccessBg = Hex("143021");
    private static readonly Color WarningBg = Hex("3A2E10");
    private static readonly Color DangerBg = Hex("3A1618");
    private static readonly Color InfoText = Hex("9EC6F0");
    private static readonly Color SuccessText = Hex("6EE7A0");
    private static readonly Color WarningText = Hex("FFD75E");
    private static readonly Color DangerText = Hex("FF8A8A");

    public static bool suppressed;

    private void Awake()
    {
        Instance = this;
        group = GetComponent<CanvasGroup>();
        if (label == null) label = GetComponentInChildren<TMP_Text>();
        if (background == null) background = GetComponent<Image>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    public static void Show(string message) => Show(message, NotificationType.Info);

    public static void Show(string message, NotificationType type)
    {
        if (suppressed) return;
        if (Instance == null) return;
        Instance.Enqueue(message, type);
    }

    private void Enqueue(string message, NotificationType type)
    {
        queue.Enqueue(new KeyValuePair<string, NotificationType>(message, type));
        while (queue.Count > 6) queue.Dequeue();
        EventLogUI.Add(message, type);
        GameAudio.PlayNotification(type);
    }

    private void Update()
    {
        if (!showing && queue.Count > 0)
        {
            var item = queue.Dequeue();
            if (label != null)
            {
                label.text = item.Key;
                label.color = item.Value switch
                {
                    NotificationType.Success => SuccessText,
                    NotificationType.Warning => WarningText,
                    NotificationType.Danger => DangerText,
                    _ => InfoText
                };
            }
            if (background != null)
            {
                background.color = item.Value switch
                {
                    NotificationType.Success => SuccessBg,
                    NotificationType.Warning => WarningBg,
                    NotificationType.Danger => DangerBg,
                    _ => InfoBg
                };
            }
            // Если очередь копится — показываем быстрее, не задерживаем игрока.
            timer = queue.Count > 0 ? 1.4f : duration;
            showing = true;
        }

        if (!showing) { group.alpha = 0f; return; }

        timer -= Time.unscaledDeltaTime;
        float fadeIn = Mathf.Clamp01((duration - timer) / 0.15f);
        float fadeOut = Mathf.Clamp01(timer / 0.35f);
        group.alpha = Mathf.Min(fadeIn, fadeOut);
        if (timer <= 0f) { showing = false; group.alpha = 0f; }
    }
}