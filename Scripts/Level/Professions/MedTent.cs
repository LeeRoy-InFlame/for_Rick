using System;
using UnityEngine;

// Медицинская палатка на нижнем уровне. Врач сидит у палатки и сам таскает упавших.
// Лечение начисляется здесь, а не в юните — скорость зависит от наличия врача.
public class MedTent : MonoBehaviour
{
    [Header("Места")]
    [SerializeField] private Transform[] cots;
    [SerializeField] private Transform doctorSpot;
    [Tooltip("Куда подходит несущий, прежде чем положить тело.")]
    [SerializeField] private Transform approachPoint;

    [Header("Правила")]
    [Tooltip("Без врача лечение идёт медленнее.")]
    [SerializeField] private bool requireDoctor = true;
    [Tooltip("Доля скорости лечения без врача. 0 — полный стоп.")]
    [Range(0f, 1f)][SerializeField] private float unattendedRecoveryMul = 0.25f;
    [SerializeField] private bool autoStaff = true;
    [SerializeField] private bool autoRescue = true;
    [SerializeField] private float scanInterval = 0.5f;
    [SerializeField] private float patientYawOffset = 180f;

    [SerializeField] private GameClock clock;

    public event Action Changed;

    public int Capacity => patients != null ? patients.Capacity : 0;
    public int OccupiedCount => patients != null ? patients.OccupiedCount : 0;
    public int ReservedCount => patients != null ? patients.ReservedCount : 0;
    public int FreeCount => patients != null ? patients.FreeCount : 0;
    public bool HasFreeCot => FreeCount > 0;
    public bool HasDoctor => doctorSlot != null && doctorSlot.OccupiedCount > 0;
    public Vector3 DoctorPosition => doctorSpot != null ? doctorSpot.position : transform.position;
    public float RecoveryScale => !requireDoctor || HasDoctor ? 1f : unattendedRecoveryMul;

    private SlotSet patients;
    private SlotSet doctorSlot;
    private float[] cotYaw;
    private float scanTimer;

    private void Awake()
    {
        if (clock == null) clock = GameRefs.Clock;

        int n = cots != null ? cots.Length : 0;
        patients = new SlotSet(n);
        cotYaw = new float[n];

        for (int i = 0; i < n; i++)
        {
            Transform t = cots[i];
            if (t == null) continue;
            float top = t.position.y + t.localScale.y * 0.5f;
            patients.SetSlot(i, new Vector3(t.position.x, top, t.position.z), t.GetComponent<Renderer>());
            cotYaw[i] = t.eulerAngles.y + patientYawOffset;
        }

        doctorSlot = new SlotSet(doctorSpot != null ? 1 : 0);
        if (doctorSpot != null)
            doctorSlot.SetSlot(0, doctorSpot.position, doctorSpot.GetComponent<Renderer>());

        patients.Changed += RaiseChanged;
        doctorSlot.Changed += RaiseChanged;

        if (n == 0) Debug.LogWarning($"{name}: не назначены койки (Cots).", this);
        if (doctorSpot == null) Debug.LogWarning($"{name}: не назначен Doctor Spot.", this);
    }

    private void OnDestroy()
    {
        if (patients != null) patients.Changed -= RaiseChanged;
        if (doctorSlot != null) doctorSlot.Changed -= RaiseChanged;
    }

    private void RaiseChanged() => Changed?.Invoke();

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (patients != null) patients.TickVisuals(dt, 0.45f);
        if (doctorSlot != null) doctorSlot.TickVisuals(dt, 0.45f);

        float dh = clock != null ? clock.DeltaHours : 0f;
        if (dh > 0f) HealPatients(dh);

        scanTimer -= dt;
        if (scanTimer > 0f) return;
        scanTimer = Mathf.Max(0.1f, scanInterval);

        if (!TryRescue()) TryStaff();
    }

    private void HealPatients(float dh)
    {
        float scale = RecoveryScale;
        if (scale <= 0f) return;

        for (int i = 0; i < patients.Capacity; i++)
        {
            GameCharacter c = patients.OwnerAt(i);
            if (c == null || !patients.ArrivedAt(i) || c.Stats == null || c.Profile == null) continue;
            c.Stats.AddStamina(c.Profile.treatRecovery * scale * dh);
        }
    }

    // Врач сам замечает упавшего и идёт за ним. Приоритетнее, чем сидеть у палатки.
    private bool TryRescue()
    {
        if (!autoRescue || !HasFreeCot) return false;

        GameCharacter victim = null;
        for (int i = 0; i < GameCharacter.All.Count; i++)
        {
            GameCharacter c = GameCharacter.All[i];
            if (c == null || c.Stats == null || c.Brain == null) continue;
            if (c.Stats.IsUnconscious && c.Brain.State == CharacterState.Unconscious) { victim = c; break; }
        }
        if (victim == null) return false;

        GameCharacter doc = FindDoctor(true) ?? FindDoctor(false);
        if (doc == null) return false;

        doc.Brain.AssignHelp(victim, this, CommandSource.Auto);
        return doc.Brain.State == CharacterState.GoingToHelp;
    }

    private GameCharacter FindDoctor(bool atTent)
    {
        for (int i = 0; i < GameCharacter.All.Count; i++)
        {
            GameCharacter c = GameCharacter.All[i];
            if (c == null || c.Profession != Profession.Doctor) continue;
            if (c.Stats == null || c.Brain == null || c.Stats.IsUnconscious) continue;
            if (c.Brain.IsBusyWithOthers) continue;

            if (atTent) { if (c.Brain.State != CharacterState.Doctoring) continue; }
            else { if (c.Brain.State != CharacterState.Idle) continue; }

            return c;
        }
        return null;
    }

    private void TryStaff()
    {
        if (!autoStaff || doctorSlot == null || doctorSlot.Capacity == 0) return;
        if (doctorSlot.OccupiedCount > 0 || doctorSlot.ReservedCount > 0) return;

        GameCharacter doc = FindDoctor(false);
        if (doc != null) doc.Brain.AssignDoctor(this, CommandSource.Auto);
    }

    // ---------- КОЙКИ ----------

    public bool CanAcceptPatient(GameCharacter c) => patients != null && patients.CanAssign(c);
    public int TryReservePatient(GameCharacter c) => patients != null ? patients.TryReserve(c) : -1;
    public void ReleasePatient(GameCharacter c) { if (patients != null) patients.Release(c); }
    public void MarkPatientArrived(GameCharacter c) { if (patients != null) patients.MarkArrived(c); }

    public Vector3 GetPatientPositionFor(GameCharacter c)
        => patients != null ? patients.PositionFor(c, transform.position) : transform.position;

    public float GetPatientYawFor(GameCharacter c)
    {
        int i = patients != null ? patients.Index(c) : -1;
        return i >= 0 ? cotYaw[i] : 0f;
    }

    public Vector3 GetStandPointFor(GameCharacter c)
        => approachPoint != null ? approachPoint.position : transform.position;

    // ---------- МЕСТО ВРАЧА ----------

    public bool CanDoctor(GameCharacter c)
        => c != null && c.Profession == Profession.Doctor && doctorSlot != null && doctorSlot.CanAssign(c);

    public int TryReserveDoctor(GameCharacter c) => doctorSlot != null ? doctorSlot.TryReserve(c) : -1;
    public void ReleaseDoctor(GameCharacter c) { if (doctorSlot != null) doctorSlot.Release(c); }
    public void MarkDoctorArrived(GameCharacter c) { if (doctorSlot != null) doctorSlot.MarkArrived(c); }
}