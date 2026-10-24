namespace ZiTech.Core.Text;

/// <summary>Метрическая резьба: номинальный диаметр, ряд (1 — предпочтительный), крупный шаг (null — только мелкие), мелкие шаги.</summary>
public sealed record MetricThread(double D, int Series, double? Coarse, double[] Fine)
{
    /// <summary>Все шаги: крупный первым.</summary>
    public double[] Pitches => Coarse is { } c ? [c, .. Fine] : Fine;
}

/// <summary>Резьбы: метрическая ГОСТ 8724-2002 (ISO 261), поля допусков ГОСТ 16093, прочие типы — для ручного ввода.</summary>
public static class ThreadTables
{
    private static MetricThread R(double d, int series, double? coarse, params double[] fine) => new(d, series, coarse, fine);

    /// <summary>Диаметры и шаги метрической резьбы 1…200 мм (ГОСТ 8724-2002, табл. 1; шаги в скобках стандарта не включены).</summary>
    public static IReadOnlyList<MetricThread> MetricSizes { get; } =
    [
        R(1, 1, 0.25, 0.2), R(1.1, 2, 0.25, 0.2), R(1.2, 1, 0.25, 0.2), R(1.4, 2, 0.3, 0.2), R(1.6, 1, 0.35, 0.2),
        R(1.8, 2, 0.35, 0.2), R(2, 1, 0.4, 0.25), R(2.2, 2, 0.45, 0.25), R(2.5, 1, 0.45, 0.35), R(3, 1, 0.5, 0.35),
        R(3.5, 2, 0.6, 0.35), R(4, 1, 0.7, 0.5), R(4.5, 2, 0.75, 0.5), R(5, 1, 0.8, 0.5), R(5.5, 3, null, 0.5),
        R(6, 1, 1, 0.75), R(7, 2, 1, 0.75), R(8, 1, 1.25, 1, 0.75), R(9, 3, 1.25, 1, 0.75), R(10, 1, 1.5, 1.25, 1, 0.75),
        R(11, 3, 1.5, 1, 0.75), R(12, 1, 1.75, 1.5, 1.25, 1), R(14, 2, 2, 1.5, 1.25, 1), R(15, 3, null, 1.5),
        R(16, 1, 2, 1.5, 1), R(17, 3, null, 1.5), R(18, 2, 2.5, 2, 1.5, 1), R(20, 1, 2.5, 2, 1.5, 1),
        R(22, 2, 2.5, 2, 1.5, 1), R(24, 1, 3, 2, 1.5, 1), R(25, 3, null, 2, 1.5), R(26, 3, null, 1.5),
        R(27, 2, 3, 2, 1.5, 1), R(28, 3, null, 2, 1.5, 1), R(30, 1, 3.5, 2, 1.5, 1), R(32, 3, null, 2, 1.5),
        R(33, 2, 3.5, 2, 1.5), R(35, 3, null, 1.5), R(36, 1, 4, 3, 2, 1.5), R(38, 3, null, 1.5), R(39, 2, 4, 3, 2, 1.5),
        R(40, 3, null, 1.5), R(42, 1, 4.5, 3, 2, 1.5), R(45, 2, 4.5, 3, 2, 1.5), R(48, 1, 5, 3, 2, 1.5), R(50, 3, null, 1.5),
        R(52, 2, 5, 3, 2, 1.5), R(55, 3, null, 2, 1.5), R(56, 1, 5.5, 4, 3, 2, 1.5), R(58, 3, null, 2, 1.5),
        R(60, 2, 5.5, 4, 3, 2, 1.5), R(62, 3, null, 2, 1.5), R(64, 1, 6, 4, 3, 2, 1.5), R(65, 3, null, 2, 1.5),
        R(68, 2, 6, 4, 3, 2, 1.5), R(70, 3, null, 2, 1.5), R(72, 1, null, 6, 4, 3, 2, 1.5), R(75, 3, null, 2, 1.5),
        R(76, 2, null, 6, 4, 3, 2, 1.5), R(78, 3, null, 2), R(80, 1, null, 6, 4, 3, 2, 1.5), R(82, 3, null, 2),
        R(85, 2, null, 6, 4, 3, 2), R(90, 1, null, 6, 4, 3, 2), R(95, 2, null, 6, 4, 3, 2), R(100, 1, null, 6, 4, 3, 2),
        R(105, 2, null, 6, 4, 3, 2), R(110, 1, null, 6, 4, 3, 2), R(115, 2, null, 6, 4, 3, 2), R(120, 2, null, 6, 4, 3, 2),
        R(125, 1, null, 6, 4, 3, 2), R(130, 2, null, 6, 4, 3, 2), R(135, 3, null, 6, 4, 3, 2), R(140, 1, null, 6, 4, 3, 2),
        R(145, 3, null, 6, 4, 3, 2), R(150, 2, null, 6, 4, 3, 2), R(155, 3, null, 6, 4, 3), R(160, 1, null, 6, 4, 3),
        R(165, 3, null, 6, 4, 3), R(170, 2, null, 6, 4, 3), R(175, 3, null, 6, 4, 3), R(180, 1, null, 6, 4, 3),
        R(185, 3, null, 6, 4, 3), R(190, 2, null, 6, 4, 3), R(195, 3, null, 6, 4, 3), R(200, 1, null, 6, 4, 3),
    ];

