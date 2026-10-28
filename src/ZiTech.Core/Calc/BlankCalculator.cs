using System.Globalization;
using System.Text.RegularExpressions;
using ZiTech.Core.Model;

namespace ZiTech.Core.Calc;

/// <summary>
/// Расчёт заготовки. Масса проката по размерам: круг — π·D²/4·L, шестигранник — (√3/2)·S²·L,
/// квадрат — a²·L, лист и полоса — T·B·L (размер «T×B», длина — отдельным полем), труба — π/4·(D²−(D−2s)²)·L; поковка и отливка — масса вручную.
/// Плотность, кг/м³ (по умолчанию сталь, 7850). Норма = масса заготовки × ЕН, КИМ = масса детали × ЕН / норма (D01).
/// Размеры — в мм, длина заготовки — в мм.
/// </summary>
public static class BlankCalculator
{
    /// <summary>Плотность стали, кг/м³.</summary>
    public const double SteelDensity = 7850;

    public static void Compute(MaterialRow r, PartInfo part)
    {
        if (MassFromSize(r) is { } mass) r.BlankMass = Math.Round(mass, 6);

        if (r.BlankMass is > 0)
        {
            r.Rate = Math.Round(r.BlankMass.Value * NormUnit(r), 6);
            // D01: КИМ = масса детали × ЕН / норма расхода (норма — на ЕН деталей).
            r.Kim = part.Mass is > 0 && r.Rate is > 0 ? Math.Round(part.Mass.Value * NormUnit(r) / r.Rate.Value, 6) : null;
        }
        else
        {
            r.Rate = null;
            r.Kim = null;
        }
    }

    /// <summary>Масса заготовки по размерам, кг; null — форма без расчёта или не хватает размеров.</summary>
    public static double? MassFromSize(MaterialRow r)
    {
        var density = r.Density is > 0 ? DensityKgPerM3(r.Density.Value) : SteelDensity;
        var nums = Numbers(r.BlankSize);
        var length = r.BlankLength;
        if (length is not > 0) return null;
        double? areaMm2 = r.Shape switch
        {
            BlankShape.Round when nums.Count >= 1 && nums[0] > 0 => Math.PI * nums[0] * nums[0] / 4,
            BlankShape.Hexagon when nums.Count >= 1 && nums[0] > 0 => Math.Sqrt(3) / 2 * nums[0] * nums[0],
            BlankShape.Square when nums.Count >= 1 && nums[0] > 0 => nums[0] * nums[0],
            BlankShape.Sheet or BlankShape.Strip when nums.Count >= 2 && nums[0] > 0 && nums[1] > 0 => nums[0] * nums[1],
            BlankShape.Pipe => PipeArea(r, nums),
            _ => null,
        };
        if (areaMm2 is not { } a) return null;
        return a * length.Value * 1e-9 * density;
    }

    /// <summary>Сечение трубы π/4·(D² − (D − 2s)²); стенка — вторым числом размера «D×s» или <see cref="MaterialRow.PipeWall"/>.</summary>
    private static double? PipeArea(MaterialRow r, List<double> nums)
    {
        if (nums.Count < 1 || nums[0] <= 0) return null;
        var wall = nums.Count >= 2 ? nums[1] : r.PipeWall ?? 0;
        var d = nums[0];
        return wall > 0 && wall * 2 < d ? Math.PI / 4 * (d * d - (d - 2 * wall) * (d - 2 * wall)) : null;
    }

    /// <summary>
    /// Плотность в кг/м³: значение меньше 100 — это г/см³ (7,85 → 7850), как в справочнике материалов.
    /// </summary>
    public static double DensityKgPerM3(double value) => value is > 0 and < 100 ? Math.Round(value * 1000, 3) : value;

    /// <summary>ЕН материала: число из поля «ЕН»; пусто или не число — 1.</summary>
    public static double NormUnit(MaterialRow r) =>
        double.TryParse((r.Unit ?? "").Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && v > 0 ? v : 1;

    /// <summary>Числа из размера заготовки: «Ø40», «36», «2x1000», «2×1000».</summary>
    private static List<double> Numbers(string? size) =>
        Regex.Matches(size ?? "", @"\d+(?:[.,]\d+)?")
            .Select(m => double.Parse(m.Value.Replace(',', '.'), CultureInfo.InvariantCulture))
            .ToList();
}
