using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Ops;
using ZiTech.Core.Text;

namespace ZiTech.Tests.Ops;

public class ResourceOpsTests
{
    [Fact]
    public void Add_remove_move_cards_keep_order_and_undo()
    {
        var p = TechProcess.CreateNew();
        var h = new EditHistory(p);
        var op = new Operation();
        p.Children.Add(op);
        var a = new Equipment { Name = "A" };
        var b = new Equipment { Name = "B" };
        var c = new Equipment { Name = "C" };

        h.Execute(ResourceOps.Add(op.Equipment, a));
        h.Execute(ResourceOps.Add(op.Equipment, b));
        h.Execute(ResourceOps.Add(op.Equipment, c, 0));
        Assert.Equal(["C", "A", "B"], op.Equipment.Select(e => e.Name));

        h.Execute(ResourceOps.Move(op.Equipment, b, -1));
        Assert.Equal(["C", "B", "A"], op.Equipment.Select(e => e.Name));
        h.Execute(ResourceOps.Remove(op.Equipment, c));
        Assert.Equal(["B", "A"], op.Equipment.Select(e => e.Name));

        h.Undo();
        Assert.Equal(["C", "B", "A"], op.Equipment.Select(e => e.Name));
        h.Undo();
        Assert.Equal(["C", "A", "B"], op.Equipment.Select(e => e.Name));
        h.Undo(); h.Undo(); h.Undo();
        Assert.Empty(op.Equipment);
        Assert.True(h.CanRedo);
    }

    [Fact]
    public void Copy_of_resource_gets_new_id_and_same_fields()
    {
        var t = new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец", Designation = "2102-0055", Standard = "ГОСТ 18877-73", Quantity = 2 };
        var copy = ResourceOps.Copy(t);
        Assert.NotEqual(t.Id, copy.Id);
        Assert.Equal((ToolingKind.CuttingTool, "Резец", "2102-0055", "ГОСТ 18877-73", 2.0),
            (copy.Kind, copy.Name, copy.Designation, copy.Standard, copy.Quantity));
    }
}

public class NumberingOpsTests
{
    [Fact]
    public void Typed_number_becomes_manual_and_survives_renumbering_on_insert()
    {
        var p = TechProcess.CreateNew();
        var h = new EditHistory(p);
        var a = new Operation();
        var b = new Operation();
        h.Execute(ProcessOps.AddOperation(a));
        h.Execute(ProcessOps.AddOperation(b));

        h.Execute(NumberingOps.SetNumber(a.Id, "020/1"));
        Assert.True(a.ManualNumber);
        h.Execute(ProcessOps.AddOperation(new Operation(), 0));
        Assert.Equal(["005", "020/1", "015"], p.Operations().Select(o => o.Number));

        h.Undo(); h.Undo();
        Assert.Equal("005", a.Number);
        Assert.False(a.ManualNumber);
    }

    [Fact]
    public void Clearing_number_returns_node_to_autonumbering()
    {
        var p = TechProcess.CreateNew();
        var h = new EditHistory(p);
        var op = new Operation { Number = "1а", ManualNumber = true };
        p.Children.Add(op);
        h.Execute(NumberingOps.SetNumber(op.Id, " "));
        Assert.Equal("005", op.Number);
        Assert.False(op.ManualNumber);
    }

    [Fact]
    public void Renumber_clears_manual_numbers_and_applies_settings_even_if_disabled_and_undoes()
    {
        var p = TechProcess.CreateNew();
        var op = new Operation { Number = "777", ManualNumber = true, Children = { new Step { Number = "9" }, new Step { Number = "1а", ManualNumber = true } } };
        p.Children.AddRange([op, new Operation { Number = "x" }]);
        p.Numbering.Op.Enabled = false;
        p.Numbering.Step.Enabled = false;
        var h = new EditHistory(p);

        h.Execute(NumberingOps.Renumber());
        Assert.Equal(["005", "010"], p.Operations().Select(o => o.Number));
        Assert.Equal(["1", "2"], op.Children.OfType<Step>().Select(s => s.Number));
        Assert.False(op.ManualNumber);

        h.Undo();
        Assert.Equal(["777", "x"], p.Operations().Select(o => o.Number));
        Assert.Equal(["9", "1а"], op.Children.OfType<Step>().Select(s => s.Number));
        Assert.True(op.ManualNumber);
    }

