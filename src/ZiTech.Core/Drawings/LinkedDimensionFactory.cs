using System.Globalization;
using System.Text.RegularExpressions;
using ZiTech.Core.Text;

namespace ZiTech.Core.Drawings;

/// <summary>
/// Размер чертежа → размер в тексте (<see cref="DimensionObj"/>) со ссылкой <see cref="DrawingLink"/>.
/// Поддержаны линейные, диаметральные и радиальные размеры; угловые и прочие отклоняются —
/// ссылка живёт в <see cref="DimensionObj"/>, а угол в тексте — другой объект (<see cref="AngleObj"/>).
/// </summary>
public static class LinkedDimensionFactory
{
    /// <summary>Можно ли сослаться на этот размер.</summary>
    public static bool CanLink(DrawingDimension d) =>
        d.Kind is DrawingDimensionKind.Linear or DrawingDimensionKind.Diametral or DrawingDimensionKind.Radial;

    /// <summary>
    /// Размер со ссылкой; null — вид размера не поддержан (<see cref="CanLink"/>).
    /// Правила: знак Ø → <see cref="DimensionObj.Diameter"/>, прочие знаки (R, □, M) — в текст «до»;
    /// квалитет есть → поле и квалитет плюс числовые отклонения (с чертежа, а без них — по ГОСТ 25347);
    /// только отклонения → верхнее/нижнее (симметричные печатаются «±»); номинал — как вписан на чертеже.
    /// </summary>
    public static DimensionObj? Create(DrawingDimension d, string cdwPath, Guid? sketchId, DateTime checkedAtUtc)
    {
        if (DimensionValues.From(d) is not { } values) return null;
        var obj = new DimensionObj
        {
            Link = new DrawingLink
            {
                SketchId = sketchId,
                CdwPath = cdwPath,
                ObjectId = d.Id,
                ViewNumber = d.ViewNumber,
                Kind = d.Kind,
                Anchor = d.Anchor,
                Status = DrawingLinkStatus.Ok,
                CheckedAtUtc = checkedAtUtc,
            },
        };
        values.ApplyTo(obj);
        return obj;
    }
}

/// <summary>Та часть <see cref="DimensionObj"/>, что приходит с чертежа; остальное (маркер, флажки, параметр) — технолога.</summary>
internal sealed partial record DimensionValues(
    double Nominal, bool Diameter, string Before, string After,
    string Deviation, int? Grade, bool Hole, double? Upper, double? Lower)
{
    private const double Eps = 1e-9;

    [GeneratedRegex(@"^([A-Za-z]{1,2})(\d{1,2})$")]
    private static partial Regex GradePattern();

    /// <summary>Значения по размеру чертежа; null — вид размера не поддержан.</summary>
    public static DimensionValues? From(DrawingDimension d)
    {
        if (!LinkedDimensionFactory.CanLink(d)) return null;

        var nominal = Round(ParseNumber(KompasSymbols.Expand(d.NominalText)) ?? d.Nominal);
        var sign = d.Sign switch { 2 => "□", 3 => "R", 4 => "M", _ => "" };
        var before = KompasSymbols.Expand(d.Prefix) + sign;
        var after = KompasSymbols.Expand(d.Suffix);

        var deviation = "";
        int? grade = null;
        var hole = false;
        var tolerance = (d.Tolerance ?? "").Trim();
        if (tolerance.Length > 0)
        {
            var m = GradePattern().Match(tolerance);
            if (m.Success && int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture) is >= 1 and <= 18 and var g
                && Tolerances.ShaftDeviations.Contains(m.Groups[1].Value.ToLowerInvariant()))
            {
                deviation = m.Groups[1].Value;
                grade = g;
                hole = char.IsUpper(deviation[0]);
            }
            else after = tolerance + after;          // посадка «H7/k6» и прочее — текстом, как на чертеже
        }

        double? upper = d.Upper, lower = d.Lower;
        if (Math.Abs(upper ?? 0) < Eps && Math.Abs(lower ?? 0) < Eps) upper = lower = null;
        if (upper is null && lower is null)
        {
            if (grade is { } gr && Tolerances.TryGet(nominal, deviation, gr, hole, out var limits))
                (upper, lower) = (limits.upper, limits.lower);
        }
        else (upper, lower) = (Round(upper ?? 0), Round(lower ?? 0));

        return new DimensionValues(nominal, d.Sign == 1, before, after, deviation, grade, hole, upper, lower);
    }

    public static DimensionValues Of(DimensionObj o) =>
        new(o.Nominal, o.Diameter, o.Before ?? "", o.After ?? "", o.Deviation ?? "", o.Grade, o.Hole, o.Upper, o.Lower);

    public void ApplyTo(DimensionObj o)
    {
        (o.Nominal, o.Diameter, o.Before, o.After) = (Nominal, Diameter, Before, After);
        (o.Deviation, o.Grade, o.Hole, o.Upper, o.Lower) = (Deviation, Grade, Hole, Upper, Lower);
    }

    public bool Same(DimensionValues other) =>
        Near(Nominal, other.Nominal) && Diameter == other.Diameter && Before == other.Before && After == other.After
        && Deviation == other.Deviation && Grade == other.Grade && Hole == other.Hole
        && Near(Upper, other.Upper) && Near(Lower, other.Lower);

    /// <summary>Как размер выглядит в тексте при флажках объекта <paramref name="like"/> (без маркера и имени параметра).</summary>
    public string Display(DimensionObj like)
    {
        var o = new DimensionObj { ShowGrade = like.ShowGrade, ShowDeviations = like.ShowDeviations };
        ApplyTo(o);
        return o.Before + o.ValueText() + o.After;
    }

    private static bool Near(double a, double b) => Math.Abs(a - b) < Eps;
    private static bool Near(double? a, double? b) => a is null || b is null ? a is null && b is null : Near(a.Value, b.Value);
    private static double Round(double v) => Math.Round(v, 6);

    private static double? ParseNumber(string? s) =>
        double.TryParse((s ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : null;
}
