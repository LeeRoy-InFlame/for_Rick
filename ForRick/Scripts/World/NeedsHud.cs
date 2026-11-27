using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class NeedsHud : MonoBehaviour
{
    [SerializeField] private Canteen canteen;
    [SerializeField] private TMP_Text canteenText;
    [SerializeField] private NeedsSettings settings;
    [SerializeField] private Button autoButton;

    private TMP_Text autoLabel;
    private bool lastAuto;

    private void Awake()
    {
        if (canteen == null) canteen = FindFirstObjectByType<Canteen>();
        if (settings == null)
        {
            CharacterNeeds any = FindFirstObjectByType<CharacterNeeds>();
            if (any != null) settings = any.Settings;
        }
        if (autoButton != null)
        {
            autoLabel = autoButton.GetComponentInChildren<TMP_Text>();
            autoButton.onClick.AddListener(ToggleAuto);
        }
        lastAuto = IsAuto;
        UpdateLabel();
    }

    private bool IsAuto => settings != null && settings.autoEat && settings.autoSleep;

    private void ToggleAuto()
    {
        if (settings == null) return;
        bool on = !IsAuto;
        settings.autoEat = on;
        settings.autoSleep = on;
        GameToast.Show(on ? "Автоматика нужд включена" : "Автоматика нужд выключена");
    }

    private void Update()
    {
        if (canteenText != null && canteen != null)
            canteenText.text = $"Столовая: еда {canteen.FoodStock:0.#}   ·   Едят: {canteen.EatersCount}/{canteen.Capacity}   ·   Резерв: {canteen.ReservedCount}";

        if (IsAuto == lastAuto) return;
        lastAuto = IsAuto;
        UpdateLabel();
    }

    private void UpdateLabel()
    {
        if (autoLabel != null) autoLabel.text = IsAuto ? "Авто: вкл" : "Авто: выкл";
    }
}