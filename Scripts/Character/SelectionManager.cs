using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

// Выбор персонажа, приказы тапом по миру и режим назначения помощи.
public class SelectionManager : MonoBehaviour
{
    [SerializeField] private Camera cam;
    [SerializeField] private LayerMask characterMask;
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private Transform selectionRing;
    [SerializeField] private Transform moveMarker;
    [SerializeField] private TMP_Text selectionLabel;
    [SerializeField] private Shelter shelter;
    [SerializeField] private MedTent medTent;

    public GameCharacter Selected { get; private set; }
    public event Action<GameCharacter> SelectionChanged;
    public bool IsHelpMode { get; private set; }

    private GameCharacter helpHelper;
    private readonly List<GameCharacter> highlighted = new List<GameCharacter>();
    private GameCharacter[] allCharacters = new GameCharacter[0];
    private float refreshTimer;

    private Vector3 ringBaseScale;
    private Vector3 markerBaseScale;
    private float markerTimer;
    private const float MarkerDuration = 0.45f;
    private MeshRenderer ringRenderer;

    private void Awake()
    {
        if (cam == null) cam = Camera.main;
        if (shelter == null) shelter = GameRefs.Shelter;
        if (medTent == null) medTent = GameRefs.MedTent;

        if (selectionRing != null)
        {
            ringBaseScale = selectionRing.localScale;
            ringRenderer = selectionRing.GetComponent<MeshRenderer>();
            selectionRing.gameObject.SetActive(false);
        }
        if (moveMarker != null)
        {
            markerBaseScale = moveMarker.localScale;
            moveMarker.gameObject.SetActive(false);
        }
        RefreshCharacters();
    }

    private void Update()
    {
        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f) { RefreshCharacters(); refreshTimer = 0.5f; }

