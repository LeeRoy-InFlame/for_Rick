using UnityEngine;

[RequireComponent(typeof(CharacterMotor))]
[RequireComponent(typeof(CharacterStats))]
public class GameCharacter : MonoBehaviour
{
    [SerializeField] private string displayName = "Персонаж";

    public string DisplayName => displayName;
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

        MeshRenderer renderer = GetComponentInChildren<MeshRenderer>();
        if (renderer != null && renderer.sharedMaterial != null)
            AccentColor = renderer.sharedMaterial.color;
    }
}