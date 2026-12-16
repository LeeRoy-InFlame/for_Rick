using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

// Сейв хранит НАМЕРЕНИЕ + КОНТРАКТ МЕСТА, а не лямбды.
// Места восстанавливаются напрямую (без ходьбы), если юнит уже дошёл до них.
public class GameSave : MonoBehaviour
{
    [Header("Все профили юнитов — перетащи ассеты")]
    [SerializeField] private UnitProfile[] knownProfiles;

    [SerializeField] private bool hotkeys = true;
    [SerializeField] private string fileName = "save.json";

    private string FilePath => Path.Combine(Application.persistentDataPath, fileName);

    public bool HasSave => File.Exists(FilePath);

    private void Update()
    {
        if (!hotkeys) return;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb.f5Key.wasPressedThisFrame) Save();
        if (kb.f9Key.wasPressedThisFrame) Load();
    }

    // ---------------- СОХРАНЕНИЕ ----------------

    public void Save()
    {
        SaveData d = new SaveData();

        GameClock clock = GameRefs.Clock;
        if (clock != null) { d.totalHours = clock.TotalHours; d.paused = clock.IsPaused; d.fast = clock.IsFast; }

        WorkPoint wp = GameRefs.WorkPoint;
        if (wp != null) d.workProduced = wp.TotalProduced;

        Canteen ct = GameRefs.Canteen;
        if (ct != null) d.foodStock = ct.FoodStock;

        GardenPlot gp = GameRefs.Garden;
        if (gp != null) { d.gardenStage = (int)gp.Stage; d.gardenGrowth = gp.Growth01; d.gardenMoisture = gp.Moisture; }

        GameWeather weather = GameRefs.Weather;
        if (weather != null)
        {
            d.weatherState = (int)weather.State;
            d.weatherIntensity = weather.Intensity01;
            d.weatherHoursLeft = weather.RainHoursLeft;
            d.weatherRollLeft = weather.RollHoursLeft;
        }

        SurfaceWetness wet = GameRefs.Wetness;
        if (wet != null) d.wetness = wet.Wetness01;

        List<GameCharacter> units = new List<GameCharacter>(GameCharacter.All);
        units.Sort((a, b) => string.CompareOrdinal(a.DisplayName, b.DisplayName));

        foreach (GameCharacter c in units)
        {
            if (c == null || c.Brain == null) continue;

            UnitSave u = new UnitSave
            {
                name = c.DisplayName,
                profile = c.Profile != null ? c.Profile.name : "",
                profession = (int)c.Profession,
                stamina = c.Stats.Stamina,
                satiety = c.Needs != null ? c.Needs.Satiety : 100f,
                unconscious = c.Stats.IsUnconscious,
                position = c.transform.position,
                yaw = c.transform.eulerAngles.y,
                carried = c.Brain.CarriedFood,
                job = (int)KindOf(c.Brain.State)
            };

            switch ((JobKind)u.job)
            {
                case JobKind.Move:
                    u.moveTarget = c.Motor.Destination;
                    break;

                case JobKind.Work:
                    if (c.Brain.CurrentWorkPoint != null)
                    {
                        u.target = c.Brain.CurrentWorkPoint.name;
                        u.slot = c.Brain.CurrentWorkPoint.GetSlotIndex(c);
                    }
                    u.arrived = c.Brain.State == CharacterState.Working;
                    break;

                case JobKind.Sleep:
                    u.target = GameRefs.Shelter != null ? GameRefs.Shelter.name : "";
                    if (GameRefs.Shelter != null) u.slot = GameRefs.Shelter.GetBedIndex(c);
                    u.arrived = c.Brain.State == CharacterState.Sleeping;
                    break;

                case JobKind.Eat:
                case JobKind.Cook:
                    u.target = c.Brain.CurrentCanteen != null ? c.Brain.CurrentCanteen.name
                             : (ct != null ? ct.name : "");
                    u.arrived = c.Brain.State == CharacterState.Cooking || c.Brain.State == CharacterState.Eating;
                    break;

                case JobKind.Haul:
                    u.target = c.Brain.CurrentCanteen != null ? c.Brain.CurrentCanteen.name
                             : (ct != null ? ct.name : "");
                    if (c.Brain.CurrentWorkPoint != null)
                    {
                        u.workTarget = c.Brain.CurrentWorkPoint.name;
                        u.workSlot = c.Brain.CurrentWorkPoint.GetSlotIndex(c);
                    }
                    break;

                case JobKind.Garden:
                    u.target = gp != null ? gp.name : "";
                    break;

                case JobKind.Doctor:
                    u.target = GameRefs.MedTent != null ? GameRefs.MedTent.name : "";
                    u.arrived = c.Brain.State == CharacterState.Doctoring;
                    break;

                case JobKind.Treat:
                case JobKind.Help:
                    u.target = GameRefs.MedTent != null ? GameRefs.MedTent.name : "";
                    if (c.Brain.HelpVictim != null) u.victim = c.Brain.HelpVictim.DisplayName;
                    u.arrived = c.Brain.State == CharacterState.Treating;
                    break;
            }

            d.units.Add(u);
        }

        File.WriteAllText(FilePath, JsonUtility.ToJson(d, true));
        GameToast.Show($"Сохранено · день {Mathf.FloorToInt(d.totalHours / 24f) + 1}", NotificationType.Success);
    }

    private static JobKind KindOf(CharacterState s) => s switch
    {
        CharacterState.Moving => JobKind.Move,
        CharacterState.GoingToWork or CharacterState.Working or CharacterState.ReturningToWork => JobKind.Work,
        CharacterState.GoingToSleep or CharacterState.Sleeping => JobKind.Sleep,
        CharacterState.GoingToEat or CharacterState.Eating or CharacterState.WaitingFood
            or CharacterState.TakingCup or CharacterState.Drinking or CharacterState.ReturningCup => JobKind.Eat,
        CharacterState.GoingToCook or CharacterState.Cooking or CharacterState.GoingToServe
            or CharacterState.Serving or CharacterState.Ladling or CharacterState.PlacingCup => JobKind.Cook,
        CharacterState.GoingToDoctor or CharacterState.Doctoring => JobKind.Doctor,
        CharacterState.GoingToGarden or CharacterState.GardenWorking => JobKind.Garden,
        CharacterState.Hauling => JobKind.Haul,
        CharacterState.GoingToHelp or CharacterState.Carrying => JobKind.Help,
        CharacterState.Treating => JobKind.Treat,
        _ => JobKind.None
    };

    // ---------------- ЗАГРУЗКА ----------------

    public void Load()
    {
        if (!File.Exists(FilePath)) { GameToast.Show("Сохранение не найдено"); return; }

        SaveData d = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
        if (d == null || d.units == null) { GameToast.Show("Сохранение повреждено"); return; }

        GameToast.suppressed = true;
        try
        {
            GameClock clock = GameRefs.Clock;
            if (clock != null) { clock.RestoreHours(d.totalHours); clock.RestoreSpeed(d.paused, d.fast); }

            WorkPoint wp = GameRefs.WorkPoint; if (wp != null) wp.RestoreProduced(d.workProduced);
            Canteen ct = GameRefs.Canteen; if (ct != null) ct.RestoreFood(d.foodStock);
            GardenPlot gp = GameRefs.Garden; if (gp != null) gp.RestoreGarden(d.gardenStage, d.gardenGrowth, d.gardenMoisture);

            GameWeather weather = GameRefs.Weather;
            if (weather != null) weather.Restore(d.weatherState, d.weatherIntensity, d.weatherHoursLeft, d.weatherRollLeft);

            SurfaceWetness wet = GameRefs.Wetness;
            if (wet != null) wet.Restore(d.wetness);

            Shelter shelter = GameRefs.Shelter;
            MedTent tent = GameRefs.MedTent;

            // 1) Полный сброс всех юнитов — освобождаем все брони.
            foreach (GameCharacter c in GameCharacter.All)
                if (c != null && c.Brain != null) c.Brain.PrepareForLoad();

            // 2) Паспорт, цифры, позиция.
            foreach (UnitSave u in d.units)
            {
                GameCharacter c = Find(u.name);
                if (c == null) continue;

                c.SetProfile(FindProfile(u.profile));
                c.SetProfession((Profession)u.profession);
                c.Stats.RestoreValues(u.stamina, u.unconscious);
                if (c.Needs != null) c.Needs.RestoreSatiety(u.satiety);
                c.Brain.RestoreCarried(u.carried);
                c.Motor.Teleport(u.position, u.yaw);
            }

            // 3) Контракты мест: койки, кровати, работа, котёл, пост врача, сдача.
            foreach (UnitSave u in d.units)
            {
                GameCharacter c = Find(u.name);
                if (c == null) continue;

                if (u.unconscious) c.Brain.RestoreUnconscious();

                JobKind k = (JobKind)u.job;
                bool alive = !u.unconscious;

                switch (k)
                {
                    case JobKind.Sleep:
                        if (alive && shelter != null)
                        {
                            if (u.arrived)
                            {
                                if (shelter.TryReserveAt(u.slot, c) >= 0)
                                {
                                    shelter.MarkArrived(c);
                                    c.Brain.RestoreSleep(shelter);
                                }
                            }
                            else c.Brain.AssignSleep(shelter, CommandSource.Auto);
                        }
                        break;

                    case JobKind.Treat:
                        if (tent != null && tent.TryReservePatient(c) >= 0)
                        {
                            tent.MarkPatientArrived(c);
                            c.Brain.BeginTreatmentAfterDelivery(tent);
                        }
                        break;

                    case JobKind.Work:
                        if (alive && !string.IsNullOrEmpty(u.target))
                        {
                            WorkPoint w = FindWork(u.target);
                            if (w != null && w.TryReserveAt(u.slot, c) >= 0)
                            {
                                if (u.arrived) w.MarkArrived(c);
                                c.Brain.RestoreWork(w, u.arrived);
                            }
                        }
                        break;

                    case JobKind.Haul:
                        if (alive)
                        {
                            if (!string.IsNullOrEmpty(u.workTarget))
                            {
                                WorkPoint r = FindWork(u.workTarget);
                                if (r != null && r.TryReserveAt(u.workSlot, c) >= 0)
                                {
                                    r.MarkArrived(c);
                                    c.Brain.RestoreWork(r, true);
                                }
                            }
                            Canteen haulTo = FindCanteen(u.target);
                            if (haulTo != null) c.Brain.AssignHaul(haulTo, CommandSource.Auto);
                        }
                        break;

                    case JobKind.Cook:
                        if (alive)
                        {
                            Canteen cookTo = FindCanteen(u.target);
                            if (cookTo != null)
                            {
                                if (u.arrived)
                                {
                                    if (cookTo.TryReserveCook(c) >= 0)
                                    {
                                        cookTo.MarkCookArrived(c);
                                        c.Brain.RestoreCook(cookTo);
                                    }
                                }
                                else c.Brain.AssignCook(cookTo, CommandSource.Auto);
                            }
                        }
                        break;

                    case JobKind.Doctor:
                        if (alive)
                        {
                            MedTent docTo = FindTent(u.target);
                            if (docTo != null)
                            {
                                if (u.arrived)
                                {
                                    if (docTo.TryReserveDoctor(c) >= 0)
                                    {
                                        docTo.MarkDoctorArrived(c);
                                        c.Brain.RestoreDoctor(docTo);
                                    }
                                }
                                else c.Brain.AssignDoctor(docTo, CommandSource.Auto);
                            }
                        }
                        break;
                }
            }
        }
        finally { GameToast.suppressed = false; }

        GameToast.Show($"Загружено · день {Mathf.FloorToInt(d.totalHours / 24f) + 1}", NotificationType.Success);
    }

    // ---------------- ПОИСК ----------------

    private static GameCharacter Find(string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        foreach (GameCharacter c in GameCharacter.All)
            if (c != null && c.DisplayName == name) return c;
        return null;
    }

    private UnitProfile FindProfile(string assetName)
    {
        if (string.IsNullOrEmpty(assetName) || knownProfiles == null) return null;
        foreach (UnitProfile p in knownProfiles)
            if (p != null && p.name == assetName) return p;
        return null;
    }

    private static WorkPoint FindWork(string n) => Match(FindObjectsByType<WorkPoint>(FindObjectsSortMode.None), n);
    private static Canteen FindCanteen(string n) => Match(FindObjectsByType<Canteen>(FindObjectsSortMode.None), n);
    private static GardenPlot FindGarden(string n) => Match(FindObjectsByType<GardenPlot>(FindObjectsSortMode.None), n);
    private static MedTent FindTent(string n) => Match(FindObjectsByType<MedTent>(FindObjectsSortMode.None), n);

    private static T Match<T>(T[] list, string n) where T : Component
    {
        if (list == null || list.Length == 0) return null;
        if (!string.IsNullOrEmpty(n))
            foreach (T t in list) if (t != null && t.name == n) return t;
        return list[0];
    }
}