using TMPro;
using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(CanvasGroup))]
public class CharacterCardUI : MonoBehaviour
{
    [SerializeField] private SelectionManager selection;
    [SerializeField] private WorkPoint workPoint;
    [SerializeField] private Shelter shelter;
    [SerializeField] private Canteen canteen;
    [SerializeField] private MedTent medTent;

    private TMP_Text nameText, staminaText, actionText, effText, commandHint, stopLabel, helpLabel;
    private TMP_Text satietyText, carriedText;
    private Image background, accent, barFill, foodBarFill;
    private Button closeButton, workButton, sleepButton, stopButton, helpButton, eatButton, deliverButton;
    private Button professionButton, cookButton;
    private TMP_Text professionLabel, cookLabel;
    private CanvasGroup group;
    private RectTransform rect;
    private Vector2 basePos;
    private GameCharacter current;
    private float anim;
    private const float AnimDuration = 0.18f;

    private long lastTextSignature = long.MinValue;
    private string lastName = null;
    private GameCharacter lastCharacter;
    private UnitProfile lastProfile;

    private static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }
    private static readonly Color NormalBg = Hex("232A38");
    private static readonly Color KnockedBg = Hex("2A2026");
    private static readonly Color Green = Hex("2ECC71");
    private static readonly Color Amber = Hex("F1C40F");
    private static readonly Color Red = Hex("E74C3C");
    private static readonly Color Gray = Hex("6B7280");
    private static readonly Color Secondary = Hex("B8C2D0");
    private static readonly Color Hint = Hex("8A94A6");

    private void Awake()
    {
        if (selection == null) selection = GameRefs.Selection;
        if (workPoint == null) workPoint = GameRefs.WorkPoint;
        if (shelter == null) shelter = GameRefs.Shelter;
        if (canteen == null) canteen = GameRefs.Canteen;
        if (medTent == null) medTent = GameRefs.MedTent;

        rect = GetComponent<RectTransform>();
        basePos = rect.anchoredPosition;
        group = GetComponent<CanvasGroup>();
        group.alpha = 0f; group.blocksRaycasts = false; group.interactable = false;

        background = GetComponent<Image>();
        nameText = transform.Find("NameText").GetComponent<TMP_Text>();
        staminaText = transform.Find("StaminaText").GetComponent<TMP_Text>();
        actionText = transform.Find("ActionText").GetComponent<TMP_Text>();
        effText = transform.Find("EffText").GetComponent<TMP_Text>();
        accent = transform.Find("Accent").GetComponent<Image>();
        barFill = transform.Find("BarBg/BarFill").GetComponent<Image>();
        satietyText = transform.Find("SatietyText").GetComponent<TMP_Text>();
        carriedText = transform.Find("CarriedText").GetComponent<TMP_Text>();
        foodBarFill = transform.Find("FoodBarBg/FoodBarFill").GetComponent<Image>();
        commandHint = transform.Find("CommandHint").GetComponent<TMP_Text>();
        closeButton = transform.Find("CloseButton").GetComponent<Button>();
        workButton = transform.Find("WorkButton").GetComponent<Button>();
        sleepButton = transform.Find("SleepButton").GetComponent<Button>();
        stopButton = transform.Find("StopButton").GetComponent<Button>();
        helpButton = transform.Find("HelpButton").GetComponent<Button>();
        eatButton = transform.Find("EatButton").GetComponent<Button>();
        deliverButton = transform.Find("DeliverButton").GetComponent<Button>();
        stopLabel = stopButton.GetComponentInChildren<TMP_Text>();
        helpLabel = helpButton.GetComponentInChildren<TMP_Text>();
        professionButton = transform.Find("ProfessionButton").GetComponent<Button>();
        cookButton = transform.Find("CookButton").GetComponent<Button>();
        professionLabel = professionButton.GetComponentInChildren<TMP_Text>();
        cookLabel = cookButton.GetComponentInChildren<TMP_Text>();

        professionButton.onClick.AddListener(() =>
        {
            if (current == null) return;
            Profession next = current.Profession switch
            {
                Profession.None => Profession.Cook,
                Profession.Cook => Profession.Doctor,
                _ => Profession.None
            };
            current.SetProfession(next);
            lastTextSignature = long.MinValue;   // форсируем обновление подписей
        });
        cookButton.onClick.AddListener(() =>
        {
            if (selection != null) selection.CancelHelpMode(null);
            if (current != null && current.Brain != null && canteen != null) current.Brain.AssignCook(canteen);
        });

        closeButton.onClick.AddListener(() => { if (selection != null) selection.Deselect(); });
        workButton.onClick.AddListener(() =>
        {
            if (selection != null) selection.CancelHelpMode(null);
            if (current != null && current.Brain != null && workPoint != null) current.Brain.AssignWork(workPoint);
        });
        sleepButton.onClick.AddListener(() =>
        {
            if (selection != null) selection.CancelHelpMode(null);
            if (current != null && current.Brain != null && shelter != null) current.Brain.AssignSleep(shelter);
        });
        eatButton.onClick.AddListener(() =>
        {
            if (selection != null) selection.CancelHelpMode(null);
            if (current != null && current.Brain != null && canteen != null) current.Brain.AssignEat(canteen);
        });
        deliverButton.onClick.AddListener(() =>
        {
            if (selection != null) selection.CancelHelpMode(null);
            if (current != null && current.Brain != null && canteen != null) current.Brain.AssignHaul(canteen);
        });
        stopButton.onClick.AddListener(() =>
        {
            if (selection != null) selection.CancelHelpMode(null);
            if (current != null && current.Brain != null) current.Brain.StopAll();
        });
        helpButton.onClick.AddListener(() =>
        {
            if (selection == null) return;
            if (selection.IsHelpMode) selection.CancelHelpMode("Помощь отменена");
            else selection.BeginHelpMode();
        });

        if (selection != null)
        {
            selection.SelectionChanged += OnSelectionChanged;
            current = selection.Selected;
        }
    }

    private void OnDestroy() { if (selection != null) selection.SelectionChanged -= OnSelectionChanged; }

    private void OnSelectionChanged(GameCharacter character)
    {
        if (character != null && current != null && anim > 0.9f) anim = 0.6f;
        current = character;
    }

    private void Update()
    {
        float target = current != null ? 1f : 0f;
        anim = Mathf.MoveTowards(anim, target, Time.unscaledDeltaTime / AnimDuration);
        float e = 1f - Mathf.Pow(1f - anim, 3f);

        group.alpha = e;
        group.blocksRaycasts = e > 0.5f;
        group.interactable = e > 0.5f;
        rect.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
        rect.anchoredPosition = basePos + new Vector2(0f, (1f - e) * -12f);

        if (current == null || current.Stats == null) return;
        CharacterStats s = current.Stats;
        CharacterBrain b = current.Brain;
        CharacterNeeds n = current.Needs;

        // ---- ВИЗУАЛ: каждый кадр, дешёвый, без аллокаций ----
        barFill.fillAmount = s.Stamina / 100f;
        barFill.color = s.IsUnconscious ? Gray : s.Efficiency >= 1f ? Green : s.Efficiency >= 0.8f ? Amber : Red;

        if (n != null)
        {
            foodBarFill.fillAmount = n.Satiety / 100f;
            foodBarFill.color = n.IsStarving ? Red : n.Satiety > 60f ? Green : Amber;
        }

        accent.color = current.AccentColor;
        background.color = s.IsUnconscious ? KnockedBg : NormalBg;
        actionText.color = s.IsUnconscious ? Red : Secondary;
        commandHint.color = Hint;

        bool alive = !s.IsUnconscious;
        bool visible = e > 0.5f;
        bool helpMode = selection != null && selection.IsHelpMode;
        bool busySleep = b != null && (b.State == CharacterState.Sleeping || b.State == CharacterState.GoingToSleep);
        bool busyEat = b != null && (b.State == CharacterState.Eating || b.State == CharacterState.GoingToEat ||
                             b.State == CharacterState.WaitingFood);
        bool canHelp = alive && visible && selection != null &&
                       (helpMode || (selection.HasHelpTargets() && medTent != null && medTent.HasFreeCot));

        workButton.interactable = alive && visible && !helpMode && workPoint != null && workPoint.CanAssign(current);
        sleepButton.interactable = alive && visible && !helpMode && !busySleep && shelter != null && shelter.CanAssign(current);
        eatButton.interactable = alive && visible && !helpMode && !busyEat && canteen != null && canteen.CanServe && canteen.CanAssign(current);
        deliverButton.interactable = alive && visible && !helpMode && canteen != null &&
                                     b != null && b.CarriedFood > 0.05f &&
                                     b.State != CharacterState.Hauling && !b.IsBusyWithOthers;
        stopButton.interactable = alive && visible && !helpMode;
        helpButton.interactable = canHelp;
        professionButton.interactable = alive && visible && !helpMode;
        cookButton.interactable = alive && visible && !helpMode && canteen != null &&
                                  current.Profession == Profession.Cook && canteen.CanCook(current) &&
                                  b != null && b.State != CharacterState.Cooking && b.State != CharacterState.GoingToCook;

        // ---- ТЕКСТ: только когда что-то реально изменилось ----
        long sig = TextSignature(s, b, n);
        if (sig == lastTextSignature && current.DisplayName == lastName &&
    current == lastCharacter && current.Profile == lastProfile) return;
        lastTextSignature = sig;
        lastName = current.DisplayName;
        lastCharacter = current;
        lastProfile = current.Profile;

        string profileName = current.ProfileName;
        nameText.text = string.IsNullOrEmpty(profileName) ? lastName : lastName + "  ·  " + profileName;
        staminaText.text = $"Силы: {Mathf.CeilToInt(s.Stamina)}/100";
        effText.text = $"Эфф. {Mathf.RoundToInt(s.Efficiency * 100f)}%";
        actionText.text = GetActionText();
        carriedText.text = b != null ? $"Мешок: {b.CarriedFood:0.#}/{b.CarryLimit:0.#}" : "Мешок: 0";

        if (n != null) satietyText.text = $"Сытость: {Mathf.CeilToInt(n.Satiety)}/100";

        string hint = GetCommandHint();
        if (b != null && b.IsPlayerCommand) hint = "Игрок · " + hint;
        commandHint.text = hint;

        if (stopLabel != null) stopLabel.text = b != null && b.State == CharacterState.Sleeping ? "Проснуться" : "Стоп";
        if (helpLabel != null) helpLabel.text = helpMode ? "Отмена" : "Помочь";
        if (professionLabel != null) professionLabel.text = "Проф.: " + ProfessionInfo.Label(current.Profession);
        if (cookLabel != null) cookLabel.text = "На кухню";
    }

    // Дешёвая подпись всех значений, из которых собираются строки.
    private long TextSignature(CharacterStats s, CharacterBrain b, CharacterNeeds n)
    {
        unchecked
        {
            long h = 17;
            h = h * 31 + Mathf.CeilToInt(s.Stamina);
            h = h * 31 + Mathf.RoundToInt(s.Efficiency * 100f);
            h = h * 31 + (s.IsUnconscious ? 1 : 0);
            h = h * 31 + (b != null ? (int)b.State : -1);
            h = h * 31 + (b != null ? (int)b.CurrentGardenTask : -1);
            h = h * 31 + (b != null ? Mathf.RoundToInt(b.CarriedFood * 10f) : 0);
            h = h * 31 + (b != null && b.IsPlayerCommand ? 1 : 0);
            h = h * 31 + (n != null ? Mathf.CeilToInt(n.Satiety) : -1);
            h = h * 31 + (selection != null && selection.IsHelpMode ? 1 : 0);
            h = h * 31 + (workPoint != null ? workPoint.FreeCount * 100 + workPoint.Capacity : -1);
            h = h * 31 + (shelter != null ? shelter.FreeCount * 100 + shelter.Capacity : -1);
            h = h * 31 + (canteen != null ? Mathf.FloorToInt(canteen.FoodStock) : -1);
            h = h * 31 + (current.Motor.IsMoving ? 1 : 0);
            h = h * 31 + (int)current.Profession;
            h = h * 31 + (canteen != null && canteen.HasCook ? 1 : 0);
            return h;
        }
    }

    private string GetActionText()
    {
        CharacterBrain b = current.Brain;
        if (b != null)
        {
            string t = CharacterStateText.Action(b.State, b.CurrentGardenTask);
            if (t != null) return t;
        }
        if (current.Stats.IsUnconscious) return "Без сознания";
        return current.Motor.IsMoving ? "Идёт" : "Стоит";
    }

    private string GetCommandHint()
    {
        if (selection != null && selection.IsHelpMode) return "Тапни по лежащему персонажу";

        CharacterBrain b = current.Brain;
        if (b != null)
        {
            string t = CharacterStateText.Hint(b.State);
            if (t != null) return t;
        }

        if (current.Stats.IsUnconscious) return "Без сознания — нужна помощь";

        string work = workPoint != null ? $"Точка {workPoint.FreeCount}/{workPoint.Capacity}" : "Точка —";
        string beds = shelter != null ? $"Кровати {shelter.FreeCount}/{shelter.Capacity}" : "Кровати —";
        string food = canteen != null ? $"Еда {canteen.FoodStock:0}" : "Еда —";
        return $"{work} · {beds} · {food}";
    }
}