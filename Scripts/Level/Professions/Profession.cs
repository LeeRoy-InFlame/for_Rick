public enum Profession { None, Cook, Doctor }

public static class ProfessionInfo
{
    public static string Label(Profession p) => p switch
    {
        Profession.Cook => "Повар",
        Profession.Doctor => "Врач",
        _ => "—"
    };
}