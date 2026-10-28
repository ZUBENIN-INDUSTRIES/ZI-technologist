using ZiTech.Core.Calc;
using ZiTech.Core.Model;

namespace ZiTech.Tests.Calc;

public class CuttingCalculatorTests
{
    private static CuttingMode Turning(params (string Key, double Value)[] values)
    {
        var m = new CuttingMode { Kind = ModeKinds.Turning };
        foreach (var (k, v) in values) m.Values[k] = new ModeValue { Value = v, Unit = ModeKeys.DefaultUnit(k) };
        return m;
    }

    private static double Val(CuttingMode m, string key) => m.Values[key].Value!.Value;

    [Fact]
    public void Speed_is_calculated_from_diameter_and_rpm()
    {
        var m = Turning(("D", 34), ("n", 1000));
        CuttingCalculator.Compute(m, null, []);
        Assert.Equal(106.8, Val(m, "V"), 6);
    }

    [Fact]
    public void Rpm_is_calculated_back_from_speed_when_speed_was_edited()
    {
        var m = Turning(("D", 34), ("n", 1000), ("V", 106.8));
        CuttingCalculator.Compute(m, null, [], edited: "V");
        Assert.Equal(1000, Val(m, "n"), 6);
        Assert.Equal(106.8, Val(m, "V"), 6);
    }

    [Fact]
    public void Main_time_from_stroke_overtravel_passes_and_feed()
    {
        var m = Turning(("D", 34), ("L", 140), ("l1", 2), ("i", 4), ("So", 0.2), ("n", 1000));
        CuttingCalculator.Compute(m, null, []);
        Assert.Equal(200, Val(m, "Sm"), 6);
        Assert.Equal(2.84, Val(m, "To"), 6);
    }

    [Fact]
    public void Mode_line_lists_non_zero_parameters_with_units()
    {
        var m = Turning(("L", 3), ("t", 5), ("So", 0.2), ("n", 800), ("i", 0));
        Assert.Equal("L=3 мм; t=5 мм; So=0,2 мм/об; n=800 об/мин.", CuttingCalculator.BuildModeLine(m));
    }

    [Fact]
    public void Compute_fills_mode_line_unless_it_was_edited_by_hand()
    {
        var auto = Turning(("L", 3), ("So", 0.2), ("n", 800));
        CuttingCalculator.Compute(auto, null, []);
        Assert.Equal("L=3 мм; So=0,2 мм/об; Sм=160 мм/мин; n=800 об/мин.", auto.ModeLine);

        var manual = Turning(("L", 3), ("n", 800));
        manual.ModeLine = "моя строка";
        manual.ModeLineManual = true;
        CuttingCalculator.Compute(manual, null, []);
        Assert.Equal("моя строка", manual.ModeLine);
    }

    [Fact]
    public void Warns_when_rpm_or_power_exceed_machine_passport()
    {
        var m = Turning(("D", 34), ("n", 3000), ("N", 12));
        var eq = new Equipment { MaxSpindleRpm = 2000, MaxPowerKw = 10 };
        var warnings = new List<string>();
        CuttingCalculator.Compute(m, eq, warnings);
        Assert.Equal(2, warnings.Count);
        Assert.Contains("2000", warnings[0]);

        var ok = new List<string>();
        CuttingCalculator.Compute(Turning(("D", 34), ("n", 2000)), eq, ok);
        Assert.Empty(ok);
    }
}

public class NormCalculatorTests
{
    private static (TechProcess P, Operation Op, Step S) Sample(double to)
    {
        var p = new TechProcess();
        var op = new Operation();
        var s = new Step { Norm = { To = to } };
        op.Children.Add(s);
        p.Children.Add(op);
        return (p, op, s);
    }

    [Fact]
    public void Piece_time_uses_service_and_rest_allowance()
    {
        var (p, op, _) = Sample(1);
        op.Norm.Tv = 0; op.Norm.ServicePct = 4; op.Norm.RestPct = 4;
        Assert.Equal(1.08, NormCalculator.Compute(p, op).Tsht, 6);
        op.Norm.RestPct = 10;
        Assert.Equal(1.14, NormCalculator.Compute(p, op).Tsht, 6);
    }