    [Fact]
    public void Changing_settings_renumbers_and_undo_restores_settings_and_numbers()
    {
        var p = TechProcess.CreateNew();
        var h = new EditHistory(p);
        var op = new Operation();
        h.Execute(ProcessOps.AddOperation(op));
        h.Execute(ProcessOps.AddOperation(new Operation()));

        var s = new NumberingSettings
        {
            Op = new OperationNumbering { Enabled = true, Start = 10, Step = 10, Pad = true, Digits = 4 },
            Step = new StepNumbering { Enabled = true, Start = 1, Step = 1 },
        };
        h.Execute(NumberingOps.SetSettings(s));
        Assert.Equal(["0010", "0020"], p.Operations().Select(o => o.Number));
        s.Op.Start = 500;   // настройки скопированы командой, а не взяты по ссылке
        Assert.Equal(10, p.Numbering.Op.Start);

        h.Undo();
        Assert.Equal(5, p.Numbering.Op.Start);
        Assert.Equal(["005", "010"], p.Operations().Select(o => o.Number));
    }
}

public class NodePlacementTests
{
    private static (TechProcess p, Operation op, Step st, Comment opComment) Sample()
    {
        var st = new Step();
        var cm = new Comment();
        var op = new Operation { Children = { st, cm } };
        var p = TechProcess.CreateNew();
        p.Children.AddRange([new TechInstruction(), op, new Operation()]);
        return (p, op, st, cm);
    }

    [Fact]
    public void Add_operation_goes_after_the_operation_of_selected_node()
    {
        var (p, op, st, _) = Sample();
        Assert.Equal(new Placement(null, 2), NodePlacement.ForAdd(p, st.Id, NodeKind.Operation));
        Assert.Equal(new Placement(null, 2), NodePlacement.ForAdd(p, op.Id, NodeKind.Operation));
        Assert.Equal(new Placement(null, 3), NodePlacement.ForAdd(p, null, NodeKind.Operation));
    }

    [Fact]
    public void Add_step_goes_into_operation_or_after_selected_step_and_not_into_root()
    {
        var (p, op, st, cm) = Sample();
        Assert.Equal(new Placement(op.Id, 2), NodePlacement.ForAdd(p, op.Id, NodeKind.Step));
        Assert.Equal(new Placement(op.Id, 1), NodePlacement.ForAdd(p, st.Id, NodeKind.Step));
        Assert.Equal(new Placement(op.Id, 2), NodePlacement.ForAdd(p, cm.Id, NodeKind.Step));
        Assert.Null(NodePlacement.ForAdd(p, null, NodeKind.Step));
    }

    [Fact]
    public void Add_comment_goes_into_selected_container_and_instruction_to_top()
    {
        var (p, op, st, cm) = Sample();
        Assert.Equal(new Placement(st.Id, 0), NodePlacement.ForAdd(p, st.Id, NodeKind.Comment));
        Assert.Equal(new Placement(op.Id, 2), NodePlacement.ForAdd(p, op.Id, NodeKind.Comment));
        Assert.Equal(new Placement(op.Id, 2), NodePlacement.ForAdd(p, cm.Id, NodeKind.Comment));
        Assert.Equal(new Placement(null, 1), NodePlacement.ForAdd(p, op.Id, NodeKind.Instruction));
    }

    [Fact]
    public void Paste_into_container_that_accepts_otherwise_after_selected()
    {
        var (p, op, st, _) = Sample();
        Assert.Equal(new Placement(op.Id, 2), NodePlacement.ForPaste(p, op.Id, [new Step()]));
        Assert.Equal(new Placement(op.Id, 1), NodePlacement.ForPaste(p, st.Id, [new Step()]));
        Assert.Equal(new Placement(null, 2), NodePlacement.ForPaste(p, op.Id, [new Operation()]));
        Assert.Null(NodePlacement.ForPaste(p, null, [new Step()]));
    }

