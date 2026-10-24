using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Text;

namespace ZiTech.Tests.Core;

/// <summary>Замечания ревью фундамента: отмена возвращает прежние номера, SetProperty сам помнит старое, вставка — копия с новыми Id.</summary>
public class EditingReviewTests
{
    private static (TechProcess p, EditHistory h) Doc(params ProcessNode[] nodes)
    {
        var p = TechProcess.CreateNew();
        p.Children.AddRange(nodes);
        return (p, new EditHistory(p));
    }

    [Fact]
    public void Undo_of_structural_command_restores_previous_numbers_not_recomputed()
    {
        // Номера пришли из файла (импорт) и не совпадают с автонумерацией.
        var a = new Operation { Number = "010", Children = { new Step { Number = "3" } } };
        var b = new Operation { Number = "020" };
        var (p, h) = Doc(a, b);

        h.Execute(ProcessOps.AddOperation(new Operation()));
        Assert.Equal(["005", "010", "015"], p.Operations().Select(o => o.Number));

        h.Undo();
        Assert.Equal(["010", "020"], p.Operations().Select(o => o.Number));
        Assert.Equal("3", ((Step)a.Children[0]).Number);
    }

    [Fact]
    public void Undo_of_remove_and_move_restore_numbers_of_all_nodes()
    {
        var a = new Operation { Number = "100" };
        var b = new Operation { Number = "200" };
        var c = new Operation { Number = "300" };
        var (p, h) = Doc(a, b, c);

        h.Execute(ProcessOps.Remove(b.Id));
        h.Undo();
        Assert.Equal(["100", "200", "300"], p.Operations().Select(o => o.Number));

        h.Execute(ProcessOps.Move(c.Id, -1));
        h.Undo();
        Assert.Equal(["100", "200", "300"], p.Operations().Select(o => o.Number));
    }

    [Fact]
    public void SetProperty_reads_current_value_at_do_and_restores_it_on_undo()
    {
        var (p, h) = Doc();
        p.Info.ProductName = "Корпус";
        // Вызывающий передал неверное «старое» значение — отмена всё равно вернёт то, что было.
        h.Execute(ProcessOps.SetProperty(p.Info, nameof(ProcessInfo.ProductName), "неверно", "Вал"));
        Assert.Equal("Вал", p.Info.ProductName);
        h.Undo();
        Assert.Equal("Корпус", p.Info.ProductName);
    }

    [Fact]
    public void SetProperty_redo_after_outside_change_undoes_to_value_seen_at_redo()
    {
        var (p, h) = Doc();
        p.Info.Note = "A";
        h.Execute(ProcessOps.SetProperty(p.Info, nameof(ProcessInfo.Note), null, "B"));
        h.Undo();
        Assert.Equal("A", p.Info.Note);
        p.Info.Note = "C";
        h.Redo();
        Assert.Equal("B", p.Info.Note);
        h.Undo();
        Assert.Equal("C", p.Info.Note);
    }

    [Fact]
    public void Paste_inserts_deep_copies_with_new_ids_for_nodes_children_and_resources()
    {
        var dim = new DimensionObj { Nominal = 25 };
        var step = new Step { Text = new RichText { Segments = { new TextRun { Text = "Точить " }, dim } }, Tooling = { new Tooling { Name = "Резец" } } };
        var src = new Operation
        {
            Name = "Токарная",
            Equipment = { new Equipment { Name = "16К20" } },
            Workers = { new Worker { Profession = "Токарь" } },
            Tooling = { new Tooling { Name = "Патрон" } },
            Sketches = { new Sketch { Title = "Эскиз 1", FileName = "sketches/a.png" } },
            Children = { step, new Comment { Text = new RichText("Прим.") } },
        };
        var (p, h) = Doc(src);

        IReadOnlyList<ProcessNode> clip = [src];
        h.Execute(ProcessOps.Paste(null, 1, clip));
        h.Execute(ProcessOps.Paste(null, 2, clip));

        var ops = p.Operations().ToList();
        Assert.Equal(3, ops.Count);
        Assert.Same(src, ops[0]);
        var allIds = ops.SelectMany(IdsOf).ToList();
        Assert.Equal(allIds.Count, allIds.Distinct().Count());

        var copy = ops[1];
        Assert.NotSame(src, copy);
        Assert.Equal("Токарная", copy.Name);
        Assert.Equal("16К20", copy.Equipment[0].Name);
        Assert.Equal("Эскиз 1", copy.Sketches[0].Title);
        var copyStep = Assert.IsType<Step>(copy.Children[0]);
        Assert.StartsWith("Точить 25", copyStep.Text.ToPlain());
        Assert.NotSame(step.Text.Segments[1], copyStep.Text.Segments[1]);

        // Правка копии не трогает оригинал.
        copy.Equipment[0].Name = "1К62";
        Assert.Equal("16К20", src.Equipment[0].Name);
    }

    private static IEnumerable<Guid> IdsOf(ProcessNode n)
    {
        yield return n.Id;
        if (n is Operation op)
        {
            foreach (var e in op.Equipment) yield return e.Id;
            foreach (var w in op.Workers) yield return w.Id;
            foreach (var t in op.Tooling) yield return t.Id;
            foreach (var s in op.Sketches) yield return s.Id;
        }
        if (n is Step st)
        {
            foreach (var t in st.Tooling) yield return t.Id;
            foreach (var o in st.Text.Segments.OfType<InlineObject>()) yield return o.Id;
        }
        foreach (var c in n.GetChildren())
            foreach (var id in IdsOf(c)) yield return id;
    }
}
