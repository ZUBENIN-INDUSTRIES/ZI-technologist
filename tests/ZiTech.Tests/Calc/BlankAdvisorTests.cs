using ZiTech.Core.Calc;
using ZiTech.Core.Model;

namespace ZiTech.Tests.Calc;

/// <summary>Припуски и подбор заготовки. Ожидания разобраны вручную по таблице из ADR 0012.</summary>
public class BlankAdvisorTests
{
    private static PartInfo Part(double? height = null, double? length = null, double? width = null) =>
        new() { Height = height, Length = length, Width = width };

    [Fact]
    public void Round_allowance_follows_the_diameter_tier()
    {
        Assert.Equal(new BlankAllowance(3, 2, 3), BlankAdvisor.AllowanceFor(BlankShape.Round, Part(30)));
        Assert.Equal(new BlankAllowance(4, 2, 3), BlankAdvisor.AllowanceFor(BlankShape.Round, Part(31)));
        Assert.Equal(new BlankAllowance(6, 3, 4), BlankAdvisor.AllowanceFor(BlankShape.Round, Part(100)));
        Assert.Equal(new BlankAllowance(8, 4, 5), BlankAdvisor.AllowanceFor(BlankShape.Round, Part(200)));
    }

    [Fact]
    public void Round_size_is_nearest_from_series_not_less_than_diameter_plus_allowance()
    {
        // Ø30 + 3 = 33.
        Assert.Equal(33, BlankAdvisor.SuggestSize(BlankShape.Round, Part(30), [30, 32, 33, 34, 35, 36]));
        // Ряд кончился раньше нужного — предложения нет.
        Assert.Null(BlankAdvisor.SuggestSize(BlankShape.Round, Part(30), [30, 32]));
        // Диаметр детали неизвестен — нечего предлагать.
        Assert.Null(BlankAdvisor.SuggestSize(BlankShape.Round, Part(), [30, 40]));
    }

    [Fact]
    public void Hexagon_size_uses_the_across_flats_dimension()
    {
        // 22 + 3 = 25.
        Assert.Equal(25, BlankAdvisor.SuggestSize(BlankShape.Hexagon, Part(22), [22, 24, 25, 26]));
    }

    [Fact]
    public void Sheet_gets_one_millimetre_per_side_on_thickness()
    {
        Assert.Equal(new BlankAllowance(2, 2, 2), BlankAdvisor.AllowanceFor(BlankShape.Sheet, Part(5)));
        // 5 + 2 = 7 -> 8.
        Assert.Equal(8, BlankAdvisor.SuggestSize(BlankShape.Sheet, Part(5), [4, 5, 6, 8, 10]));
    }

    [Fact]
    public void Pipe_outer_diameter_gets_the_larger_tier()
    {
        Assert.Equal(new BlankAllowance(6, 3, 4), BlankAdvisor.AllowanceFor(BlankShape.Pipe, Part(60)));
        // 60 + 6 = 66 -> 70.
        Assert.Equal(70, BlankAdvisor.SuggestSize(BlankShape.Pipe, Part(60), [57, 63, 70, 76]));
    }

    [Fact]
    public void Forging_and_casting_have_no_allowance_and_no_suggestion()
    {
        Assert.Equal(new BlankAllowance(0, 0, 0), BlankAdvisor.AllowanceFor(BlankShape.Forging, Part(30, 100)));
        Assert.Null(BlankAdvisor.SuggestSize(BlankShape.Casting, Part(30), [30, 40]));
    }

    [Fact]
    public void Length_is_part_length_plus_both_faces_plus_cut()
    {
        var a = BlankAdvisor.AllowanceFor(BlankShape.Round, Part(30));   // 3 / 2 / 3
        Assert.Equal(107, BlankAdvisor.SuggestLength(Part(30, 100), a));
        Assert.Null(BlankAdvisor.SuggestLength(Part(30), a));
        Assert.Null(BlankAdvisor.SuggestLength(Part(30, 0), a));
    }

    [Theory]
    [InlineData(BlankShape.Round, "50", null, "ГОСТ 2590-2006", "Круг 50 ГОСТ 2590-2006")]
    [InlineData(BlankShape.Hexagon, "24", null, "ГОСТ 2879-2006", "Шестигранник 24 ГОСТ 2879-2006")]
    [InlineData(BlankShape.Square, "20", null, "ГОСТ 2591-2006", "Квадрат 20 ГОСТ 2591-2006")]
    [InlineData(BlankShape.Sheet, "2×1000", null, "ГОСТ 19903-2015", "Лист 2×1000 ГОСТ 19903-2015")]
    [InlineData(BlankShape.Strip, "10×40", null, "ГОСТ 103-2006", "Полоса 10×40 ГОСТ 103-2006")]
    [InlineData(BlankShape.Pipe, "57×4", null, "ГОСТ 8732-78", "Труба 57×4 ГОСТ 8732-78")]
    [InlineData(BlankShape.Pipe, "57", 4.0, "ГОСТ 8732-78", "Труба 57×4 ГОСТ 8732-78")]
    [InlineData(BlankShape.Round, "50", null, null, "Круг 50")]
    [InlineData(BlankShape.Forging, "", null, "ГОСТ 7505-89", "Поковка ГОСТ 7505-89")]
    public void Blank_line_is_assembled_from_shape_size_and_standard(BlankShape shape, string size, double? wall, string? standard, string expected)
    {
        var row = new MaterialRow { Shape = shape, BlankSize = size, PipeWall = wall, BlankStandard = standard };
        Assert.Equal(expected, BlankAdvisor.BlankLine(row));
    }

    [Fact]
    public void Blank_line_without_shape_keeps_the_old_code_and_size()
    {
        Assert.Equal("Пруток Ø40", BlankAdvisor.BlankLine(new MaterialRow { BlankCode = "Пруток", BlankSize = "Ø40" }));
        Assert.Equal("", BlankAdvisor.BlankLine(new MaterialRow()));
    }

    [Fact]
    public void Kim_note_asks_for_part_mass_only_when_rate_is_known_and_part_mass_is_not()
    {
        const string note = "Впишите массу детали — КИМ = масса детали × ЕН / норма";
        var part = new PartInfo { Height = 40, Length = 120 };
        var row = new MaterialRow { Shape = BlankShape.Round, BlankSize = "44", BlankLength = 127 };
        BlankCalculator.Compute(row, part);
        Assert.Equal(note, BlankAdvisor.KimNote(row, part));

        Assert.Null(BlankAdvisor.KimNote(new MaterialRow(), part));          // норма не посчитана — просить нечего
        part.Mass = 1;
        BlankCalculator.Compute(row, part);
        Assert.Null(BlankAdvisor.KimNote(row, part));                        // КИМ посчитан
    }
}
