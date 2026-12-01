namespace migration.Models;

public record NuclideData(
    string Name,
    double HalfLifeYears,
    Dictionary<string, double> Rocks,
    string Reference);

public static class KdPresets
{
    // Порядок пород важен: он совпадает с порядком значений Kd в методе R(...)
    public static readonly string[] Rocks =
        { "Песок", "Суглинок", "Глина", "Известняк", "Гнейс", "Долерит" };

    private static Dictionary<string, double> R(params double[] kd) =>
        Rocks.Zip(kd).ToDictionary(p => p.First, p => p.Second);

    public static readonly Dictionary<string, NuclideData> Nuclides = new()
    {
        ["H-3"] = new("Тритий", 12.32,
            R(0, 0, 0, 0, 0, 0),
            "Консервативный (не сорбируется)"),

        ["Sr-90"] = new("Стронций-90", 28.8,
            R(0.01, 0.05, 0.2, 0.005, 0.008, 0.012),
            "Martynov et al., Radiochemistry 59, 425–433 (2017); SKB TR-83-07"),

        ["Cs-137"] = new("Цезий-137", 30.17,
            R(0.05, 0.5, 2.0, 0.1, 0.15, 0.25),
            "Martynov et al. (2017); Crawford et al., SKB TR-06-15"),

        ["U-238"] = new("Уран-238", 4.468e9,
            R(0.002, 0.01, 0.05, 0.001, 0.005, 0.008),
            "Martynov et al. (2017); IAEA TRS-472"),

        ["Pu-239"] = new("Плутоний-239", 24110,
            R(0.5, 5, 20, 1, 2, 5),
            "Martynov et al. (2017); SKB reports"),

        ["Am-241"] = new("Америций-241", 432.2,
            R(1, 10, 50, 2, 5, 10),
            "Martynov et al. (2017)"),

        ["I-129"] = new("Йод-129", 1.57e7,
            R(0.001, 0.005, 0.02, 0.0005, 0.001, 0.002),
            "IAEA TRS-472; типичные значения для кристаллических пород"),

        ["Tc-99"] = new("Технеций-99", 2.11e5,
            R(0.0001, 0.001, 0.005, 0.0001, 0.0005, 0.001),
            "Типичные низкие значения для окислительных условий")
    };
}