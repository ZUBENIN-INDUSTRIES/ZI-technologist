using ZiTech.Core.Calc;
using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.Tests.Calc;

public class CalcOpsTests
{
    [Fact]
    public void Editing_material_recalculates_blank_in_one_undoable_step()
    {
        var p = TechProcess.CreateNew();
        var row = new MaterialRow { Shape = BlankShape.Round, BlankSize = "100", BlankLength = 500, Density = 7850 };
        p.Source.Materials.Add(row);
        p.Source.Part.Mass = 20;
        var h = new EditHistory(p);

        h.Execute(CalcOps.EditMaterial(row, p.Source.Part, r => r.BlankLength = 1000)!);

        var mass = Math.PI * 0.05 * 0.05 * 1.0 * 7850;
        Assert.Equal(mass, row.BlankMass!.Value, 4);
        Assert.Equal(20 / mass, row.Kim!.Value, 4);
        h.Undo();
        Assert.Equal((500.0, null), (row.BlankLength, row.BlankMass));
        Assert.Null(row.Kim);
    }

    private static (TechProcess P, MaterialRow Row, EditHistory H) AutoRow()
    {
        var p = TechProcess.CreateNew();
        p.Source.Part.Height = 30;
        p.Source.Part.Length = 100;
        p.Source.Part.Mass = 0.5;
        var row = new MaterialRow { Shape = BlankShape.Round, BlankSize = "33", Density = 7850 };
        p.Source.Materials.Add(row);
        return (p, row, new EditHistory(p));
    }

    [Fact]
    public void Length_is_set_automatically_and_mass_norm_kim_follow_in_one_undo_step()
    {
        var (p, row, h) = AutoRow();

        h.Execute(CalcOps.EditMaterial(row, p.Source.Part, r => r.BlankSize = "34")!);

        // 100 + 2·2 + 3 = 107 мм; круг Ø34
        Assert.Equal(107, row.BlankLength);
        Assert.False(row.BlankLengthManual);
        var mass = Math.PI * 0.017 * 0.017 * 0.107 * 7850;
        Assert.Equal(mass, row.BlankMass!.Value, 4);
        Assert.Equal(mass, row.Rate!.Value, 4);
        Assert.Equal(0.5 / mass, row.Kim!.Value, 4);
        h.Undo();
        Assert.Equal(("33", (double?)null, (double?)null), (row.BlankSize, row.BlankLength, row.BlankMass));
    }

    [Fact]
    public void Manual_length_sets_the_flag_survives_part_edit_and_clearing_it_restores_auto()
    {
        var (p, row, h) = AutoRow();
        h.Execute(CalcOps.EditMaterial(row, p.Source.Part, r => r.BlankLength = 200)!);
        Assert.True(row.BlankLengthManual);

        h.Execute(CalcOps.EditPart(p, part => part.Length = 150)!);
        Assert.Equal(200, row.BlankLength);

        h.Execute(CalcOps.EditMaterial(row, p.Source.Part, r => r.BlankLength = null)!);
        Assert.False(row.BlankLengthManual);
        Assert.Equal(157, row.BlankLength);   // 150 + 4 + 3
    }

    [Fact]
    public void Part_dimension_edit_recalculates_auto_length_and_kim()
    {
        var (p, row, h) = AutoRow();
        h.Execute(CalcOps.EditMaterial(row, p.Source.Part, _ => { })!);
        Assert.Equal(107, row.BlankLength);

        h.Execute(CalcOps.EditPart(p, part => part.Length = 200)!);

        Assert.Equal(207, row.BlankLength);
        Assert.Equal(0.5 / (Math.PI * 0.0165 * 0.0165 * 0.207 * 7850), row.Kim!.Value, 4);
        h.Undo();
        Assert.Equal(107, row.BlankLength);
    }

    [Fact]
    public void Length_typed_before_the_flag_existed_is_not_overwritten()
    {
        var p = TechProcess.CreateNew();
        p.Source.Part.Height = 30;
        p.Source.Part.Length = 100;
        var row = new MaterialRow { Shape = BlankShape.Round, BlankSize = "33", BlankLength = 500, Density = 7850 };
        p.Source.Materials.Add(row);

        var h = new EditHistory(p);
        h.Execute(CalcOps.EditMaterial(row, p.Source.Part, r => r.Name = "Сталь 45")!);

        Assert.Equal(500, row.BlankLength);
        Assert.True(row.BlankLengthManual);
    }

