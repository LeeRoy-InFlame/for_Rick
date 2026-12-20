using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

// Сейв хранит НАМЕРЕНИЕ + КОНТРАКТ МЕСТА, а не лямбды.
// Порядок восстановления важен: сначала персонал кухни и палатки, потом едоки и огород.
// Середина жеста с чашкой не восстанавливается покадрово — цикл откатывается к своему началу.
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
        if (ct != null)
        {
            d.foodStock = ct.FoodStock;
            d.cupFull = ct.Cup != null && ct.Cup.IsFull;
        }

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
                job = (int)KindOf(c.Brain.State),
                seat = -1,
                lastWorkTarget = c.Brain.LastWorkPoint != null ? c.Brain.LastWorkPoint.name : ""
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
                    u.target = c.Brain.CurrentCanteen != null ? c.Brain.CurrentCanteen.name
                             : (ct != null ? ct.name : "");
                    if (ct != null) u.seat = ct.GetSeatIndex(c);
                    u.arrived = c.Brain.State == CharacterState.Eating ||
                                c.Brain.State == CharacterState.TakingCup ||
                                c.Brain.State == CharacterState.Drinking ||
                                c.Brain.State == CharacterState.ReturningCup;
                    break;

                case JobKind.Cook:
                    u.target = c.Brain.CurrentCanteen != null ? c.Brain.CurrentCanteen.name
                             : (ct != null ? ct.name : "");
                    u.arrived = c.Brain.State == CharacterState.Cooking;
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
                    u.gardenTask = (int)c.Brain.CurrentGardenTask;
                    u.arrived = c.Brain.State == CharacterState.GardenWorking;
                    if (c.Brain.Garden != null) u.gardenProgress = c.Brain.Garden.Progress;
                    break;

                case JobKind.Doctor:
                    u.target = GameRefs.MedTent != null ? GameRefs.MedTent.name : "";
                    u.arrived = c.Brain.State == CharacterState.Doctoring;
                    break;

                case JobKind.Treat:
                    u.target = GameRefs.MedTent != null ? GameRefs.MedTent.name : "";
                    u.arrived = true;
                    break;

                case JobKind.Help:
                    u.target = GameRefs.MedTent != null ? GameRefs.MedTent.name : "";
                    if (c.Brain.HelpVictim != null) u.victim = c.Brain.HelpVictim.DisplayName;
                    u.arrived = c.Brain.State == CharacterState.Carrying;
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
            // --- 0. Мир ---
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

            // --- 1. Полный сброс: освобождаем все брони ---
            foreach (GameCharacter c in GameCharacter.All)
                if (c != null && c.Brain != null) c.Brain.PrepareForLoad();

            // --- 2. Паспорт, цифры, позиция ---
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

                if (!string.IsNullOrEmpty(u.lastWorkTarget))
                    c.Brain.LastWorkPoint = FindWork(u.lastWorkTarget);

                if (u.unconscious) c.Brain.RestoreUnconscious();
            }

            // --- 3. Чашка: из рук домой, полнота из сейва ---
            RestoreCup(ct, d.cupFull);

            // --- 4. Персонал: повар и врач. Без них еда и лечение не откроются ---
            foreach (UnitSave u in d.units)
            {
                GameCharacter c = Find(u.name);
                if (c == null || u.unconscious) continue;

                switch ((JobKind)u.job)
                {
                    case JobKind.Cook:
                        Canteen cookTo = FindCanteen(u.target);
                        if (cookTo == null) break;
                        if (u.arrived)
                        {
                            if (cookTo.TryReserveCook(c) >= 0)
                            {
                                cookTo.MarkCookArrived(c);
                                c.Brain.RestoreCook(cookTo);
                            }
                        }
                        else c.Brain.AssignCook(cookTo, CommandSource.Auto);
                        break;

                    case JobKind.Doctor:
                        MedTent docTo = FindTent(u.target);
                        if (docTo == null) break;
                        if (u.arrived)
                        {
                            if (docTo.TryReserveDoctor(c) >= 0)
                            {
                                docTo.MarkDoctorArrived(c);
                                c.Brain.RestoreDoctor(docTo);
                            }
                        }
                        else c.Brain.AssignDoctor(docTo, CommandSource.Auto);
                        break;
                }
            }

            // --- 5. Работа и сдача ---
            foreach (UnitSave u in d.units)
            {
                GameCharacter c = Find(u.name);
                if (c == null || u.unconscious) continue;

                switch ((JobKind)u.job)
                {
                    case JobKind.Work:
                        if (string.IsNullOrEmpty(u.target)) break;
                        WorkPoint w = FindWork(u.target);
                        if (w != null && w.TryReserveAt(u.slot, c) >= 0)
                        {
                            if (u.arrived) w.MarkArrived(c);
                            c.Brain.RestoreWork(w, u.arrived);
                        }
                        break;

                    case JobKind.Haul:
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
                        break;
                }
            }

            // --- 6. Сон и лечение ---
            foreach (UnitSave u in d.units)
            {
                GameCharacter c = Find(u.name);
                if (c == null) continue;

                switch ((JobKind)u.job)
                {
                    case JobKind.Sleep:
                        if (u.unconscious || shelter == null) break;
                        if (u.arrived)
                        {
                            if (shelter.TryReserveAt(u.slot, c) >= 0)
                            {
                                shelter.MarkArrived(c);
                                c.Brain.RestoreSleep(shelter);
                            }
                        }
                        else c.Brain.AssignSleep(shelter, CommandSource.Auto);
                        break;

                    case JobKind.Treat:
                        if (tent != null && tent.TryReservePatient(c) >= 0)
                        {
                            tent.MarkPatientArrived(c);
                            c.Brain.BeginTreatmentAfterDelivery(tent);
                        }
                        break;
                }
            }

            // --- 7. Еда: строго по местам в очереди, повар уже на посту ---
            RestoreEaters(d, ct);

            // --- 8. Огород: задание и прогресс как были ---
            foreach (UnitSave u in d.units)
            {
                if ((JobKind)u.job != JobKind.Garden || u.unconscious) continue;
                GameCharacter c = Find(u.name);
                if (c == null) continue;

                GardenPlot plot = FindGarden(u.target);
                if (plot == null) continue;

                c.Brain.RestoreGarden(plot, (GardenTask)u.gardenTask, u.gardenProgress, u.arrived);
            }

            // --- 9. Спасение: пострадавший уже лежит, койки розданы ---
            foreach (UnitSave u in d.units)
            {
                if ((JobKind)u.job != JobKind.Help || u.unconscious) continue;
                GameCharacter c = Find(u.name);
                if (c == null) continue;

                GameCharacter victim = Find(u.victim);
                MedTent to = FindTent(u.target);
                if (victim == null || to == null) continue;

                c.Brain.AssignHelp(victim, to, CommandSource.Auto);
            }

            // --- 10. Простое перемещение ---
            foreach (UnitSave u in d.units)
            {
                if ((JobKind)u.job != JobKind.Move || u.unconscious) continue;
                GameCharacter c = Find(u.name);
                if (c == null) continue;
                c.Brain.AssignMove(u.moveTarget, CommandSource.Auto);
            }
        }
        finally { GameToast.suppressed = false; }

        GameToast.Show($"Загружено · день {Mathf.FloorToInt(d.totalHours / 24f) + 1}", NotificationType.Success);
    }

    // Чашка всегда возвращается на прилавок. Полнота — из сейва.
    // Кто её нёс — не важно: цикл сам решит, наливать или подавать.
    private static void RestoreCup(Canteen ct, bool full)
    {
        foreach (GameCharacter c in GameCharacter.All)
            if (c != null && c.Brain != null && c.Brain.Hands != null)
                c.Brain.Hands.DropCup();

        if (ct == null || ct.Cup == null) return;
        ct.Cup.ReturnHome();
        ct.Cup.SetFull(full);
    }

    // Очередь восстанавливаем в том же порядке: TryReserve добавляет в конец,
    // поэтому сортировка по сохранённому месту возвращает исходную очерёдность.
    private void RestoreEaters(SaveData d, Canteen ct)
    {
        if (ct == null) return;

        List<UnitSave> eaters = new List<UnitSave>();
        foreach (UnitSave u in d.units)
            if ((JobKind)u.job == JobKind.Eat && !u.unconscious) eaters.Add(u);

        eaters.Sort((a, b) =>
        {
            int sa = a.seat < 0 ? int.MaxValue : a.seat;
            int sb = b.seat < 0 ? int.MaxValue : b.seat;
            return sa.CompareTo(sb);
        });

        foreach (UnitSave u in eaters)
        {
            GameCharacter c = Find(u.name);
            if (c == null) continue;
            Canteen target = FindCanteen(u.target);
            c.Brain.AssignEat(target != null ? target : ct, CommandSource.Auto);
        }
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