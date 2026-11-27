using UnityEngine;
using UnityEngine.InputSystem;

// √ор€чие клавиши ѕ -версии: Space Ч пауза, 1/F Ч скорость, Tab Ч следующий персонаж.
public class DesktopHotkeys : MonoBehaviour
{
    [SerializeField] private GameClock clock;
    [SerializeField] private SelectionManager selection;
    [SerializeField] private GameQuitUI quitUI;

    private GameCharacter[] characters = new GameCharacter[0];
    private float refreshTimer;
    private int index = -1;

    private void Awake()
    {
        if (clock == null) clock = FindFirstObjectByType<GameClock>();
        if (selection == null) selection = FindFirstObjectByType<SelectionManager>();
        if (quitUI == null) quitUI = FindFirstObjectByType<GameQuitUI>();
        Refresh();
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null || clock == null) return;

        // ѕока открыт диалог выхода Ч клавиши молчат.
        if (quitUI != null && quitUI.IsOpen) return;

        refreshTimer -= Time.unscaledDeltaTime;
        if (refreshTimer <= 0f) { Refresh(); refreshTimer = 1f; }

        if (kb.spaceKey.wasPressedThisFrame) clock.TogglePause();

        if ((kb.fKey.wasPressedThisFrame || kb.digit2Key.wasPressedThisFrame) && !clock.IsFast)
            clock.ToggleSpeed();
        if (kb.digit1Key.wasPressedThisFrame && clock.IsFast)
            clock.ToggleSpeed();

        if (kb.tabKey.wasPressedThisFrame) SelectNext();
    }

    private void Refresh()
    {
        characters = FindObjectsByType<GameCharacter>(FindObjectsSortMode.None);
    }

    private void SelectNext()
    {
        if (selection == null || characters.Length == 0) return;
        selection.CancelHelpMode(null);
        for (int i = 0; i < characters.Length; i++)
        {
            index = (index + 1) % characters.Length;
            if (characters[index] == null) continue;
            selection.Select(characters[index]);
            return;
        }
    }
}