using UnityEngine;

public enum CharacterPose
{
    None, Carry, Work, Sleep, Down, Water, Climb,
    Cook, TakeCup, HoldCup, Ladle, PutCup, Doctor, Stir, Drink
}

public static class CharacterPoseResolver
{
    public static CharacterPose Resolve(GameCharacter c, bool boxInHands,
                                        bool workAnimInGarden, bool waterAnimWhileWalking)
    {
        if (c == null || c.Brain == null || c.Motor == null || c.Stats == null)
            return CharacterPose.None;

        if (c.Motor.IsClimbing) return CharacterPose.Climb;

        CharacterState s = c.Brain.State;

        if (s == CharacterState.Sleeping) return CharacterPose.Sleep;
        if (s == CharacterState.Treating) return CharacterPose.Down;
        if (c.Stats.IsUnconscious) return CharacterPose.Down;
        if (c.Motor.IsBodyDown) return CharacterPose.None;

        // Цикл едока с чашкой
        if (s == CharacterState.TakingCup) return CharacterPose.TakeCup;
        if (s == CharacterState.Drinking) return CharacterPose.Drink;
        if (s == CharacterState.ReturningCup) return CharacterPose.PutCup;

        // Совместимость со старыми состояниями повара
        if (s == CharacterState.Serving) return CharacterPose.TakeCup;
        if (s == CharacterState.Ladling) return CharacterPose.Ladle;
        if (s == CharacterState.PlacingCup) return CharacterPose.PutCup;
        if (s == CharacterState.Cooking) return CharacterPose.Cook;
        if (s == CharacterState.Doctoring) return CharacterPose.Doctor;

        bool waterTask = c.Brain.CurrentGardenTask == GardenTask.Water;
        if (waterTask && (s == CharacterState.GardenWorking ||
                          (waterAnimWhileWalking && s == CharacterState.GoingToGarden)))
            return CharacterPose.Water;

        bool gardenWork = workAnimInGarden && s == CharacterState.GardenWorking;
        if (s == CharacterState.Working || gardenWork) return CharacterPose.Work;

        if (boxInHands) return CharacterPose.Carry;

        return CharacterPose.None;
    }
}