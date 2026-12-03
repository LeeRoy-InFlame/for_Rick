using UnityEngine;

// Единая точка доступа к сценным объектам. Ищем один раз на тип, а не в каждом скристе.
// Ссылка, назначенная в Inspector, всегда важнее — это только запасной путь.
public static class GameRefs
{
    private static GameClock clock;
    private static Canteen canteen;
    private static Shelter shelter;
    private static WorkPoint workPoint;
    private static GardenPlot garden;
    private static MedTent medTent;
    private static SelectionManager selection;
    private static GameQuitUI quit;

    public static GameClock Clock => clock != null ? clock : (clock = Object.FindFirstObjectByType<GameClock>());
    public static Canteen Canteen => canteen != null ? canteen : (canteen = Object.FindFirstObjectByType<Canteen>());
    public static Shelter Shelter => shelter != null ? shelter : (shelter = Object.FindFirstObjectByType<Shelter>());
    public static WorkPoint WorkPoint => workPoint != null ? workPoint : (workPoint = Object.FindFirstObjectByType<WorkPoint>());
    public static GardenPlot Garden => garden != null ? garden : (garden = Object.FindFirstObjectByType<GardenPlot>());
    public static MedTent MedTent => medTent != null ? medTent : (medTent = Object.FindFirstObjectByType<MedTent>());
    public static SelectionManager Selection => selection != null ? selection : (selection = Object.FindFirstObjectByType<SelectionManager>());
    public static GameQuitUI Quit => quit != null ? quit : (quit = Object.FindFirstObjectByType<GameQuitUI>());

    // Появилось второе здание того же типа? Назначай ссылку вручную —
    // «первое найденное» тут уже не помощник.
    public static void Clear()
    {
        clock = null; canteen = null; shelter = null; workPoint = null;
        garden = null; selection = null; quit = null; medTent = null;
    }

    // Страховка на случай отключённой перезагрузки домена между запусками Play.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void OnPlayStart() => Clear();
}