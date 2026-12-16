using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CharacterMotor))]
[RequireComponent(typeof(CharacterStats))]
public class GameCharacter : MonoBehaviour
{
    public static readonly List<GameCharacter> All = new List<GameCharacter>();

    [SerializeField] private string displayName = "Персонаж";
    [SerializeField] private Profession profession = Profession.None;

    [Header("Профиль юнита: все его цифры")]
    [SerializeField] private UnitProfile profile;

    private UnitProfile runtimeDefault;

    public string DisplayName => displayName;
    public Profession Profession => profession;
    public string ProfileName => Profile != null ? Profile.displayName : "";

    // Никогда не null: если ассет не назначен — берём дефолты по ТЗ.
    public UnitProfile Profile
    {
        get
        {
            if (profile != null) return profile;
            if (runtimeDefault == null) runtimeDefault = ScriptableObject.CreateInstance<UnitProfile>();
            return runtimeDefault;
        }
    }

    public CharacterMotor Motor { get; private set; }
    public CharacterStats Stats { get; private set; }
    public CharacterBrain Brain { get; private set; }
    public CharacterNeeds Needs { get; private set; }
    public Color AccentColor { get; private set; } = Color.white;

    private void Awake()
    {
        Motor = GetComponent<CharacterMotor>();
        Stats = GetComponent<CharacterStats>();
        Brain = GetComponent<CharacterBrain>();
        Needs = GetComponent<CharacterNeeds>();

        if (profile == null)
            Debug.LogWarning($"{name}: не назначен Unit Profile — работаю на дефолтах по ТЗ.", this);

        MeshRenderer renderer = GetComponentInChildren<MeshRenderer>();
        if (renderer != null && renderer.sharedMaterial != null)
            AccentColor = renderer.sharedMaterial.color;
    }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    // Пригодится для случайного появления юнитов позже.
    public void SetProfile(UnitProfile p) { profile = p; }

    public void SetProfession(Profession p)
    {
        if (profession == p) return;
        profession = p;

        if (p != Profession.Cook && Brain != null &&
            (Brain.State == CharacterState.Cooking || Brain.State == CharacterState.GoingToCook))
            Brain.StopAll();
    }
}