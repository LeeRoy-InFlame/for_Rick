using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Процедурный звук: никаких файлов, всё генерируется при старте.
public class GameAudio : MonoBehaviour
{
    public static GameAudio Instance { get; private set; }
    public static bool Muted { get; private set; }

    [SerializeField] private AudioSource source;
    [SerializeField] private Button toggleButton;
    [SerializeField, Range(0f, 1f)] private float volume = 0.3f;

    private TMP_Text toggleLabel;
    private bool lastMuted;
    private AudioClip infoClip, successClip, warningClip, dangerClip, clickClip;

    private void Awake()
    {
        Instance = this;
        if (source == null) source = GetComponent<AudioSource>();
        if (source == null) source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.volume = 1f;

        infoClip = MakeTone("ntf_info", 620f, 0.10f, 40f);
        successClip = MakeTone("ntf_success", 720f, 0.16f, 260f);
        warningClip = MakeTone("ntf_warning", 430f, 0.20f, -70f);
        dangerClip = MakeTone("ntf_danger", 240f, 0.30f, -110f);
        clickClip = MakeTone("ui_click", 950f, 0.045f, -120f);

        if (toggleButton != null)
        {
            toggleLabel = toggleButton.GetComponentInChildren<TMP_Text>();
            toggleButton.onClick.AddListener(() => SetMuted(!Muted));
        }
        UpdateLabel();
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Update()
    {
        if (Muted == lastMuted) return;
        lastMuted = Muted;
        UpdateLabel();
    }

    private void UpdateLabel()
    {
        if (toggleLabel != null) toggleLabel.text = Muted ? "Звук: выкл" : "Звук: вкл";
    }

    public static void SetMuted(bool value)
    {
        Muted = value;
        if (Instance != null && Instance.source != null) Instance.source.mute = value;
    }

    public static void PlayNotification(NotificationType type)
    {
        if (Instance == null || Muted) return;
        AudioClip clip = type switch
        {
            NotificationType.Success => Instance.successClip,
            NotificationType.Warning => Instance.warningClip,
            NotificationType.Danger => Instance.dangerClip,
            _ => Instance.infoClip
        };
        Instance.source.PlayOneShot(clip, Instance.volume);
    }

    public static void PlayClick()
    {
        if (Instance == null || Muted) return;
        Instance.source.PlayOneShot(Instance.clickClip, Instance.volume * 0.7f);
    }

    // Синус с мягкой огибающей и лёгким скольжением частоты.
    private static AudioClip MakeTone(string clipName, float freq, float seconds, float glide)
    {
        const int rate = 44100;
        int n = Mathf.CeilToInt(rate * seconds);
        float[] data = new float[n];
        float phase = 0f;
        for (int i = 0; i < n; i++)
        {
            float k = i / (float)n;
            phase += 2f * Mathf.PI * (freq + glide * k) / rate;
            data[i] = Mathf.Sin(phase) * Mathf.Sin(k * Mathf.PI) * 0.6f;
        }
        AudioClip clip = AudioClip.Create(clipName, n, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }
}