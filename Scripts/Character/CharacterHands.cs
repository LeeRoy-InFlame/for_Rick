using UnityEngine;

// Кости рук и то, что в них лежит. Пропы цепляются сюда, а не в анимацию.
public class CharacterHands : MonoBehaviour
{
    [Tooltip("Кость левой ладони из скелета модели.")]
    [SerializeField] private Transform leftHand;
    [Tooltip("Кость правой ладони — для половника.")]
    [SerializeField] private Transform rightHand;

    [Header("Отладка (смотреть в Play)")]
    [SerializeField] private string dbgHeldCup = "";

    public Transform LeftHand => leftHand;
    public Transform RightHand => rightHand;
    public CupProp HeldCup { get; private set; }

    private GameCharacter character;

    private void Awake()
    {
        character = GetComponent<GameCharacter>();
        if (character == null) character = GetComponentInParent<GameCharacter>();
    }

    private void Update()
    {
        dbgHeldCup = HeldCup != null ? HeldCup.name : "—";
        if (HeldCup == null) return;

        if (character != null && character.Stats != null && character.Stats.IsUnconscious)
        { DropCup(); return; }

        if (character != null && character.Brain != null && character.Brain.State == CharacterState.Idle)
        { DropCup(); return; }

        if (HeldCup.Holder != leftHand) HeldCup = null;
    }

    public bool Hold(CupProp cup)
    {
        if (cup == null) { Debug.LogWarning($"{name}: Hold(null) — чашка не назначена.", this); return false; }
        if (leftHand == null) { Debug.LogWarning($"{name}: не назначен Left Hand.", this); return false; }

        cup.AttachTo(leftHand);
        HeldCup = cup;
        return true;
    }

    public void DropCup()
    {
        if (HeldCup != null) HeldCup.ReturnHome();
        HeldCup = null;
    }
}