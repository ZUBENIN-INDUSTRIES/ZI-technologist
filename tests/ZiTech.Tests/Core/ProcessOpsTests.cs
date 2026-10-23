using ZiTech.Core.Editing;
using ZiTech.Core.Model;

namespace ZiTech.Tests.Core;

public class ProcessOpsTests
{
    private static (TechProcess p, EditHistory h) NewDoc()
    {
        var p = TechProcess.CreateNew();
        return (p, new EditHistory(p));
    }

    [Fact]
    public void Add_operation_and_step_are_numbered_and_undoable()
    {
        var (p, h) = NewDoc();
        var op = new Operation { Name = "Токарная" };
        h.Execute(ProcessOps.AddOperation(op));
        h.Execute(ProcessOps.AddStep(op.Id));
        Assert.Single(p.Children);
        Assert.Equal("005", op.Number);
        Assert.Equal("1", ((Step)op.Children[0]).Number);

        h.Undo();
        Assert.Empty(op.Children);
        h.Undo();
        Assert.Empty(p.Children);
        h.Redo();
        h.Redo();
        Assert.Same(op, p.Children[0]);
        Assert.Single(op.Children);
    }

    [Fact]
    public void Insert_before_move_and_remove_renumber_and_undo()
    {
        var (p, h) = NewDoc();
        var a = new Operation { Name = "A" };
        var b = new Operation { Name = "B" };
        h.Execute(ProcessOps.AddOperation(a));
        h.Execute(ProcessOps.AddOperation(b));
        var c = new Operation { Name = "C" };
        h.Execute(ProcessOps.InsertBefore(b.Id, c));
        Assert.Equal(["A", "C", "B"], p.Operations().Select(o => o.Name));
        Assert.Equal(["005", "010", "015"], p.Operations().Select(o => o.Number));

        h.Execute(ProcessOps.Move(b.Id, -1));
        Assert.Equal(["A", "B", "C"], p.Operations().Select(o => o.Name));
        Assert.Equal("010", b.Number);

        h.Execute(ProcessOps.Remove(a.Id));
        Assert.Equal(["B", "C"], p.Operations().Select(o => o.Name));
        Assert.Equal("005", b.Number);

        h.Undo(); h.Undo();
        Assert.Equal(["A", "C", "B"], p.Operations().Select(o => o.Name));
        Assert.Equal("015", b.Number);
    }

    [Fact]
    public void Step_cannot_be_added_to_root_and_comment_goes_into_step()
    {
        var (p, h) = NewDoc();
        var op = new Operation();
        var step = new Step();
        h.Execute(ProcessOps.AddOperation(op));
        Assert.Throws<InvalidOperationException>(() => h.Execute(ProcessOps.Paste(null, 0, [new Step()])));
        h.Execute(ProcessOps.AddStep(op.Id, step));
        h.Execute(ProcessOps.AddComment(step.Id));
        Assert.IsType<Comment>(Assert.Single(step.Children));
        Assert.False(h.CanRedo);
    }

    [Fact]
    public void Composite_undoes_all_parts_in_one_step()
    {
        var (p, h) = NewDoc();
        h.Execute(ProcessOps.Composite("Две правки",
            ProcessOps.SetProperty(p.Info, nameof(ProcessInfo.ProductName), "", "Вал"),
            ProcessOps.AddOperation(new Operation())));
        Assert.Equal("Вал", p.Info.ProductName);
        h.Undo();
        Assert.Equal("", p.Info.ProductName);
        Assert.Empty(p.Children);
    }

    [Fact]
    public void Move_to_other_operation_changes_parent()
    {
        var (p, h) = NewDoc();
        var op1 = new Operation();
        var op2 = new Operation();
        var s = new Step();
        h.Execute(ProcessOps.AddOperation(op1));
        h.Execute(ProcessOps.AddOperation(op2));
        h.Execute(ProcessOps.AddStep(op1.Id, s));
        h.Execute(ProcessOps.MoveTo(s.Id, op2.Id, 0));
        Assert.Empty(op1.Children);
        Assert.Same(s, Assert.Single(op2.Children));
        h.Undo();
        Assert.Same(s, Assert.Single(op1.Children));
    }
}
