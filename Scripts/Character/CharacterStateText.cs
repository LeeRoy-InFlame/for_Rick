using System.Collections.Generic;

// Тексты карточки. UI больше не знает про состояния — он спрашивает таблицу.
public static class CharacterStateText
{
    private static readonly Dictionary<CharacterState, string> Actions = new Dictionary<CharacterState, string>
    {
        { CharacterState.Moving,           "Идёт" },
        { CharacterState.GoingToWork,      "Идёт работать" },
        { CharacterState.Working,          "Работает" },
        { CharacterState.GoingToSleep,     "Идёт в убежище" },
        { CharacterState.Sleeping,         "Спит" },
        { CharacterState.GoingToEat,       "Идёт в столовую" },
        { CharacterState.WaitingFood,      "Ждёт в очереди" },
        { CharacterState.Eating,           "Ест" },
        { CharacterState.GoingToGarden,    "Идёт в огород" },
        { CharacterState.Hauling,          "Несёт еду в столовую" },
        { CharacterState.ReturningToWork,  "Возвращается к работе" },
        { CharacterState.GoingToHelp,      "Идёт на помощь" },
        { CharacterState.Carrying,         "Несёт пострадавшего" },
        { CharacterState.AwaitingHelp,     "Без сознания · ждёт" },
        { CharacterState.BeingCarried,     "На плечах спасателя" },
        { CharacterState.GoingToCook,      "Идёт на кухню" },
        { CharacterState.Cooking,          "Готовит" },
        { CharacterState.GoingToDoctor,    "Идёт в палатку" },
        { CharacterState.Doctoring,        "Лечит" },
        { CharacterState.Treating,         "Лечится в палатке" },
    };

    private static readonly Dictionary<CharacterState, string> Hints = new Dictionary<CharacterState, string>
    {
        { CharacterState.GoingToWork,      "Идёт на рабочую точку" },
        { CharacterState.Working,          "Работает на точке" },
        { CharacterState.GoingToSleep,     "Идёт в убежище" },
        { CharacterState.Sleeping,         "Спит · силы восстанавливаются" },
        { CharacterState.GoingToEat,       "Идёт в столовую" },
        { CharacterState.WaitingFood,      "Ждёт своей очереди поесть" },
        { CharacterState.Eating,           "Ест · сытость растёт" },
        { CharacterState.GoingToGarden,    "Идёт к грядке" },
        { CharacterState.GardenWorking,    "Работает в огороде" },
        { CharacterState.Hauling,          "Несёт еду в столовую" },
        { CharacterState.ReturningToWork,  "Возвращается на рабочее место" },
        { CharacterState.GoingToHelp,      "Идёт к пострадавшему" },
        { CharacterState.Carrying,         "Несёт · расход как при работе" },
        { CharacterState.AwaitingHelp,     "Ждёт помощи" },
        { CharacterState.BeingCarried,     "Его несут в убежище" },
        { CharacterState.GoingToCook,      "Идёт к котлу" },
        { CharacterState.Cooking,          "Готовит · кормится из запаса" },
        { CharacterState.GoingToDoctor,    "Идёт к палатке" },
        { CharacterState.Doctoring,        "Дежурит у палатки · лечит пациентов" },
        { CharacterState.Treating,         "Восстанавливается до 100% · ест из запаса" },
    };

    private static readonly Dictionary<GardenTask, string> GardenActions = new Dictionary<GardenTask, string>
    {
        { GardenTask.Sow,     "Сеет" },
        { GardenTask.Water,   "Поливает" },
        { GardenTask.Harvest, "Собирает урожай" },
    };

    // null = состояния нет в таблице, UI покажет свой запасной текст.
    public static string Action(CharacterState state, GardenTask task)
    {
        if (state == CharacterState.GardenWorking)
            return GardenActions.TryGetValue(task, out string g) ? g : "Работает в огороде";
        return Actions.TryGetValue(state, out string a) ? a : null;
    }

    public static string Hint(CharacterState state)
        => Hints.TryGetValue(state, out string h) ? h : null;
}