    /// <summary>Диаметр и шаги (крупный первым) — форма из interfaces.md.</summary>
    public static IReadOnlyList<(double d, double[] pitches)> Metric { get; } = MetricSizes.Select(t => (t.D, t.Pitches)).ToArray();

    /// <summary>Строка таблицы для диаметра или null.</summary>
    public static MetricThread? Find(double d) => MetricSizes.FirstOrDefault(t => Math.Abs(t.D - d) < 1e-9);

    /// <summary>Поля допусков наружной резьбы (ГОСТ 16093).</summary>
    public static IReadOnlyList<string> ExternalTolerances { get; } = ["6g", "6h", "6e", "6f", "4h", "4g", "8g", "8h", "4h6h", "5g6g", "7g6g", "3h4h", "5h6h"];

    /// <summary>Поля допусков внутренней резьбы (ГОСТ 16093).</summary>
    public static IReadOnlyList<string> InternalTolerances { get; } = ["6H", "6G", "5H", "7H", "7G", "4H", "4H5H", "5H6H"];

    /// <summary>Типы резьбы диалога: код, название, пример обозначения. Метрическая — по таблице, прочие — ручным вводом.</summary>
    public static IReadOnlyList<(string code, string title, string example)> Types { get; } =
    [
        ("M", "Метрическая (ГОСТ 8724)", "M20×1,5-6g"),
        ("MJ", "Метрическая с профилем MJ", "MJ12×1,25-4h6h"),
        ("Tr", "Трапецеидальная однозаходная (ГОСТ 24738)", "Tr40×6-7e"),
        ("TrM", "Трапецеидальная многозаходная (ГОСТ 24739)", "Tr40×12(P6)-8e"),
        ("S", "Упорная (ГОСТ 10177)", "S80×10-7h"),
        ("S45", "Упорная усиленная 45° (ГОСТ 13535)", "S45 200×12"),
        ("G", "Трубная цилиндрическая (ГОСТ 6357)", "G1 1/2-A"),
        ("R", "Трубная коническая (ГОСТ 6211)", "R1 1/2"),
        ("MK", "Метрическая коническая (ГОСТ 25229)", "MK20×1,5"),
        ("K", "Коническая дюймовая (ГОСТ 6111)", "K 3/4″"),
        ("Kr", "Круглая для санитарно-технической арматуры (ГОСТ 13536)", "Кр 12×2,54"),
    ];
}