    [Fact]
    public void Editing_part_mass_updates_kim_of_every_material()
    {
        var p = TechProcess.CreateNew();
        var row = new MaterialRow { Shape = BlankShape.Forging, BlankMass = 10 };
        p.Source.Materials.Add(row);
        var h = new EditHistory(p);

        h.Execute(CalcOps.EditPart(p, part => part.Mass = 4)!);

        Assert.Equal(0.4, row.Kim!.Value, 6);
        h.Undo();
        Assert.Null(p.Source.Part.Mass);
        Assert.Null(row.Kim);
    }

    [Fact]
    public void Edit_that_changes_nothing_gives_no_command()
    {
        var p = TechProcess.CreateNew();
        var row = new MaterialRow { Shape = BlankShape.Forging, BlankMass = 10 };
        p.Source.Materials.Add(row);
        BlankCalculator.Compute(row, p.Source.Part);
        Assert.Null(CalcOps.EditMaterial(row, p.Source.Part, _ => { }));
        Assert.Null(CalcOps.EditPart(p, part => part.Mass = null));
    }

    [Fact]
    public void Zero_norm_value_clears_manual_value()
    {
        var p = TechProcess.CreateNew();
        var norm = new TimeNorm { TshtManual = 5 };
        var h = new EditHistory(p);
        h.Execute(CalcOps.SetNorm(norm, nameof(TimeNorm.TshtManual), 0));
        Assert.Null(norm.TshtManual);
        h.Undo();
        Assert.Equal(5, norm.TshtManual);
    }

    private static Step Turning(params (string Key, double Value)[] values)
    {
        var step = new Step { Number = "1" };
        step.Mode.Kind = ModeKinds.Turning;
        foreach (var (k, v) in values) CuttingCalculator.Set(step.Mode, k, v);
        return step;
    }

    [Fact]
    public void Recalculate_all_fills_modes_and_norms_in_one_undo_step_and_lists_skipped_steps()
    {
        var p = TechProcess.CreateNew();
        // D = 50, V = 100 → n = 1000·100/(π·50) ≈ 637; Sм = 0,2·637 = 127,4; То = (100 + 3)·1 / 127,4 ≈ 0,808
        var full = Turning((ModeKeys.D, 50), (ModeKeys.V, 100), (ModeKeys.So, 0.2), (ModeKeys.L, 100), (ModeKeys.L1, 3), (ModeKeys.I, 1));
        var empty = Turning((ModeKeys.D, 50));
        empty.Number = "2";
        var plain = new Step { Number = "3" };   // без режима — не механообработка, не пропуск
        var op = new Operation { Number = "010", Name = "Токарная", Children = [full, empty, plain],
            Equipment = [new Equipment { Model = "16К20", MaxSpindleRpm = 500 }] };   // n = 637 > nmax = 500
        p.Children.Add(op);
        var h = new EditHistory(p);

        var (command, skipped, warnings) = CalcOps.RecalculateAll(p);
        h.Execute(command!);

        Assert.Equal(637, CuttingCalculator.Get(full.Mode, ModeKeys.N));
        Assert.Equal(0.808, CuttingCalculator.Get(full.Mode, ModeKeys.To));
        Assert.Equal(0.808, NormCalculator.Compute(full).To, 3);
        Assert.Equal(0.808, NormCalculator.Compute(p, op).Tsht, 3);
        Assert.Contains("n=637", full.Mode.ModeLine);
        var line = Assert.Single(skipped);
        Assert.Contains("010", line);
        Assert.Contains("2", line);
        var warning = Assert.Single(warnings);                 // паспорт станка — в «Сообщения» вместе с пропущенными
        Assert.Contains("010", warning);
        Assert.Contains("nmax = 500", warning);

        h.Undo();
        Assert.Null(CuttingCalculator.Get(full.Mode, ModeKeys.To));
        Assert.Null(CuttingCalculator.Get(full.Mode, ModeKeys.N));
        Assert.Equal(0, NormCalculator.Compute(p, op).Tsht);
        Assert.False(h.CanUndo);
    }

    [Fact]
    public void Recalculate_all_without_changes_returns_no_command()
    {
        var p = TechProcess.CreateNew();
        p.Children.Add(new Operation { Number = "005", Name = "Заготовительная", Children = [new Step()] });

        var (command, skipped, warnings) = CalcOps.RecalculateAll(p);

        Assert.Null(command);
        Assert.Empty(skipped);
        Assert.Empty(warnings);
    }
}
