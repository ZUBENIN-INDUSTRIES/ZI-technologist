using ZiTech.Core.Text;

namespace ZiTech.Tests.Text;

/// <summary>Метрическая резьба ГОСТ 8724-2002 и ряды ГОСТ 6636, 2789.</summary>
public sealed class ThreadTablesTests
{
    [Theory]
    [InlineData(6, 1.0)]
    [InlineData(10, 1.5)]
    [InlineData(12, 1.75)]
    [InlineData(20, 2.5)]
    [InlineData(24, 3.0)]
    [InlineData(36, 4.0)]
    [InlineData(64, 6.0)]
    public void Coarse_pitch_is_first(double d, double coarse)
    {
        var row = ThreadTables.Metric.Single(r => r.d == d);
        Assert.Equal(coarse, row.pitches[0]);
    }

    [Fact]
    public void Fine_pitches_and_series()
    {
        var m20 = ThreadTables.Find(20)!;
        Assert.Equal(1, m20.Series);
        Assert.Equal([2, 1.5, 1], m20.Fine.Take(3));
        Assert.Equal(2, ThreadTables.Find(14)!.Series);
        Assert.Null(ThreadTables.Find(15)!.Coarse);   // М15 — только мелкие шаги
    }

    [Fact]
    public void Preferred_numbers_series()
    {
        Assert.Contains(25.0, PreferredNumbers.Ra5);
        Assert.Contains(32.0, PreferredNumbers.Ra10);
        Assert.Contains(36.0, PreferredNumbers.Ra20);
        Assert.Contains(34.0, PreferredNumbers.Ra40);
        Assert.DoesNotContain(34.0, PreferredNumbers.Ra20);
        Assert.Equal(0.1, PreferredNumbers.Ra40[0]);
        Assert.Equal(800, PreferredNumbers.Ra40[^1]);
    }
}
