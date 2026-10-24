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
}