        HandleTap();
        UpdateRing();
        UpdateMarker();
        UpdateHint();
        UpdateHelpHighlights();
    }

    private void RefreshCharacters()
    {
        allCharacters = FindObjectsByType<GameCharacter>(FindObjectsSortMode.None);
    }

    private void HandleTap()
    {
        Pointer pointer = Pointer.current;
        if (pointer == null || !pointer.press.wasPressedThisFrame) return;
        if (cam == null || IsPointerOverUI()) return;

        Ray ray = cam.ScreenPointToRay(pointer.position.ReadValue());
        int mask = characterMask.value | groundMask.value;
        if (!Physics.Raycast(ray, out RaycastHit hit, 1000f, mask))
        {
            if (IsHelpMode) CancelHelpMode("Помощь отменена");
            return;
        }

        GameCharacter character = hit.collider.GetComponentInParent<GameCharacter>();

        // Режим помощи: следующий тап выбирает пострадавшего, а не персонажа.
        if (IsHelpMode)
        {
            if (IsValidVictim(character))
            {
                helpHelper.Brain.AssignHelp(character, medTent);
                CancelHelpMode(null);
            }
            else CancelHelpMode("Помощь отменена");
            return;
        }

        if (character != null) { Select(character); return; }
        if (Selected == null) return;
        if (Selected.Stats != null && Selected.Stats.IsUnconscious) return;

        GardenPlot gp = hit.collider.GetComponentInParent<GardenPlot>();
        if (gp != null) { Selected.Brain.AssignGarden(gp); ShowMarker(hit.point); return; }

        MedTent mt = hit.collider.GetComponentInParent<MedTent>();
        if (mt != null)
        {
            if (Selected.Profession == Profession.Doctor && mt.CanDoctor(Selected))
                Selected.Brain.AssignDoctor(mt, CommandSource.Auto);
            else GameToast.Show("Палатка: нужен врач");
            ShowMarker(hit.point);
            return;
        }

        Canteen ct = hit.collider.GetComponentInParent<Canteen>();
        if (ct != null)
        {
            if (Selected.Brain != null && Selected.Brain.CarriedFood > 0.05f) Selected.Brain.AssignHaul(ct, CommandSource.Auto);
            else if (Selected.Profession == Profession.Cook && ct.CanCook(Selected)) Selected.Brain.AssignCook(ct);
            else Selected.Brain.AssignEat(ct);
            ShowMarker(hit.point);
            return;
        }
        Shelter sh = hit.collider.GetComponentInParent<Shelter>();
        if (sh != null) { Selected.Brain.AssignSleep(sh); ShowMarker(hit.point); return; }

        WorkPoint wp = hit.collider.GetComponentInParent<WorkPoint>();
        if (wp != null) { Selected.Brain.AssignWork(wp); ShowMarker(hit.point); return; }

        Selected.Brain.AssignMove(hit.point);
        ShowMarker(hit.point);
    }

    private bool IsValidVictim(GameCharacter c)
    {
        return c != null && helpHelper != null && c != helpHelper &&
               c.Stats != null && c.Stats.IsUnconscious && c.Brain != null &&
               c.Brain.State != CharacterState.AwaitingHelp &&
               c.Brain.State != CharacterState.BeingCarried;
    }

    public bool HasHelpTargets()
    {
        foreach (GameCharacter c in allCharacters)
        {
            if (c == null || c == Selected || c.Stats == null || c.Brain == null) continue;
            if (c.Stats.IsUnconscious &&
                c.Brain.State != CharacterState.AwaitingHelp &&
                c.Brain.State != CharacterState.BeingCarried) return true;
        }
        return false;
    }

    public void BeginHelpMode()
    {
        if (IsHelpMode) { CancelHelpMode("Помощь отменена"); return; }
        if (Selected == null || Selected.Stats.IsUnconscious) return;
        if (!HasHelpTargets()) { GameToast.Show("Нет пострадавших"); return; }
        if (medTent == null || !medTent.HasFreeCot) { GameToast.Show("В палатке нет свободных коек"); return; }

        helpHelper = Selected;
        IsHelpMode = true;
        GameToast.Show("Тапни по лежащему персонажу");
    }

    public void CancelHelpMode(string message)
    {
        if (!IsHelpMode) return;
        IsHelpMode = false;
        helpHelper = null;
        RestoreHighlights();
        if (!string.IsNullOrEmpty(message)) GameToast.Show(message);
    }

    public void Select(GameCharacter character)
    {
        if (character == null || character == Selected) return;
        CancelHelpMode(null);
        Selected = character;
        GameAudio.PlayClick();

        if (ringRenderer != null)
            ringRenderer.material.color = character.AccentColor;

        SelectionChanged?.Invoke(Selected);
    }

    public void Deselect()
    {
        CancelHelpMode(null);
        if (Selected == null) return;
        Selected = null;
        SelectionChanged?.Invoke(null);
    }

    private void UpdateHelpHighlights()
    {
        if (!IsHelpMode) return;
        float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
        foreach (GameCharacter c in allCharacters)
        {
            if (!IsValidVictim(c)) continue;
            MeshRenderer r = c.GetComponentInChildren<MeshRenderer>();
            if (r == null) continue;
            if (!highlighted.Contains(c)) highlighted.Add(c);
            r.material.color = Color.Lerp(c.AccentColor, new Color(1f, 0.2f, 0.2f), pulse);
        }
    }

    private void RestoreHighlights()
    {
        foreach (GameCharacter c in highlighted)
        {
            if (c == null) continue;
            MeshRenderer r = c.GetComponentInChildren<MeshRenderer>();
            if (r != null) r.material.color = c.AccentColor;
        }
        highlighted.Clear();
    }

    private bool IsPointerOverUI()
    {
        if (EventSystem.current == null) return false;
        Touchscreen ts = Touchscreen.current;
        if (ts != null && ts.primaryTouch.press.isPressed)
            return EventSystem.current.IsPointerOverGameObject(ts.primaryTouch.touchId.ReadValue());
        return EventSystem.current.IsPointerOverGameObject();
    }

    private void UpdateRing()
    {
        if (selectionRing == null) return;
        if (Selected == null || Selected.Motor.IsClimbing) { selectionRing.gameObject.SetActive(false); return; }

        selectionRing.gameObject.SetActive(true);
        Vector3 p = Selected.transform.position;
        float groundY = p.y - 1f;
        selectionRing.position = new Vector3(p.x, groundY + 0.04f, p.z);

        float pulse = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 5f);
        selectionRing.localScale = ringBaseScale * pulse;
    }

    private void ShowMarker(Vector3 point)
    {
        if (moveMarker == null) return;
        moveMarker.position = point + Vector3.up * 0.04f;
        moveMarker.localScale = markerBaseScale;
        moveMarker.gameObject.SetActive(true);
        markerTimer = MarkerDuration;
    }

    private void UpdateMarker()
    {
        if (moveMarker == null || !moveMarker.gameObject.activeSelf) return;
        markerTimer -= Time.unscaledDeltaTime;
        if (markerTimer <= 0f) { moveMarker.gameObject.SetActive(false); return; }
        moveMarker.localScale = markerBaseScale * (markerTimer / MarkerDuration);
    }

    private void UpdateHint()
    {
        if (selectionLabel == null) return;
        bool nobody = Selected == null;
        selectionLabel.gameObject.SetActive(nobody);
        if (nobody) selectionLabel.text = "Тапни по персонажу, потом по крыше";
    }
}