    [Fact]
    public void Drop_into_container_that_accepts_otherwise_before_target()
    {
        var (p, op, st, _) = Sample();
        var other = (Operation)p.Children[2];
        Assert.Equal(new Placement(other.Id, 0), NodePlacement.ForDrop(p, other.Id, [st]));
        Assert.Equal(new Placement(null, 1), NodePlacement.ForDrop(p, op.Id, [other]));
        Assert.Null(NodePlacement.ForDrop(p, st.Id, [op]));
        Assert.Null(NodePlacement.ForDrop(p, op.Id, [op]));
    }
}

public class ProcessObjectsTests
{
    private static TechProcess Sample()
    {
        var p = TechProcess.CreateNew();
        p.Children.Add(new Operation
        {
            Equipment = { new Equipment { Name = "Токарно-винторезный", Model = "16К20" } },
            Workers = { new Worker { Profession = "Токарь", ProfessionCode = "19149" } },
            Tooling = { new Tooling { Kind = ToolingKind.Coolant, Name = "Эмульсия" } },
            Children = { new Step { Tooling = { new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец" } } } },
        });
        p.Children.Add(new Operation
        {
            Equipment = { new Equipment { Name = "Токарно-винторезный", Model = "16К20" } },
            Children = { new Step { Tooling = { new Tooling { Kind = ToolingKind.CuttingTool, Name = "Резец" }, new Tooling { Kind = ToolingKind.MeasuringTool, Name = "Штангенциркуль" } } } },
        });
        return p;
    }

    [Fact]
    public void Collect_lists_distinct_resources_entered_in_this_process()
    {
        var p = Sample();
        var objects = ProcessObjects.Collect(p);
        Assert.Equal(
            ["ОБОР: Токарно-винторезный 16К20", "ПРОФ: Токарь 19149", "СОЖ: Эмульсия", "РИ: Резец", "СИ: Штангенциркуль"],
            objects.Select(o => o.Label));
    }

    [Fact]
    public void Values_give_autocomplete_suggestions_distinct_and_sorted()
    {
        var p = Sample();
        Assert.Equal(["Резец", "Штангенциркуль", "Эмульсия"], ProcessObjects.Values<Tooling>(p, t => t.Name));
        Assert.Equal(["16К20"], ProcessObjects.Values<Equipment>(p, e => e.Model));
    }

    [Fact]
    public void Grouping_by_equipment_and_by_tooling()
    {
        var p = Sample();
        p.Children.Add(new Operation());
        var byEq = ProcessGrouping.ByEquipment(p);
        Assert.Equal(["Токарно-винторезный 16К20", "Без оборудования"], byEq.Select(g => g.Title));
        Assert.Equal(2, byEq[0].Nodes.Count);

        var byTool = ProcessGrouping.ByTooling(p);
        Assert.Equal(["СОЖ: Эмульсия", "РИ: Резец", "СИ: Штангенциркуль"], byTool.Select(g => g.Title));
        Assert.All(byTool[1].Nodes, n => Assert.IsType<Step>(n));
        Assert.Equal(2, byTool[1].Nodes.Count);
    }
}

public class NodeClipboardFormatTests
{
    [Fact]
    public void Round_trip_keeps_content_and_gives_new_ids()
    {
        var op = new Operation { Name = "Сверлильная", Children = { new Step { Text = new RichText("Сверлить отв.") } } };
        var text = NodeClipboardFormat.Serialize([op]);
        var back = Assert.Single(NodeClipboardFormat.Deserialize(text));
        var copy = Assert.IsType<Operation>(back);
        Assert.Equal("Сверлильная", copy.Name);
        Assert.NotEqual(op.Id, copy.Id);
        Assert.Equal("Сверлить отв.", ((Step)copy.Children[0]).Text.ToPlain());
        Assert.NotEqual(op.Children[0].Id, copy.Children[0].Id);
        Assert.Empty(NodeClipboardFormat.Deserialize("просто текст"));
    }
}
