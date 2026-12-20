using System;
using System.Collections.Generic;
using UnityEngine;

// Кости рук и список хватов.
//
// ХВАТ = сокет (пустышка-дочка кости) + его локальное положение для конкретной анимации.
// Один и тот же сокет может иметь сколько угодно хватов: в каждой анимации он сидит по-своему.
// Предмет садится в сокет в ноль, поэтому все цифры живут ЗДЕСЬ, а не на предмете.
//
// Как настраивать:
//   1. Play, дождаться нужной анимации, Pause.
//   2. Выделить пустышку-сокет, подвинуть и повернуть — предмет поедет за ней.
//   3. Скопировать Position и Rotation из её Transform.
//   4. Выйти из Play, вставить в строку хвата: Local Position / Local Euler.
//
// Выбор хвата: автоматически по позе (Pose). Точно внутри жеста — Animation Event:
//   Function = Signal, String = grip_ИмяХвата.
//
// Нет строки для позы — работает старинка: кость Left Hand + Hand Local Pos/Euler предмета.
public class CharacterHands : MonoBehaviour
{
    [Tooltip("Кость левой ладони. Запасной вариант, если хват не найден.")]
    [SerializeField] private Transform leftHand;
    [Tooltip("Кость правой ладони — для половника.")]
    [SerializeField] private Transform rightHand;

    [Serializable]
    public class Grip
    {
        [Tooltip("Имя хвата. По нему работает Animation Event: grip_ИмяХвата.")]
        public string name;

        [Tooltip("В какой позе (анимации) включать этот хват автоматически.")]
        public CharacterPose pose;

        [Tooltip("Пустышка-дочка кости. Она поедет в положение ниже.")]
        public Transform socket;

        [Tooltip("Пусто — хват для любого предмета. Иначе кусок имени объекта, например Cup.")]
        public string propFilter;

        [Tooltip("Локальная позиция сокета. Копируется из Transform на паузе.")]
        public Vector3 localPosition;

        [Tooltip("Локальный поворот сокета в градусах. Копируется из Transform на паузе.")]
        public Vector3 localEuler;
    }

    [Header("Хваты: сокет + его положение для анимации")]
    [SerializeField] private Grip[] grips = DefaultGrips();

    [Header("Отладка (смотреть в Play)")]
    [SerializeField] private string dbgHeldCup = "";

    public Transform LeftHand => leftHand;
    public Transform RightHand => rightHand;
    public CupProp HeldCup { get; private set; }
    public string CurrentGrip => current != null ? current.name : "";

    private GameCharacter character;
    private CarryProp carryProp;
    private CharacterAnimationSignals signals;
    private CharacterPose lastPose = CharacterPose.None;
    private Grip current;

    // Базовые позы сокетов — чтобы возвращать их, когда хват снят.
    private readonly List<Transform> baseSockets = new List<Transform>();
    private readonly List<Vector3> basePos = new List<Vector3>();
    private readonly List<Quaternion> baseRot = new List<Quaternion>();

    private static Grip[] DefaultGrips() => new Grip[]
    {
        new Grip { name = "TakeCup", pose = CharacterPose.TakeCup },
        new Grip { name = "HoldCup", pose = CharacterPose.HoldCup },
        new Grip { name = "Drink",   pose = CharacterPose.Drink },
        new Grip { name = "PutCup",  pose = CharacterPose.PutCup },
        new Grip { name = "Ladle",   pose = CharacterPose.Ladle },
        new Grip { name = "Cook",    pose = CharacterPose.Cook },
    };

    private void Awake()
    {
        character = GetComponent<GameCharacter>();
        if (character == null) character = GetComponentInParent<GameCharacter>();

        carryProp = GetComponent<CarryProp>();
        if (carryProp == null && character != null)
            carryProp = character.GetComponentInChildren<CarryProp>(true);

        if (grips != null)
            for (int i = 0; i < grips.Length; i++)
                if (grips[i] != null) RememberBase(grips[i].socket);

        lastPose = CurrentPose();
        Apply(FindByPose(lastPose));
    }

    private void Start()
    {
        signals = GetComponentInChildren<CharacterAnimationSignals>(true);
        if (signals == null && character != null)
            signals = character.GetComponentInChildren<CharacterAnimationSignals>(true);

        if (signals != null) signals.Signaled += OnSignal;
    }

    private void OnDestroy()
    {
        if (signals != null) signals.Signaled -= OnSignal;
    }

    // ---------- БАЗОВЫЕ ПОЗЫ СОКЕТОВ ----------