/// <summary>Ряды нормальных линейных размеров ГОСТ 6636-69 (0,1…800 мм) и значения шероховатости ГОСТ 2789-73.</summary>
public static class PreferredNumbers
{
    // Значения внутри декады 1…10.
    private static readonly double[] Base40 =
        [1.0, 1.05, 1.1, 1.15, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 1.8, 1.9, 2.0, 2.1, 2.2, 2.4, 2.5, 2.6, 2.8, 3.0,
         3.2, 3.4, 3.6, 3.8, 4.0, 4.2, 4.5, 4.8, 5.0, 5.3, 5.6, 6.0, 6.3, 6.7, 7.1, 7.5, 8.0, 8.5, 9.0, 9.5];
    private static readonly double[] Base20 = [1.0, 1.1, 1.2, 1.4, 1.6, 1.8, 2.0, 2.2, 2.5, 2.8, 3.2, 3.6, 4.0, 4.5, 5.0, 5.6, 6.3, 7.1, 8.0, 9.0];
    private static readonly double[] Base10 = [1.0, 1.2, 1.6, 2.0, 2.5, 3.2, 4.0, 5.0, 6.3, 8.0];
    private static readonly double[] Base5 = [1.0, 1.6, 2.5, 4.0, 6.3];

    private static IReadOnlyList<double> Series(double[] b) =>
        new[] { 0.1, 1, 10, 100 }.SelectMany(m => b.Select(v => Math.Round(v * m, 4))).Where(v => v <= 800).ToArray();

    public static IReadOnlyList<double> Ra5 { get; } = Series(Base5);
    public static IReadOnlyList<double> Ra10 { get; } = Series(Base10);
    public static IReadOnlyList<double> Ra20 { get; } = Series(Base20);
    public static IReadOnlyList<double> Ra40 { get; } = Series(Base40);

    /// <summary>Имена рядов.</summary>
    public static IReadOnlyList<string> SeriesNames { get; } = ["Ra5", "Ra10", "Ra20", "Ra40"];

    /// <summary>Ряд по имени «Ra5»…«Ra40».</summary>
    public static IReadOnlyList<double> ByName(string name) => name switch
    {
        "Ra5" => Ra5, "Ra10" => Ra10, "Ra20" => Ra20, _ => Ra40,
    };

    /// <summary>Значения параметра шероховатости (ГОСТ 2789-73); <paramref name="preferredOnly"/> — только предпочтительные.</summary>
    public static IReadOnlyList<double> Roughness(string parameter, bool preferredOnly) => (parameter, preferredOnly) switch
    {
        ("Ra", true) => [0.012, 0.025, 0.05, 0.1, 0.2, 0.4, 0.8, 1.6, 3.2, 6.3, 12.5, 25, 50, 100],
        ("Ra", false) => R10(0.008, 100),
        ("Rz" or "Rmax", true) => [0.025, 0.05, 0.1, 0.2, 0.4, 0.8, 1.6, 3.2, 6.3, 12.5, 25, 50, 100, 200, 400, 800, 1600],
        ("Rz" or "Rmax", false) => R10(0.025, 1600),
        ("Sm" or "S", true) => [0.002, 0.004, 0.008, 0.0125, 0.025, 0.05, 0.1, 0.2, 0.4, 0.8, 1.6, 3.2, 6.3, 12.5],
        ("Sm" or "S", false) => R10(0.002, 12.5),
        ("tp", _) => [10, 15, 20, 25, 30, 40, 50, 60, 70, 80, 90],
        _ => R10(0.008, 1600),
    };

    /// <summary>Базовые длины, мм (ГОСТ 2789).</summary>
    public static IReadOnlyList<double> BaseLengths { get; } = [0.01, 0.03, 0.08, 0.25, 0.8, 2.5, 8, 25];

    private static readonly double[] R10Base = [1.0, 1.25, 1.6, 2.0, 2.5, 3.2, 4.0, 5.0, 6.3, 8.0];

    private static IReadOnlyList<double> R10(double from, double to) =>
        new[] { 0.001, 0.01, 0.1, 1, 10, 100, 1000 }.SelectMany(m => R10Base.Select(v => Math.Round(v * m, 4)))
            .Where(v => v >= from - 1e-9 && v <= to + 1e-9).Distinct().ToArray();
}
