using UnityEngine;

// ВРЕМЕННАЯ диагностика приказа: состояние, ожидающие обработчики, чашка, время клипов.
public class OrderProbe : MonoBehaviour
{
    [SerializeField] private GameCharacter target;

    [Header("Смотреть в Play")]
    [SerializeField] private string dbgState = "";
    [SerializeField] private string dbgWaiting = "";
    [SerializeField] private string dbgCup = "";
    [SerializeField] private float dbgLadleTime;
    [SerializeField] private float dbgPutTime;
    [SerializeField] private string dbgPrimaryPose = "";

    private CharacterBrain brain;
    private CharacterAnimation anim;
    private CharacterHands hands;

    private void Awake()
    {
        if (target == null) target = GetComponent<GameCharacter>();
        if (target == null) target = GetComponentInParent<GameCharacter>();
        if (target == null) return;

        brain = target.Brain;
        anim = target.GetComponentInChildren<CharacterAnimation>(true);
        hands = target.GetComponentInChildren<CharacterHands>(true);
    }

    private void Update()
    {
        if (brain == null) return;

        dbgState = brain.State.ToString();
        dbgWaiting = brain.DebugOrder;

        if (hands != null && hands.HeldCup != null)
            dbgCup = hands.HeldCup.IsFull ? "в руке · ПОЛНАЯ" : "в руке · пустая";
        else
            dbgCup = "не в руке";

        if (anim != null)
        {
            dbgLadleTime = anim.PoseNormalizedTime(CharacterPose.Ladle);
            dbgPutTime = anim.PoseNormalizedTime(CharacterPose.PutCup);
        }
    }
}