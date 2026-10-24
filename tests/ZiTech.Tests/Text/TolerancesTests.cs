using ZiTech.Core.Text;

namespace ZiTech.Tests.Text;

/// <summary>Предельные отклонения — значения из таблиц ГОСТ 25347-2013 (ISO 286-2), мм.</summary>
public sealed class TolerancesTests
{
    [Theory]
    // Критерии приёмки таска
    [InlineData(20, "js", 6, false, 0.0065, -0.0065)]
    [InlineData(25, "h", 12, false, 0, -0.21)]
    [InlineData(30, "H", 7, true, 0.021, 0)]
    [InlineData(50, "f", 7, false, -0.025, -0.050)]
    // Валы: верхние (a…h) и нижние (j…zc) основные отклонения
    [InlineData(10, "g", 6, false, -0.005, -0.014)]
    [InlineData(40, "k", 6, false, 0.018, 0.002)]
    [InlineData(40, "n", 6, false, 0.033, 0.017)]
    [InlineData(60, "s", 7, false, 0.083, 0.053)]
    [InlineData(100, "d", 9, false, -0.120, -0.207)]
    [InlineData(160, "a", 11, false, -0.520, -0.770)]
    [InlineData(18, "e", 8, false, -0.032, -0.059)]
    [InlineData(80, "p", 6, false, 0.051, 0.032)]
    [InlineData(25, "j", 6, false, 0.009, -0.004)]
    [InlineData(25, "js", 7, false, 0.010, -0.010)]   // IT7 = 21 мкм — нечётное, округление до 20
    // Отверстия: Δ для K, M, N до IT8 и P…ZC до IT7
    [InlineData(25, "K", 7, true, 0.006, -0.015)]
    [InlineData(25, "N", 7, true, -0.007, -0.028)]
    [InlineData(25, "P", 7, true, -0.014, -0.035)]
    [InlineData(25, "M", 7, true, 0, -0.021)]
    [InlineData(50, "F", 8, true, 0.064, 0.025)]
    [InlineData(10, "E", 9, true, 0.061, 0.025)]
    [InlineData(120, "H", 11, true, 0.220, 0)]
    [InlineData(25, "S", 7, true, -0.027, -0.048)]
    [InlineData(25, "P", 9, true, -0.022, -0.074)]   // > IT7 — без Δ
    [InlineData(400, "h", 6, false, 0, -0.036)]
    [InlineData(500, "H", 18, true, 9.7, 0)]
    [InlineData(2, "h", 1, false, 0, -0.0008)]
    public void Limits_match_gost_tables(double nominal, string deviation, int grade, bool hole, double upper, double lower)
    {
        var (u, l) = Tolerances.Get(nominal, deviation, grade, hole);
        Assert.Equal(upper, u, 6);
        Assert.Equal(lower, l, 6);
    }

    [Theory]
    [InlineData(3, 7, 0.010)]
    [InlineData(3.01, 7, 0.012)]
    [InlineData(30, 8, 0.033)]
    [InlineData(315, 9, 0.130)]
    [InlineData(450, 14, 1.55)]
    [InlineData(80, 16, 1.9)]
    public void Standard_tolerance_interval_includes_upper_bound(double nominal, int grade, double it)
        => Assert.Equal(it, Tolerances.It(nominal, grade), 6);

    [Fact]
    public void Grades_are_it1_to_it18_and_fields_list_shafts_and_holes()
    {
        Assert.Equal(Enumerable.Range(1, 18), Tolerances.Grades);
        Assert.Contains("js", Tolerances.ShaftDeviations);
        Assert.Contains("zc", Tolerances.ShaftDeviations);
        Assert.Contains("JS", Tolerances.HoleDeviations);
        Assert.Contains(("h", 7), Tolerances.Preferred(hole: false));
        Assert.Contains(("H", 7), Tolerances.Preferred(hole: true));
    }

    [Fact]
    public void Undefined_field_is_reported_not_guessed()
    {
        Assert.False(Tolerances.TryGet(10, "t", 6, false, out _));     // t — свыше 24 мм
        Assert.False(Tolerances.TryGet(600, "h", 7, false, out _));    // таблицы — до 500 мм
        Assert.Throws<ArgumentException>(() => Tolerances.Get(20, "q", 7, false));
    }

    [Fact]
    public void Fields_found_by_deviations()
    {
        var found = Tolerances.Match(30, 0.021, 0, hole: true);
        Assert.Contains(("H", 7), found);
    }
}
