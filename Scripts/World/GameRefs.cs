using UnityEngine;

// Единая точка доступа. Здания берём из реестра PlaceableBuilding,
// кэш инвалидируется по версии реестра — а не поиском по сцене каждый кадр.
public static class GameRefs
{
    private static GameClock clock;
    private static GameWeather weather;
    private static SurfaceWetness wetness;
    private static SelectionManager selection;
    private static GameQuitUI quit;

    private static Canteen canteen; private static int canteenVer = -1;
    private static Shelter shelter; private static int shelterVer = -1;
    private static WorkPoint workPoint; private static int workPointVer = -1;
    private static GardenPlot garden; private static int gardenVer = -1;
    private static MedTent medTent; private static int medTentVer = -1;

    // Постоянные мировые системы — обычный ленивый кэш.
    public static GameClock Clock => clock != null ? clock : (clock = Object.FindFirstObjectByType<GameClock>());
    public static GameWeather Weather => weather != null ? weather : (weather = Object.FindFirstObjectByType<GameWeather>());
    public static SurfaceWetness Wetness => wetness != null ? wetness : (wetness = Object.FindFirstObjectByType<SurfaceWetness>());
    public static SelectionManager Selection => selection != null ? selection : (selection = Object.FindFirstObjectByType<SelectionManager>());
    public static GameQuitUI Quit => quit != null ? quit : (quit = Object.FindFirstObjectByType<GameQuitUI>());

    // Здания — только через реестр.
    public static Canteen Canteen => Resolve(ref canteen, ref canteenVer);
    public static Shelter Shelter => Resolve(ref shelter, ref shelterVer);
    public static WorkPoint WorkPoint => Resolve(ref workPoint, ref workPointVer);
    public static GardenPlot Garden => Resolve(ref garden, ref gardenVer);
    public static MedTent MedTent => Resolve(ref medTent, ref medTentVer);

    private static T Resolve<T>(ref T cached, ref int ver) where T : Behaviour
    {
        int v = PlaceableBuilding.RegistryVersion;
        if (ver == v) return cached;   // кэш актуален, даже если это null
        ver = v;
        cached = null;

        for (int i = 0; i < PlaceableBuilding.All.Count; i++)
        {
            PlaceableBuilding pb = PlaceableBuilding.All[i];
            if (pb == null) continue;
            T c = pb.GetComponent<T>();
            if (c != null && c.enabled && c.gameObject.activeInHierarchy) { cached = c; break; }
        }

        // Страховка для статических зданий без паспорта (пока Shelter и Garden на сцене).
        if (cached == null)
        {
            T[] all = Object.FindObjectsByType<T>(FindObjectsSortMode.None);
            for (int i = 0; i < all.Length; i++)
                if (all[i] != null && all[i].enabled && all[i].gameObject.activeInHierarchy)
                { cached = all[i]; break; }
        }
        return cached;
    }

    public static void Clear()
    {
        clock = null; weather = null; wetness = null; selection = null; quit = null;
        canteen = null; shelter = null; workPoint = null; garden = null; medTent = null;
        canteenVer = -1; shelterVer = -1; workPointVer = -1; gardenVer = -1; medTentVer = -1;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void OnPlayStart() => Clear();
}