    private void RememberBase(Transform s)
    {
        if (s == null || baseSockets.Contains(s)) return;
        baseSockets.Add(s);
        basePos.Add(s.localPosition);
        baseRot.Add(s.localRotation);
    }

    private void RestoreSocket()
    {
        if (current == null || current.socket == null) return;
        int i = baseSockets.IndexOf(current.socket);
        if (i < 0) return;
        current.socket.localPosition = basePos[i];
        current.socket.localRotation = baseRot[i];
    }

    // ---------- ПОИСК ХВАТА ----------

    private Grip FindByPose(CharacterPose pose)
    {
        if (grips == null) return null;

        Grip universal = null;
        string prop = HeldCup != null ? HeldCup.name : null;

        for (int i = 0; i < grips.Length; i++)
        {
            Grip g = grips[i];
            if (g == null || g.socket == null || g.pose != pose) continue;

            if (string.IsNullOrEmpty(g.propFilter))
            {
                if (universal == null) universal = g;
                continue;
            }

            if (prop != null &&
                prop.IndexOf(g.propFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                return g;   // точное попадание по предмету важнее общего
        }

        return universal;
    }

    private Grip FindByName(string n)
    {
        if (grips == null || string.IsNullOrEmpty(n)) return null;

        for (int i = 0; i < grips.Length; i++)
        {
            Grip g = grips[i];
            if (g == null || g.socket == null) continue;
            if (string.Equals(g.name, n, StringComparison.OrdinalIgnoreCase)) return g;
        }
        return null;
    }

    // ---------- ПРИМЕНЕНИЕ ----------

    private void Apply(Grip g)
    {
        if (g == null || g.socket == null) { ApplyFallback(); return; }

        Transform prev = current != null ? current.socket : null;
        bool same = current == g;

        if (prev != null && prev != g.socket) RestoreSocket();

        current = g;
        g.socket.localPosition = g.localPosition;
        g.socket.localEulerAngles = g.localEuler;

        if (HeldCup != null && (!same || HeldCup.Holder != g.socket))
            HeldCup.AttachToSocket(g.socket);
    }

    private void ApplyFallback()
    {
        RestoreSocket();
        current = null;

        if (HeldCup != null && leftHand != null && HeldCup.Holder != leftHand)
            HeldCup.AttachTo(leftHand);
    }

    public void SetGrip(string gripName) => Apply(FindByName(gripName));

    private void OnSignal(string key)
    {
        if (string.IsNullOrEmpty(key) || !key.StartsWith("grip_")) return;
        SetGrip(key.Substring(5));
    }

    // ---------- ПОЗА ----------

    private CharacterPose CurrentPose()
    {
        if (character == null) return CharacterPose.None;

        bool box = carryProp != null && carryProp.IsBoxVisible;
        CharacterPose p = CharacterPoseResolver.Resolve(character, box, true, false);

        // Несёт чашку без отдельной позы — сверху играет HoldCup.
        if (p == CharacterPose.None && HeldCup != null) p = CharacterPose.HoldCup;
        return p;
    }

    private void Update()
    {
        dbgHeldCup = HeldCup != null
            ? HeldCup.name + "   |   хват: " + (current != null ? current.name : "—")
            : "—";

        if (HeldCup != null)
        {
            if (character != null && character.Stats != null && character.Stats.IsUnconscious)
                DropCup();
            else if (character != null && character.Brain != null &&
                     character.Brain.State == CharacterState.Idle)
                DropCup();
            else if (!HeldCup.IsHeld)
                HeldCup = null;
        }

        CharacterPose pose = CurrentPose();
        if (pose != lastPose)
        {
            lastPose = pose;
            Apply(FindByPose(pose));
        }
    }

    // ---------- ПРЕДМЕТ В РУКЕ ----------

    public bool Hold(CupProp cup)
    {
        if (cup == null)
        {
            Debug.LogWarning($"{name}: Hold(null) — чашка не назначена.", this);
            return false;
        }

        HeldCup = cup;   // ставим до выбора хвата, чтобы фильтр по предмету сработал

        Grip g = FindByPose(CurrentPose());
        if (g == null) g = current;

        if (g != null && g.socket != null) { Apply(g); return true; }

        if (leftHand == null)
        {
            Debug.LogWarning($"{name}: не назначен Left Hand и нет сокета для хвата.", this);
            HeldCup = null;
            return false;
        }

        ApplyFallback();
        return true;
    }

    public void DropCup()
    {
        if (HeldCup != null) HeldCup.ReturnHome();
        HeldCup = null;
    }
}