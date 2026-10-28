using System.Globalization;
using ZiTech.Core.Model;

namespace ZiTech.Core.Calc;

/// <summary>
/// Припуски заготовки, мм: <see cref="Diameter"/> — на диаметр (размер) суммарно на обе стороны,
/// <see cref="Face"/> — на каждый торец, <see cref="Cut"/> — ширина реза при отрезке.
/// </summary>
public sealed record BlankAllowance(double Diameter, double Face, double Cut);

/// <summary>
/// Подбор заготовки по размерам детали (ADR 0012). Размер детали берётся из <see cref="PartInfo"/>:
/// круг, шестигранник, квадрат, труба — «Высота (диаметр)» (если пусто — «Ширина»); лист и полоса — «Высота» как толщина.
/// Длина детали — <see cref="PartInfo.Length"/>. Для поковок и отливок припусков нет — их размеры задаёт чертёж.
/// </summary>
public static class BlankAdvisor
{
    /// <summary>Виды, для которых программа сама подбирает размер и длину.</summary>
    public static bool IsRolled(BlankShape shape) =>
        shape is BlankShape.Round or BlankShape.Hexagon or BlankShape.Square or BlankShape.Sheet or BlankShape.Strip or BlankShape.Pipe;

    /// <summary>Таблица припусков из ADR 0012.</summary>
    public static BlankAllowance AllowanceFor(BlankShape shape, PartInfo part)
    {
        if (!IsRolled(shape)) return new(0, 0, 0);
        if (shape is BlankShape.Sheet or BlankShape.Strip) return new(2, 2, 2);
        var d = Dimension(part) ?? 0;
        var face = d <= 50 ? 2 : d <= 120 ? 3 : 4;
        var cut = d <= 50 ? 3 : d <= 120 ? 4 : 5;
        if (shape == BlankShape.Pipe) return new(d <= 50 ? 4 : d <= 120 ? 6 : 8, face, cut);
        var diameter = d <= 30 ? 3 : d <= 50 ? 4 : d <= 80 ? 5 : d <= 120 ? 6 : d <= 180 ? 7 : 8;
        return new(diameter, face, cut);
    }

    /// <summary>Ближайший размер из ряда, не меньше размера детали с припуском; null — детали нечем меряться или ряд кончился.</summary>
    public static double? SuggestSize(BlankShape shape, PartInfo part, IReadOnlyList<double> sizes)
    {
        if (!IsRolled(shape) || Dimension(part) is not { } d) return null;
        var need = d + AllowanceFor(shape, part).Diameter;
        double? best = null;
        foreach (var s in sizes)
            if (s >= need - 1e-9 && (best is null || s < best)) best = s;
        return best;
    }

    /// <summary>Длина детали + два торцевых припуска + ширина реза; null — длина детали не задана.</summary>
    public static double? SuggestLength(PartInfo part, BlankAllowance allowance) =>
        part.Length is > 0 ? Math.Round(part.Length.Value + 2 * allowance.Face + allowance.Cut, 3) : null;

    /// <summary>Строка заготовки для карт: «Круг 50 ГОСТ 2590-2006». Вид не выбран — прежние «код размер».</summary>
    public static string BlankLine(MaterialRow row)
    {
        if (row.Shape == BlankShape.None) return Join(row.BlankCode, row.BlankSize);
        var size = (row.BlankSize ?? "").Trim();
        if (row.Shape == BlankShape.Pipe && row.PipeWall is > 0 && size.Length > 0 && !size.Contains('×') && !size.Contains('x'))
            size += "×" + row.PipeWall.Value.ToString("0.###", CultureInfo.GetCultureInfo("ru-RU"));
        return Join(Title(row.Shape), size, row.BlankStandard);
    }

    /// <summary>Текст подсказки у пустого КИМ.</summary>
    public const string KimNeedsPartMass = "Впишите массу детали — КИМ = масса детали × ЕН / норма";

    /// <summary>
    /// Подсказка рядом с КИМ: норма посчитана, а масса детали не задана — КИМ не может появиться, и молчать об этом нельзя.
    /// null — подсказывать нечего (КИМ есть или нет нормы).
    /// </summary>
    public static string? KimNote(MaterialRow row, PartInfo part) =>
        row.Kim is null && row.Rate is > 0 && part.Mass is not > 0 ? KimNeedsPartMass : null;

    /// <summary>Название вида заготовки в строке карты.</summary>
    public static string Title(BlankShape shape) => shape switch
    {
        BlankShape.Round => "Круг",
        BlankShape.Hexagon => "Шестигранник",
        BlankShape.Square => "Квадрат",
        BlankShape.Sheet => "Лист",
        BlankShape.Strip => "Полоса",
        BlankShape.Pipe => "Труба",
        BlankShape.Forging => "Поковка",
        BlankShape.Casting => "Отливка",
        _ => "",
    };

    private static double? Dimension(PartInfo part) =>
        part.Height is > 0 ? part.Height : part.Width is > 0 ? part.Width : null;

    private static string Join(params string?[] parts) =>
        string.Join(" ", parts.Select(p => (p ?? "").Trim()).Where(p => p.Length > 0));
}