    [Fact]
    public void Calculation_time_adds_setup_time_per_batch()
    {
        var (p, op, _) = Sample(1);
        op.Norm.ServicePct = 4; op.Norm.RestPct = 10; op.Norm.Tpz = 12;
        op.Norm.BatchSize = 1;
        Assert.Equal(13.14, NormCalculator.Compute(p, op).Tshtk, 6);
        op.Norm.BatchSize = 4;
        Assert.Equal(4.14, NormCalculator.Compute(p, op).Tshtk, 6);
    }

    [Fact]
    public void Operation_main_time_is_sum_of_steps_manual_value_wins_and_clearing_restores_sum()
    {
        var (p, op, _) = Sample(1);
        op.Children.Add(new Step { Norm = { To = 2.5, Tv = 0.5 } });
        var r = NormCalculator.Compute(p, op);
        Assert.Equal((3.5, 0.5), (r.To, r.Tv));

        op.Norm.To = 10;                     // ручное
        Assert.Equal(10, NormCalculator.Compute(p, op).To, 6);
        op.Norm.To = null;                   // очистка
        Assert.Equal(3.5, NormCalculator.Compute(p, op).To, 6);
        op.Norm.To = 0;                      // ноль тоже возвращает расчёт
        Assert.Equal(3.5, NormCalculator.Compute(p, op).To, 6);
    }

    [Fact]
    public void Manual_piece_time_beats_calculation_and_feeds_calculation_time()
    {
        var (p, op, _) = Sample(1);
        op.Norm.TshtManual = 5; op.Norm.Tpz = 8; op.Norm.BatchSize = 4;
        var r = NormCalculator.Compute(p, op);
        Assert.Equal((5.0, 7.0), (r.Tsht, r.Tshtk));
        op.Norm.TshtkManual = 9;
        Assert.Equal(9, NormCalculator.Compute(p, op).Tshtk, 6);
        op.Norm.TshtkManual = null;
        op.Norm.TshtManual = null;
        Assert.NotEqual(5, NormCalculator.Compute(p, op).Tsht);
    }

    [Fact]
    public void Service_allowance_defaults_to_first_equipment_with_value()
    {
        var (p, op, _) = Sample(1);
        op.Equipment.Add(new Equipment());
        op.Equipment.Add(new Equipment { ServiceAllowancePct = 4 });
        Assert.Equal(1.04, NormCalculator.Compute(p, op).Tsht, 6);
        op.Norm.ServicePct = 6;              // своё значение важнее
        Assert.Equal(1.06, NormCalculator.Compute(p, op).Tsht, 6);
    }

    [Fact]
    public void Step_main_time_comes_from_cutting_mode_when_not_typed()
    {
        var s = new Step();
        s.Mode.Kind = ModeKinds.Turning;
        s.Mode.Values["To"] = new ModeValue { Value = 2.84 };
        Assert.Equal(2.84, NormCalculator.Compute(s).To, 6);
        s.Norm.To = 1;
        Assert.Equal(1, NormCalculator.Compute(s).To, 6);
    }

    [Fact]
    public void Process_total_sums_piece_times_of_operations()
    {
        var (p, op, _) = Sample(1);
        op.Norm.ServicePct = 4; op.Norm.RestPct = 4;
        var op2 = new Operation { Norm = { To = 2, ServicePct = 0, RestPct = 0 } };
        p.Children.Add(op2);
        Assert.Equal(3.08, NormCalculator.Total(p).Tsht, 6);
    }
}

public class BlankCalculatorTests
{
    [Fact]
    public void Round_bar_mass_norm_and_utilisation()
    {
        // круг D=100 мм, L=500 мм из стали 7850 кг/м³: π·0.05²·0.5·7850 = 30.8 кг
        var row = new MaterialRow { Shape = BlankShape.Round, BlankSize = "100", BlankLength = 500, Density = 7850, Unit = "1.1" };
        BlankCalculator.Compute(row, new PartInfo { Mass = 20 });
        var mass = Math.PI * 0.05 * 0.05 * 0.5 * 7850;
        Assert.Equal(mass, row.BlankMass!.Value, 4);
        Assert.Equal(mass * 1.1, row.Rate!.Value, 4);
        Assert.Equal(20 * 1.1 / (mass * 1.1), row.Kim!.Value, 4);   // D01: КИМ = Мд × ЕН / норма
    }

