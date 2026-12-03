using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Именные таблички над юнитами. Живут в Overlay-канвасе, поэтому видны СКВОЗЬ любую геометрию.
// Порядок выполнения после камеры — иначе таблички отстают на кадр при движении камеры.
[DefaultExecutionOrder(200)]
public class UnitNameplates : MonoBehaviour
{
    [Header("Ссылки (можно оставить пустыми)")]
    [SerializeField] private Camera cam;
    [SerializeField] private SelectionManager selection;
    [SerializeField] private TMP_FontAsset font;

    [Header("Положение")]
    [Tooltip("Высота над корнем юнита. Корень стоит на метр выше пола.")]
    [SerializeField] private float heightAboveRoot = 1.5f;
    [SerializeField] private float heightWhenLying = 0.55f;
    [SerializeField] private float screenOffsetY = 6f;

    [Header("Масштаб от камеры")]
    [SerializeField] private float referenceOrthoSize = 11f;
    [SerializeField] private float referenceDistance = 20f;
    [SerializeField] private float minScale = 0.65f;
    [SerializeField] private float maxScale = 1.35f;

    [Header("Стиль")]
    [SerializeField] private Vector2 plateSize = new Vector2(220f, 62f);
    [SerializeField] private int nameFontSize = 26;
    [SerializeField] private int subFontSize = 18;
    [SerializeField] private bool showSubtitle = true;

    private RectTransform layer;
    private readonly Dictionary<GameCharacter, Plate> plates = new Dictionary<GameCharacter, Plate>();
    private readonly List<GameCharacter> removeBuffer = new List<GameCharacter>();
    private float syncTimer;

    private static Color Hex(string h, float a)
    { ColorUtility.TryParseHtmlString("#" + h, out Color c); c.a = a; return c; }

    private static readonly Color Bg = Hex("0E1219", 0.78f);
    private static readonly Color BgSelected = Hex("1B2432", 0.94f);
    private static readonly Color NameNormal = Color.white;
    private static readonly Color NameDown = Hex("FF6B6B", 1f);
    private static readonly Color SubNormal = Hex("8A94A6", 1f);
    private static readonly Color SubDown = Hex("E74C3C", 1f);

    private class Plate
    {
        public RectTransform root;
        public Image bg;
        public RectTransform accent;
        public TMP_Text name;
        public TMP_Text sub;
        public int sig = int.MinValue;
        public string lastName, lastProfile;
    }

    private void Awake()
    {
        if (cam == null) cam = Camera.main;
        if (selection == null) selection = GameRefs.Selection;

        if (font == null)
        {
            TMP_Text any = FindFirstObjectByType<TMP_Text>();
            if (any != null) font = any.font;
        }
        if (font == null) font = TMP_Settings.defaultFontAsset;

        BuildLayer();
        Sync();
    }

    private void BuildLayer()
    {
        if (layer != null) return;

        GameObject go = new GameObject("NameplateLayer", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        go.transform.SetAsFirstSibling();   // рисуем ПОД остальным UI, но НАД 3D-сценой

        layer = (RectTransform)go.transform;
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.offsetMin = Vector2.zero;
        layer.offsetMax = Vector2.zero;

        CanvasGroup cg = go.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;   // таблички не должны перехватывать клики по миру
        cg.interactable = false;
    }

    private void LateUpdate()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null || layer == null) return;

        syncTimer -= Time.unscaledDeltaTime;
        if (syncTimer <= 0f) { syncTimer = 0.25f; Sync(); }

        GameCharacter sel = selection != null ? selection.Selected : null;

