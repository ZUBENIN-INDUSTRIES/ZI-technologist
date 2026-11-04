using ZiTech.Core.Model;
using ZiTech.Core.Text;
using ZiTech.Core.Validation;

namespace ZiTech.Tests.Validation;

public class ProcessValidatorTests
{
    private static Step GoodStep(string text = "Точить") =>
        new() { Number = "1", Text = new RichText(text), Norm = new TimeNorm { To = 1 } };

    private static Operation GoodOp(string number = "005")
    {
        var op = new Operation
        {
            Number = number, Name = "Токарная",
            Equipment = { new Equipment { Name = "Станок" } },
            Workers = { new Worker { Profession = "Токарь" } },
            Sketches = { new Sketch { Title = "Э", FileName = "sketches/a.png" } },
            Norm = new TimeNorm { To = 2 },
        };
        op.Children.Add(GoodStep());
        return op;
    }

    /// <summary>Полностью заполненный ТП без замечаний.</summary>
    private static TechProcess Clean()
    {
        var p = TechProcess.CreateNew();
        p.Info.ProductDesignation = "АБВГ.301111.001";
        p.Info.DocumentDesignation = "АБВГ.301111.001 ТП";
        foreach (var s in p.Approvals.Default) s.Name = "Иванов";
        p.Children.Add(GoodOp());
        return p;
    }

    private static IReadOnlyList<Issue> Run(TechProcess p) => ProcessValidator.Validate(p);

    [Fact]
    public void Clean_process_has_no_issues() => Assert.Empty(Run(Clean()));

    [Fact]
    public void Empty_grade_of_worker_is_not_an_issue()
    {
        var p = Clean();
        p.Operations().First().Workers[0].Grade = "";       // «Разряд сделай не обязательно заполняемой»
        Assert.Empty(Run(p));
    }

    [Theory]
    [InlineData("Контрольная")]
    [InlineData("Слесарная")]
    [InlineData("Контроль ОТК")]
    public void Control_and_locksmith_operations_need_no_equipment(string name)
    {
        var p = Clean();
        var op = p.Operations().First();
        op.Name = name;
        op.Equipment.Clear();
        Assert.Empty(Run(p));
        Assert.False(ProcessValidator.NeedsEquipment(op));
        Assert.True(ProcessValidator.NeedsEquipment(new Operation { Name = "Токарная" }));
    }

    [Fact]
    public void Operation_without_equipment_is_reported_on_that_operation()
    {
        var p = Clean();
        var op = p.Operations().First();
        op.Equipment.Clear();
        var i = Assert.Single(Run(p));
        Assert.Equal(op.Id, i.TargetId);
        Assert.Contains("оборудован", i.Message);
        Assert.Contains("005", i.Message);
    }

    [Fact]
    public void Operation_without_worker_is_reported()
    {
        var p = Clean();
        p.Operations().First().Workers.Clear();
        var i = Assert.Single(Run(p));
        Assert.Contains("професс", i.Message);
    }

    [Fact]
    public void Operation_without_steps_is_reported_once()
    {
        var p = Clean();
        var op = p.Operations().First();
        op.Children.Clear();
        var i = Assert.Single(Run(p));
        Assert.Equal(op.Id, i.TargetId);
        Assert.Contains("переход", i.Message);
    }

    [Fact]
    public void Step_with_empty_text_is_reported_on_the_step()
    {
        var p = Clean();
        var step = p.Operations().First().Children.OfType<Step>().First();
        step.Text = new RichText("   ");
        var i = Assert.Single(Run(p));
        Assert.Equal(step.Id, i.TargetId);
        Assert.Contains("текст", i.Message);
    }

    [Fact]
    public void Operation_without_norms_is_reported()
    {
        var p = Clean();
        var op = p.Operations().First();
        op.Norm = new TimeNorm();
        op.Children.OfType<Step>().First().Norm = new TimeNorm();
        var i = Assert.Single(Run(p));
        Assert.Equal(op.Id, i.TargetId);
        Assert.Contains("норм", i.Message);
    }

    [Fact]
    public void Missing_sketch_is_reported_only_when_sketch_card_is_in_the_set()
    {
        var p = Clean();
        var op = p.Operations().First();
        op.Sketches.Clear();
        var i = Assert.Single(Run(p));
        Assert.Equal(op.Id, i.TargetId);
        Assert.Contains("эскиз", i.Message);

        p.Cards.Cards.RemoveAll(c => c.FormId == FormIds.SketchCard);
        Assert.Empty(Run(p));
    }

    [Fact]
    public void Operation_excluded_from_sketch_card_is_not_reported()
    {
        var p = Clean();
        var op = p.Operations().First();
        op.Sketches.Clear();
        p.Cards.Cards.Single(c => c.FormId == FormIds.SketchCard).ExcludedOperations.Add(op.Id);
        Assert.Empty(Run(p));
    }

    [Fact]
    public void Number_gap_between_operations_is_reported_on_the_later_one()
    {
        var p = Clean();
        var second = GoodOp("015");   // шаг нумерации 5: после 005 ожидается 010
        p.Children.Add(second);
        var i = Assert.Single(Run(p));
        Assert.Equal(second.Id, i.TargetId);
        Assert.Contains("015", i.Message);
        Assert.Contains("010", i.Message);
    }

    [Fact]
    public void Number_gap_between_steps_is_reported()
    {
        var p = Clean();
        var op = p.Operations().First();
        var s3 = GoodStep(); s3.Number = "3";
        op.Children.Add(s3);
        var i = Assert.Single(Run(p));
        Assert.Equal(s3.Id, i.TargetId);
        Assert.Contains("2", i.Message);
    }

    [Fact]
    public void Manual_non_numeric_step_number_is_not_a_gap()
    {
        var p = Clean();
        var s = GoodStep(); s.Number = "1а"; s.ManualNumber = true;
        p.Operations().First().Children.Add(s);
        Assert.Empty(Run(p));
    }

    [Fact]
    public void Missing_designations_are_reported_on_the_process()
    {
        var p = Clean();
        p.Info.ProductDesignation = "";
        p.Info.DocumentDesignation = TechProcess.NewDesignation;
        var issues = Run(p);
        Assert.Equal(2, issues.Count);
        Assert.All(issues, i => Assert.Equal(p.Id, i.TargetId));
        Assert.Contains(issues, i => i.Message.Contains("изделия"));
        Assert.Contains(issues, i => i.Message.Contains("ТД"));
    }

    [Fact]
    public void Empty_signatures_are_reported_once_and_name_the_roles()
    {
        var p = Clean();
        p.Approvals.Default[0].Name = "";
        p.Approvals.Default[3].Name = " ";
        var i = Assert.Single(Run(p));
        Assert.Equal(p.Id, i.TargetId);
        Assert.Contains(p.Approvals.Default[0].Role, i.Message);
        Assert.Contains(p.Approvals.Default[3].Role, i.Message);
    }

    [Fact]
    public void Empty_process_reports_no_operations()
    {
        var p = Clean();
        p.Children.Clear();
        var i = Assert.Single(Run(p));
        Assert.Contains("операц", i.Message);
    }
}