    [Fact]
    public void Steel_density_is_default_and_norm_unit_defaults_to_one()
    {
        var row = new MaterialRow { Shape = BlankShape.Round, BlankSize = "Ø40", BlankLength = 1000 };
        BlankCalculator.Compute(row, new PartInfo());
        Assert.Equal(Math.PI * 0.02 * 0.02 * 7850, row.BlankMass!.Value, 4);
        Assert.Equal(row.BlankMass, row.Rate);
        Assert.Null(row.Kim);
    }

    [Fact]
    public void Hexagon_and_sheet_masses()
    {
        var hex = new MaterialRow { Shape = BlankShape.Hexagon, BlankSize = "36", BlankLength = 1000, Density = 7850 };
        BlankCalculator.Compute(hex, new PartInfo());
        Assert.Equal(Math.Sqrt(3) / 2 * 0.036 * 0.036 * 1 * 7850, hex.BlankMass!.Value, 4);

        var sheet = new MaterialRow { Shape = BlankShape.Sheet, BlankSize = "2x1000", BlankLength = 2000, Density = 7850 };
        BlankCalculator.Compute(sheet, new PartInfo());
        Assert.Equal(0.002 * 1.0 * 2.0 * 7850, sheet.BlankMass!.Value, 4);
    }

    [Fact]
    public void Square_strip_and_pipe_masses()
    {
        var sq = new MaterialRow { Shape = BlankShape.Square, BlankSize = "20", BlankLength = 1000, Density = 7850 };
        BlankCalculator.Compute(sq, new PartInfo());
        Assert.Equal(0.02 * 0.02 * 1.0 * 7850, sq.BlankMass!.Value, 4);          // 3,14 кг

        var strip = new MaterialRow { Shape = BlankShape.Strip, BlankSize = "10×40", BlankLength = 500, Density = 7850 };
        BlankCalculator.Compute(strip, new PartInfo());
        Assert.Equal(0.010 * 0.040 * 0.5 * 7850, strip.BlankMass!.Value, 4);      // 1,57 кг

        // труба 60×5: площадь π/4·(60² − 50²) мм²
        var pipe = new MaterialRow { Shape = BlankShape.Pipe, BlankSize = "60×5", BlankLength = 1000, Density = 7850 };
        BlankCalculator.Compute(pipe, new PartInfo());
        var expected = Math.PI / 4 * (0.060 * 0.060 - 0.050 * 0.050) * 1.0 * 7850;
        Assert.Equal(expected, pipe.BlankMass!.Value, 4);

        // стенка отдельным полем
        var pipe2 = new MaterialRow { Shape = BlankShape.Pipe, BlankSize = "60", PipeWall = 5, BlankLength = 1000, Density = 7850 };
        BlankCalculator.Compute(pipe2, new PartInfo());
        Assert.Equal(expected, pipe2.BlankMass!.Value, 4);
    }

    [Fact]
    public void Kim_is_part_mass_times_norm_unit_over_rate_for_unit_100()
    {
        // D01: ЕН = 100 деталей; норма = 10 кг × 100 = 1000 кг; КИМ = 4 кг × 100 / 1000 кг = 0,4.
        var row = new MaterialRow { Shape = BlankShape.Forging, BlankMass = 10, Unit = "100" };
        BlankCalculator.Compute(row, new PartInfo { Mass = 4 });
        Assert.Equal(1000.0, row.Rate!.Value, 6);
        Assert.Equal(0.4, row.Kim!.Value, 6);
    }

    [Fact]
    public void Forging_mass_is_entered_by_hand_and_only_norm_and_kim_are_calculated()
    {
        var row = new MaterialRow { Shape = BlankShape.Forging, BlankMass = 10, Unit = "1" };
        BlankCalculator.Compute(row, new PartInfo { Mass = 4 });
        Assert.Equal((10.0, 10.0, 0.4), (row.BlankMass!.Value, row.Rate!.Value, row.Kim!.Value));
    }
}
