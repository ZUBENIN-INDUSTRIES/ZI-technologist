using ZiTech.Core.Editing;
using ZiTech.Core.Model;
using ZiTech.Core.Search;
using ZiTech.Core.Text;

namespace ZiTech.Tests.Validation;

public class ProcessSearchTests
{
    private static (TechProcess P, Operation Op, Step S1, Step S2) Sample()
    {
        var p = TechProcess.CreateNew();
        var s1 = new Step { Number = "1", Text = new RichText("Точить поверхность Ø40 резцом") };
        var s2 = new Step { Number = "2", Text = new RichText("Сверлить") };
        s2.Text.Segments.Add(new TextRun { Text = " и ещё резец" });
        s2.Tooling.Add(new Tooling { Name = "Резец проходной", Designation = "ГОСТ 18877" });
        var op = new Operation
        {
            Number = "005", Name = "Токарная", Workplace = "Рабочее место 1",
            Equipment = { new Equipment { Name = "Станок токарный", Model = "16К20" } },
            Workers = { new Worker { Profession = "Токарь" } },
            Tooling = { new Tooling { Name = "Патрон", Standard = "ГОСТ 2675" } },
            Children = { s1, s2 },
        };
        p.Children.Add(op);
        return (p, op, s1, s2);
    }

    [Fact]
    public void Find_is_case_insensitive_by_default_and_reports_owner_of_each_hit()
    {
        var (p, _, s1, s2) = Sample();
        var hits = ProcessSearch.Find(p, "РЕЗ", SearchScope.StepText);
        Assert.Equal([s1.Id, s2.Id], hits.Select(h => h.TargetId));
        Assert.All(hits, h => Assert.Contains("рез", h.Context, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(ProcessSearch.Find(p, "РЕЗ", SearchScope.StepText, matchCase: true));
    }

    [Fact]
    public void Find_respects_scope()
    {
        var (p, op, _, s2) = Sample();
        var res = ProcessSearch.Find(p, "рез", SearchScope.Resources);
        Assert.Equal([s2.Id], res.Select(h => h.TargetId));   // Резец проходной — оснащение перехода 2
        var ops = ProcessSearch.Find(p, "токар", SearchScope.OperationFields);
        Assert.Equal([op.Id], ops.Select(h => h.TargetId));
        var all = ProcessSearch.Find(p, "токар", SearchScope.All);
        Assert.Contains(all, h => h.TargetId == op.Id);
        Assert.True(all.Count >= 3);   // название операции, станок, профессия
    }

    [Fact]
    public void Find_empty_text_finds_nothing()
    {
        var (p, _, _, _) = Sample();
        Assert.Empty(ProcessSearch.Find(p, "", SearchScope.All));
    }

    [Fact]
    public void ReplaceAll_changes_step_text_and_resource_fields_as_one_command()
    {
        var (p, _, s1, s2) = Sample();
        var h = new EditHistory(p);
        var cmd = ProcessSearch.ReplaceAll(p, "резец", "фреза", SearchScope.StepText | SearchScope.Resources);
        Assert.NotNull(cmd);
        h.Execute(cmd!);
        Assert.Equal("Точить поверхность Ø40 резцом", s1.Text.ToPlain());   // «резцом» — другое слово
        Assert.Equal("Сверлить и ещё фреза", s2.Text.ToPlain());
        Assert.Equal("фреза проходной", s2.Tooling[0].Name);
        Assert.False(h.CanRedo);

        h.Undo();   // одна отмена возвращает всё
        Assert.Equal("Сверлить и ещё резец", s2.Text.ToPlain());
        Assert.Equal("Резец проходной", s2.Tooling[0].Name);
        Assert.False(h.CanUndo);

        h.Redo();
        Assert.Equal("Сверлить и ещё фреза", s2.Text.ToPlain());
    }

    [Fact]
    public void ReplaceAll_respects_case_and_scope_and_returns_null_without_hits()
    {
        var (p, op, _, s2) = Sample();
        Assert.Null(ProcessSearch.ReplaceAll(p, "ГОСТ 18877", "ГОСТ 1", SearchScope.StepText));
        Assert.Null(ProcessSearch.ReplaceAll(p, "гост", "ГОСТ", SearchScope.Resources, matchCase: true));
        var cmd = ProcessSearch.ReplaceAll(p, "ГОСТ", "ОСТ", SearchScope.Resources, matchCase: true)!;
        new EditHistory(p).Execute(cmd);
        Assert.Equal("ОСТ 18877", s2.Tooling[0].Designation);
        Assert.Equal("ОСТ 2675", op.Tooling[0].Standard);
    }
}
