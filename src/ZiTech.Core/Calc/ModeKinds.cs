namespace ZiTech.Core.Calc;

/// <summary>Вид режима обработки в выпадающем списке «Выберите режимы для перехода».</summary>
public sealed record ModeKind(string Id, string Group, string Title, bool IsCutting)
{
    public override string ToString() => Title;
}

/// <summary>Ключи параметров режима резания (<c>CuttingMode.Values</c>) и их единицы по умолчанию.</summary>
public static class ModeKeys
{
    public const string Allowance = "Allowance";   // Припуск
    public const string D = "D";                   // D или B — диаметр (ширина) детали
    public const string L = "L";                   // длина рабочего хода
    public const string L1 = "l1";                 // врезание/перебег
    public const string Pi = "PI";                 // позиция инструментальной наладки
    public const string T = "t";                   // глубина резания
    public const string I = "i";                   // число проходов
    public const string So = "So";                 // подача на оборот
    public const string Sm = "Sm";                 // минутная подача
    public const string V = "V";                   // скорость резания
    public const string N = "n";                   // обороты шпинделя
    public const string Power = "N";               // мощность резания
    public const string P = "P";                   // осевая сила
    public const string To = "To";                 // основное время, рассчитанное по режимам

    /// <summary>Единицы по умолчанию (список единиц из описи: мм, мм/об, мм/мин, м/мин, об/мин, кВт, Н).</summary>
    public static string DefaultUnit(string key) => key switch
    {
        Allowance or D or L or L1 or T => "мм",
        So => "мм/об",
        Sm => "мм/мин",
        V => "м/мин",
        N => "об/мин",
        Power => "кВт",
        P => "Н",
        To => "мин",
        _ => "",
    };
}

/// <summary>Виды режимов из описи (§4.3 «Режимы»). Резание считается; остальные — строкой режима вручную.</summary>
public static class ModeKinds
{
    public const string None = "none";
    public const string Turning = "turning";
    public const string Drilling = "drilling";
    public const string Milling = "milling";
    public const string Grinding = "grinding";
    /// <summary>«Режимы обработки» и общий вид «вручную» из модели: строка режима без расчёта.</summary>
    public const string Manual = "manual";

    public static IReadOnlyList<ModeKind> All { get; } =
    [
        new(None, "", "Без режимов", false),
        new("control.acoustic", "Контроль", "Акустический", false),
        new("control.magnetic", "Контроль", "Магнитный", false),
        new("control.penetrant", "Контроль", "Проникающими веществами", false),
        new("control.radiation", "Контроль", "Радиационный", false),
        new("cut.plasma", "Режим раскроя", "Плазменно‑/воздушно‑дуговая резка", false),
        new("cut.laser", "Режим раскроя", "Лазерная резка", false),
        new("cut.oxygen", "Режим раскроя", "Кислородная резка", false),
        new(Manual, "Режимы обработки", "Режимы обработки", false),
        new("coating.mode", "Режимы покрытий", "Режим покрытия", false),
        new("coating.wear", "Режимы покрытий", "Износостойкие детонационные", false),
        new("powder", "Порошковая металлургия", "Порошковая металлургия", false),
        new(Drilling, "Режимы резания", "Обработка отверстий", true),
        new(Milling, "Режимы резания", "Фрезерование", true),
        new(Grinding, "Режимы резания", "Шлифование", true),
        new(Turning, "Режимы резания", "Точение", true),
        new("solder", "Режимы пайки", "Пайка", false),
        new("weld.arc", "Сварка", "Дуговая", false),
        new("weld.resistance.butt", "Сварка", "Контактная стыковая", false),
        new("weld.resistance", "Сварка", "Контактная", false),
        new("weld.diffusion", "Сварка", "Диффузионная", false),
        new("weld.electronbeam", "Сварка", "Электронно‑лучевая", false),
        new("weld.gas", "Сварка", "Газовая", false),
        new("weld.friction", "Сварка", "Трением", false),
        new("weld.laser", "Сварка", "Лазерная", false),
        new("heat.hf", "Режимы термообработки", "Нагрев ТВЧ", false),
        new("heat.general", "Режимы термообработки", "Общие способы нагрева", false),
        new("heat.laser", "Режимы термообработки", "Лазерный нагрев", false),
    ];

    /// <summary>Вид по Id; неизвестный (свой) — как «вручную» с этим Id.</summary>
    public static ModeKind Get(string? id) =>
        All.FirstOrDefault(k => string.Equals(k.Id, id, StringComparison.Ordinal))
        ?? new ModeKind(id ?? None, "Прочие", id ?? "", false);

    public static bool IsCutting(string? id) => Get(id).IsCutting;

    /// <summary>
    /// Параметры сетки для вида резания в порядке показа. Осевая сила P — только у обработки отверстий.
    /// </summary>
    public static IReadOnlyList<string> Parameters(string? id)
    {
        if (!IsCutting(id)) return [];
        var list = new List<string>
        {
            ModeKeys.Allowance, ModeKeys.D, ModeKeys.L, ModeKeys.L1, ModeKeys.Pi,
            ModeKeys.T, ModeKeys.I, ModeKeys.So, ModeKeys.Sm, ModeKeys.V, ModeKeys.N, ModeKeys.Power,
        };
        if (id == Drilling) list.Add(ModeKeys.P);
        return list;
    }

    /// <summary>Подпись параметра в сетке.</summary>
    public static string Title(string key) => key switch
    {
        ModeKeys.Allowance => "Припуск",
        ModeKeys.D => "D или B — диаметр (ширина) детали",
        ModeKeys.L => "L — длина рабочего хода",
        ModeKeys.L1 => "l1 — врезание, перебег",
        ModeKeys.Pi => "ПИ — позиция наладки",
        ModeKeys.T => "t — глубина резания",
        ModeKeys.I => "i — число проходов",
        ModeKeys.So => "So — подача на оборот",
        ModeKeys.Sm => "Sм — минутная подача",
        ModeKeys.V => "V — скорость резания",
        ModeKeys.N => "n — обороты шпинделя",
        ModeKeys.Power => "N — мощность резания",
        ModeKeys.P => "P — осевая сила",
        _ => key,
    };
}