        foreach (KeyValuePair<GameCharacter, Plate> kv in plates)
        {
            if (kv.Key == null) continue;
            UpdatePlate(kv.Key, kv.Value, kv.Key == sel);
        }
    }

    // Подхватываем новых юнитов и убираем исчезнувших — пригодится при спавне.
    private void Sync()
    {
        removeBuffer.Clear();
        foreach (KeyValuePair<GameCharacter, Plate> kv in plates)
            if (kv.Key == null || !GameCharacter.All.Contains(kv.Key)) removeBuffer.Add(kv.Key);

        for (int i = 0; i < removeBuffer.Count; i++)
        {
            Plate p = plates[removeBuffer[i]];
            if (p != null && p.root != null) Destroy(p.root.gameObject);
            plates.Remove(removeBuffer[i]);
        }

        for (int i = 0; i < GameCharacter.All.Count; i++)
        {
            GameCharacter c = GameCharacter.All[i];
            if (c == null || plates.ContainsKey(c)) continue;
            plates[c] = CreatePlate(c);
        }
    }

    private Plate CreatePlate(GameCharacter c)
    {
        // Высота считается от шрифта, а не задаётся руками — текст больше не исчезнет.
        float nameH = nameFontSize * 1.4f;
        float subH = showSubtitle ? subFontSize * 1.4f : 0f;
        float height = 6f + nameH + subH;

        GameObject go = new GameObject("Plate_" + c.DisplayName, typeof(RectTransform));
        go.transform.SetParent(layer, false);

        RectTransform rt = (RectTransform)go.transform;
        rt.sizeDelta = new Vector2(plateSize.x, height);   // Y у Plate Size больше не используется
        rt.pivot = new Vector2(0.5f, 0f);

        Image bg = go.AddComponent<Image>();
        bg.color = Bg;
        bg.raycastTarget = false;

        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.55f);
        outline.effectDistance = new Vector2(1f, -1f);

        GameObject stripe = new GameObject("Accent", typeof(RectTransform));
        stripe.transform.SetParent(rt, false);
        RectTransform acc = (RectTransform)stripe.transform;
        acc.anchorMin = new Vector2(0f, 0f);
        acc.anchorMax = new Vector2(0f, 1f);
        acc.pivot = new Vector2(0f, 0.5f);
        acc.sizeDelta = new Vector2(4f, 0f);
        acc.anchoredPosition = Vector2.zero;
        Image accImg = stripe.AddComponent<Image>();
        accImg.color = c.AccentColor;
        accImg.raycastTarget = false;

        Plate p = new Plate { root = rt, bg = bg, accent = acc };

        p.name = MakeText(rt, "Name", nameFontSize, FontStyles.Bold, NameNormal, nameH, -3f);
        // Страховка: если имя длинное или шрифт крупный — ужмётся, а не пропадёт.
        p.name.enableAutoSizing = true;
        p.name.fontSizeMin = 12f;
        p.name.fontSizeMax = nameFontSize;

        p.sub = MakeText(rt, "Sub", subFontSize, FontStyles.Normal, SubNormal, subH, -(3f + nameH));
        p.sub.gameObject.SetActive(showSubtitle);

        return p;
    }

    private TMP_Text MakeText(Transform parent, string label, int size, FontStyles style, Color color,
                              float height, float yOffset)
    {
        GameObject go = new GameObject(label, typeof(RectTransform));
        go.transform.SetParent(parent, false);

        RectTransform rt = (RectTransform)go.transform;
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(1f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.sizeDelta = new Vector2(-20f, height);
        rt.anchoredPosition = new Vector2(2f, yOffset);

        TMP_Text t = go.AddComponent<TextMeshProUGUI>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = TextAlignmentOptions.Center;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        return t;
    }

    private void UpdatePlate(GameCharacter c, Plate p, bool selected)
    {
        bool lying = c.Motor != null && c.Motor.IsBodyDown;
        Vector3 world = c.transform.position + Vector3.up * (lying ? heightWhenLying : heightAboveRoot);
        Vector3 sp = cam.WorldToScreenPoint(world);

        bool visible = sp.z > 0.01f &&
                       sp.x > -120f && sp.x < Screen.width + 120f &&
                       sp.y > -80f && sp.y < Screen.height + 80f;

        if (p.root.gameObject.activeSelf != visible) p.root.gameObject.SetActive(visible);
        if (!visible) return;

        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(layer, sp, null, out Vector2 local))
            p.root.anchoredPosition = local + new Vector2(0f, screenOffsetY);

        float scale = cam.orthographic
            ? referenceOrthoSize / Mathf.Max(0.01f, cam.orthographicSize)
            : referenceDistance / Mathf.Max(0.5f, sp.z);
        p.root.localScale = Vector3.one * Mathf.Clamp(scale, minScale, maxScale);

        // ---- содержимое пересобираем только при изменении ----
        bool down = c.Stats != null && c.Stats.IsUnconscious;
        bool asleep = !down && c.Brain != null && c.Brain.State == CharacterState.Sleeping;
        int sig = (int)c.Profession * 8 + (down ? 4 : asleep ? 2 : 0) + (selected ? 1 : 0);
        string profileName = c.ProfileName;

        if (sig == p.sig && c.DisplayName == p.lastName && profileName == p.lastProfile) return;
        p.sig = sig;
        p.lastName = c.DisplayName;
        p.lastProfile = profileName;

        p.name.text = c.DisplayName;
        p.name.color = down ? NameDown : NameNormal;

        if (showSubtitle)
        {
            string prof = c.Profession != Profession.None ? ProfessionInfo.Label(c.Profession) : "";
            string tail = string.IsNullOrEmpty(profileName) ? prof
                        : string.IsNullOrEmpty(prof) ? profileName
                        : profileName + " · " + prof;

            p.sub.text = down ? "Без сознания" : asleep ? "Спит" : tail;
            p.sub.color = down ? SubDown : SubNormal;
        }

        p.bg.color = selected ? BgSelected : Bg;
        p.accent.sizeDelta = new Vector2(selected ? 7f : 4f, 0f);
        Image accImg = p.accent.GetComponent<Image>();
        if (accImg != null) accImg.color = c.AccentColor;
    }

    private void OnDestroy()
    {
        foreach (KeyValuePair<GameCharacter, Plate> kv in plates)
            if (kv.Value != null && kv.Value.root != null) Destroy(kv.Value.root.gameObject);
        plates.Clear();
    }
}