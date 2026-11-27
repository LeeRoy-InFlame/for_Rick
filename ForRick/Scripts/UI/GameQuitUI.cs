using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

//  нопка выхода + модальное подтверждение.
// ѕока диалог открыт Ч игра на паузе; Ђќтменаї возвращает прежнее состо€ние.
public class GameQuitUI : MonoBehaviour
{
    [SerializeField] private Button quitButton;
    [SerializeField] private GameObject dialogRoot;
    [SerializeField] private RectTransform dialogPanel;
    [SerializeField] private Button confirmButton;
    [SerializeField] private Button cancelButton;
    [SerializeField] private GameClock clock;

    private CanvasGroup group;
    private bool open;
    private bool wasPaused;
    private float anim;
    private const float AnimDuration = 0.16f;

    public bool IsOpen => open;

    private void Awake()
    {
        if (clock == null) clock = FindFirstObjectByType<GameClock>();

        if (quitButton != null) quitButton.onClick.AddListener(Open);
        else Debug.LogError("GameQuitUI: не назначен Quit Button.", this);

        if (confirmButton != null) confirmButton.onClick.AddListener(QuitGame);
        else Debug.LogError("GameQuitUI: не назначен Confirm Button.", this);

        if (cancelButton != null) cancelButton.onClick.AddListener(Close);
        else Debug.LogError("GameQuitUI: не назначен Cancel Button.", this);

        if (dialogRoot != null)
        {
            group = dialogRoot.GetComponent<CanvasGroup>();
            if (group == null) group = dialogRoot.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.blocksRaycasts = false;
            group.interactable = false;
        }
        else Debug.LogError("GameQuitUI: не назначен Dialog Root.", this);
    }

    private void Update()
    {
        // Escape в редакторе Ч быстро проверить диалог, не тыка€ мышью.
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            if (open) Close(); else Open();
        }

        if (group == null) return;
        float target = open ? 1f : 0f;
        anim = Mathf.MoveTowards(anim, target, Time.unscaledDeltaTime / AnimDuration);
        float e = 1f - Mathf.Pow(1f - anim, 3f);

        group.alpha = e;
        group.blocksRaycasts = anim > 0.5f;
        group.interactable = anim > 0.5f;
        if (dialogPanel != null) dialogPanel.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, e);
    }

    public void Open()
    {
        if (open) return;
        open = true;
        wasPaused = clock != null && clock.IsPaused;
        if (clock != null) clock.SetPaused(true);
        GameAudio.PlayClick();
    }

    public void Close()
    {
        if (!open) return;
        open = false;
        if (clock != null) clock.SetPaused(wasPaused);
        GameAudio.PlayClick();
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}